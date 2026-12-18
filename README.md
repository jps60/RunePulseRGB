# RunePulseRGB

RunePulseRGB turns Valheim's health, stamina, combat and status effects into lighting cues on supported RGB devices. A resting heartbeat glows green, low stamina turns amber and taking damage flashes pink.

By Swiftfingers. Requires BepInEx on the client only. Supports direct USB, SteelSeries GameSense, OpenRGB and WLED. To soften pulses and transitions, enable **Accessibility → ReducedFlashing**.

## First run

Install **Swiftfingers-RunePulseRGB** in r2modman or Thunderstore Mod Manager. For a manual install, copy `plugins/RunePulseRGB.dll` from the ZIP into your profile's `BepInEx/plugins` folder. Remove any duplicate local copy before launching.

Choose your output under **RunePulseRGB ? Devices** in BepInEx Configuration Manager, or edit the config file after the first run. Restart Valheim after changing outputs.

- **USB lamp** (device ID 1038:1500) uses Auto by default: GameSense while SteelSeries GG runs, direct USB otherwise.
- **SteelSeries keyboards and peripherals** use GameSense. Auto selects it whenever SteelSeries GG Engine is running.
- **OpenRGB** requires the local SDK server and controllers in Direct mode.
- **WLED** requires the controller's IPv4 address and LED count.

If you only use OpenRGB or WLED, set SteelSeries to Disabled.

Press **Ctrl+L** at the title screen for a four-second green, amber, red and hot pink output check. For individual effects, open BepInEx Configuration Manager, find **RunePulseRGB → Test → Preview**, then select an effect. The preview temporarily overrides live lighting for five seconds, even for disabled effects. Select None to stop early. Comfort previews a high-comfort heartbeat. If nothing happens, check BepInEx/LogOutput.log for RunePulseRGB. Missing devices retry every three seconds during play or a preview.

## Tune the colors

Open **RunePulseRGB → Effects** in Configuration Manager. Each row combines the enable switch with its color swatch or swatches. Select a swatch to adjust RGB or enter a six-digit hex code. Reset restores the entire row. The config file keeps switches in Effects and color values in Colors. Changing a color shows that exact swatch for two seconds, even with the effect disabled. Reduced flashing still applies. Alpha is ignored. Use **Test → Preview** to see the full animation.

* Healthy defaults to pure green `#00FF00`. Resting peaks at deep green `#00B000`, blending toward the Comfort color `#66FF00` as comfort increases.
* For pulses, the picker sets peak brightness and hue. For two-color transitions, the second swatch controls the accent. These are independent, so changing Healthy leaves the end of Respawn unchanged.
* BossDefeated and Biome use the chosen color as the start of a hue rotation. Choose a saturated color to see the rainbow. Gray or white stays neutral.

## Identify a light

Turn on **RunePulseRGB → Test → ShowOverlay** in Configuration Manager. It starts off. The colored dot follows the last status icon in the native HUD and wraps with the other icons. With Minimal Status Effects loaded, it follows the vertical list and uses that mod's spacing, text size and icon size. The no-map layout honors its separate settings. Neither layout adds a gameplay status.

The dot shows the requested color after reduced-flashing adjustments, even without a connected device. A short label shows the current effect. The secondary text identifies a preview or shows the previous effect for three seconds. Idle means the mod has released lighting control. Title-screen previews still use a small standalone display because the status list only exists in game.

For an amber pulse while otherwise healthy, check **Effects → EmptyFood** (fewer than three foods, every 12 seconds), **FoodExpiring** (every 8 seconds) and **RestedExpiring** (every 6 seconds). Switch off individual reminders without losing the health or stamina warnings.

## Which light wins?

Higher rows take priority. Within a row, earlier entries win. Timed effects expire even while hidden. Gaps between ticks reveal the highest remaining active effect.

| Priority | Effects in order |
| --- | --- |
| Death | Red fades to darkness over two seconds and stays off until respawn. |
| Immediate danger | Drowning (deep blue), burning (red-orange), freezing (blue-violet), poison (lime), then a three-second red/amber raid warning. |
| Damage | Hot pink flash for 300 ms by default. Repeated damage extends it. |
| Low health | Steady red at or below 30%. |
| Other negative effects | Smoke (burnt orange), tar (dark purple), cold (icy blue), wet (blue). |
| Resource warnings | Amber at or below 20% stamina, purple pulse at or below 20% Eitr if you have an Eitr bar, yellow flicker for expiring food, yellow pulse for an empty slot, amber double pulse for expiring Rested. |
| Combat and abilities | Pink-to-violet stagger, gold parry, double gold critical hit, violet to black on shield break, turquoise Forsaken surge, rainbow for a credited boss kill, orange-yellow portal, dark red boss breathing, violet shield shimmer. |
| Notifications | White to green on respawn, green raid end, two cyan pulses for power ready, gold to green for Rested gained, fading amber for Rested lost, rainbow for new biome, rising gold for skill level, turquoise for new recipe. |
| Recovery | Dim midnight-blue breathing while asleep, then green resting heartbeat. Comfort increases warmth and brightness up to level 18. |
| Ambient | Steady green while alive. |

All eight environmental effects use **240 ms ticks every 1.5 seconds**. Drowning follows swimming with depleted stamina off the ground. Food and Rested warn during the last 60 seconds, every 8 and 6 seconds respectively. Empty food checks the three standard slots and pulses after three seconds, then every 12 seconds.

The boss light follows the boss HUD. Victory requires game kill credit. Critical hits follow Valheim's bonus-hit effect against staggered enemies. In multiplayer the effect must run on this client, so remote-owned enemies may not trigger it. Shield timeout does not count as breakage. Raid warnings begin when the local player is in the event area. Walking out of the area does not trigger the end signal.

## Settings

**Warnings → WetStrength** and **ColdStrength** control two gentle tints. Each fades in and out, peaking at 12% by default. Set either to 0 to silence it. Cold takes priority when the ticks overlap. Freezing and drowning remain full strength. Test → Preview shows each tint over Healthy, while the color picker shows the raw swatch.

### Releasing devices

**Devices ? ReleaseBehavior** applies when lighting goes idle, including logout, the end of a title-screen preview and normal exit. Changes to this setting and the release colors take effect on the next release.

| Mode | Direct USB | OpenRGB Direct | GameSense | WLED |
| --- | --- | --- | --- | --- |
| Automatic (default) | Send ReleaseColor | Restore saved LEDs | Return control to Engine | Resume normal mode after two seconds |
| RestorePrevious | Close only | Restore saved LEDs | Return control to Engine | Resume normal mode after two seconds |
| CustomColor | Send ReleaseColor | Send OpenRGBReleaseColor | Send GameSenseReleaseColor temporarily | Hold WledReleaseColor |
| TurnOff | Send black | Send black | Send black temporarily | Hold black |
| ReleaseOnly | Close only | Close only | Let the session expire | Let the two-second timer expire |

Direct USB has no verified color readback. Automatic uses the existing **ReleaseColor** (green by default) even if the older fallback switch was off. Choose RestorePrevious to skip that write while retaining normal restoration elsewhere. No USB reset or administrator rights are needed.

OpenRGB saves each Direct controller's LED colors in memory before the first update and discards them on disconnect or a device-list change. A snapshot cannot replay an animation. GameSense owns the profile and resumes it after its inactivity timeout (normally 15 seconds) for CustomColor, TurnOff and ReleaseOnly. WLED holds explicit overrides until another command takes over. No device presets are saved. A crash or lost connection can prevent cleanup.

### Output configuration

Use Configuration Manager or edit BepInEx/config/swiftfingers.valheim.runepulsergb.cfg while the game is closed. Restart Valheim after changing the enabled outputs, address or LED count.

* **Effects** has individual switches for all lighting cues. Comfort controls the resting heartbeat adjustment. Healthy controls the green fallback. Disabling it releases outputs when no other effect is active.
* **Accessibility → ReducedFlashing** dims the output, slows transitions, removes rapid hue changes and extends each environmental tick to 650 ms. The interval remains 1.5 seconds. Some light changes remain. Disable any unwanted effects individually.
* **Warnings** lets you change Health, Stamina and Eitr percentages. Set a threshold to 0 to disable it. HitMilliseconds accepts 0–2000. EnablePreview under Test controls the Ctrl+L shortcut.
* **Devices → OpenRGB** defaults to off. Start the local [OpenRGB SDK server](https://openrgb.org/sdk.html) on TCP 6742 and set the desired devices to Direct mode before starting play. RunePulseRGB sends the same color to every Direct-mode controller with per-LED color data. A disconnect or crash can leave the last color in place. Avoid assigning a device to multiple outputs.
* SteelSeries = Auto (default) checks every few seconds whether SteelSeries GG is running. With GG it uses GameSense and leaves the lamp's USB connection alone. Without GG it drives the lamp directly. It switches mid-session without a flash of the release color.
* SteelSeries = DirectUsb targets only USB 1038:1500. Do not use it while GG runs: both write to the lamp and it flickers unpredictably. RunePulseRGB logs a warning and skips the Automatic release color while GG is running.
* SteelSeries = GameSense uses the local SteelSeries GG Engine API. Start GG and enable Engine and GameSense apps. Trigger the preview to register Valheim RunePulseRGB. Check the app is enabled in Engine. Targets supported fixed RGB zones and per-key keyboards, including single-zone devices. Support depends on the device and Engine version. This mode replaces direct USB.
* SteelSeries = Disabled leaves OpenRGB and WLED available.
* For WLED, enter your controller's IPv4 address in WledAddress and set WledLeds to the LED count (1-490). Enable UDP realtime on port 21324. Leave the address empty to disable. The strip uses its current brightness. UDP does not confirm delivery.

## Development

Run `./build.ps1` with the .NET 8 SDK, Bun 1.4.1 or newer, Valheim and BepInEx installed. See the [development guide](docs/DEVELOPMENT.md) for local paths, tests and packaging.

Protocol references include [SteelSeries GameSense](https://github.com/SteelSeries/gamesense-sdk/tree/master/doc/api) and [WLED realtime UDP](https://kno.wled.ge/interfaces/udp-realtime/).
