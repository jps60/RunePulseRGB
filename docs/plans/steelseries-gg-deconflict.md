# RunePulseRGB: deconflict with SteelSeries GG

Status (2026-12-16): draft implemented, uncommitted, on top of `4b3e0b0`. 220 checks pass. Not yet tested on hardware.
User report: with GG running the lamp "went bonkers" with no pattern, which matches cause 1.

Drafted: steps 1, 2 and 6 (Auto mode with migration, DirectUsb warning and release yield, tests), the
`deinitialize_timer_length_ms` part of step 4, and README/CHANGELOG. Dropped: the heartbeat (the output worker already
resends every 750 ms, so Engine's timeout never fires) and step 5 (`bind_game_event` replaces the existing binding).
Deferred: step 3 (narrowing GameSense devices). The user wants generic SteelSeries support, and the lamp's GG
device type is still unverified.

Hardware test (on the PC with the lamp, Arielle-Desktop):
1. Install `artifacts/gg-fix-test/RunePulseRGB.dll` over the profile's copy. Keep `SteelSeries = DirectUsb` set
   explicitly, or let the migration move it to Auto.
2. With GG running: the log says "Using GameSense". The lamp follows game effects with no flicker. In GG Engine →
   Apps, "Valheim RunePulseRGB" appears and is enabled.
3. Quit GG mid-session: within ~3 s the log says "Using direct USB" and the lamp keeps reacting.
4. Exit Valheim with GG running: GG's own lamp profile returns within ~5 s.

## Likely causes (from code review)

1. **Two writers on one lamp.** The default `SteelSeries = DirectUsb` opens the 1038:1500 HID
   interface with shared read/write access (`UsbLamp.cs`) and sends color reports while GG/Engine
   also drives the lamp. Whichever writes last wins, so the lamp flickers between the game state and
   the GG profile. GG can also reapply its profile when Valheim gains focus or the device reconnects,
   which overwrites the mod mid-effect.
2. **Release overrides GG.** `Automatic` falls back to the configured green on the USB lamp at
   exit, which replaces the user's GG lighting until GG next reapplies it.
3. **GameSense binding is too broad.** `GameSense.Binding()` binds 103 `rgb-zoned-device` zones
   plus `rgb-per-key-zones/all`. Every GameSense-capable device (keyboard, mouse, and possibly the
   Arctis 7 that is plugged in) shows the Valheim color while the game runs.
4. **No GameSense heartbeat.** Events stop after Engine's inactivity timeout (~15 s) and the
   profile returns during long steady states, then the next event jumps back. This makes the
   lighting look like it's fighting GG.

At planning time the lamp (1038:1500) was not attached and GG was not running, so none of these were
reproduced live. Step 0 confirms which one the user sees.

## Plan

0. **Reproduce.** Run GG with the lamp attached and run Valheim in `DirectUsb`, then `GameSense`.
   Capture GG's Engine log (`%ProgramData%\SteelSeries\GG\` logs) and RunePulseRGB's log. Note
   flicker, profile resets, other devices changing color, and whether GG reports the lamp busy.
1. **Choose the backend automatically (new default `SteelSeries = Auto`).**
   - If GG/Engine is running (`coreProps.json` exists and the endpoint answers), use **GameSense**
     and never open the HID device.
   - If GG isn't running, use **DirectUsb**.
   - Check again on each reconnect attempt (every 3 s): if GG starts mid-session, close the HID
     handle without a release write and switch to GameSense. If GG stops, switch back to DirectUsb.
   - Keep `DirectUsb`, `GameSense`, `Disabled` as explicit overrides. Migrate existing configs still
     on the old default `DirectUsb` to `Auto` once, tracked by a config-version key.
2. **Make DirectUsb yield to GG.** Even when forced, log a single warning if GG is detected. Use
   `ReleaseOnly` semantics at exit while GG runs so the mod never paints green over a GG profile.
3. **Narrow GameSense targets.** Add `GameSenseDevices` (flags: `Lamp`, `Keyboard`, `Mouse`,
   `Headset`, `Other`; default `Lamp`). Bind only matching device types/zones
   (`rgb-1-zone`/`one` for the lamp, `rgb-per-key-zones` for keyboards, and so on). Verify the exact
   device-type each device reports in GG before finalizing the mapping.
4. **Add a GameSense heartbeat.** POST `game_heartbeat` every ~10 s while connected and resend the
   current color if Engine dropped it. Call `stop_game` on exit for `Automatic`/`RestorePrevious` so
   GG resumes its profile immediately. Register `game_metadata` with
   `deinitialize_timer_length_ms` so GG cleans up if Valheim crashes.
5. **Clean up stale registrations.** On first GameSense connect after upgrading, `remove_game_event`
   the old broad `STATUS` binding, then rebind it with the narrowed handlers. GG would otherwise keep
   the 103-zone handlers.
6. **Tests.** Extend the loopback GameSense server in `tests/` to assert the heartbeat cadence, the
   narrowed handler list, `stop_game` on release, the stale binding removal, and Auto switching with
   a simulated GG appear/disappear. Add a USB test that GG detection leaves the HID handle unopened.
7. **Docs and release.** Update README (Auto mode, GG coexistence, which devices light up) and the
   CHANGELOG. Ship as 0.7.0. This also delivers the pending Thunderstore categories. Follow the
   workspace rule: local build and checks, then user validation with GG running, then GitHub,
   Thunderstore and Nexus.

## Open questions for the user

- Which conflict do you see: flicker/fighting on the lamp, other SteelSeries devices changing
  color, or GG losing/resetting your profile?
- Should keyboard/mouse/headset also react to Valheim, or only the plumbob?

## Remote access checkpoint (2026-12-17)

SSH works: `ssh -i ~/.ssh/arielle_desktop_ed25519 user@192.168.1.47` (address changed from .45; the firewall allows only 192.168.1.37).
Read-only survey: GG (Engine, Prism, Sonar) runs in session 1, lamp 1038:1500 is present, r2modman profiles `anything` and `Default`.
The RunePulseRGB DLL was not found by the first search; locate it next.
Next: back up the installed DLL and config, copy `artifacts/gg-fix-test/RunePulseRGB.dll`, record Valheim's mute state, launch in session 1 via a one-off `schtasks /IT` task, read the BepInEx log, ask the user to watch the lamp, restore audio state.
