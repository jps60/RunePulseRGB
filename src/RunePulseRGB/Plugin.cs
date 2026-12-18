using System;
using System.Collections.Generic;
using System.Net;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RunePulseRGB;

[BepInPlugin(PluginId, "RunePulseRGB", PluginVersion)]
public sealed partial class Plugin : BaseUnityPlugin
{
    public const string PluginId = "swiftfingers.valheim.runepulsergb";
    public const string PluginVersion = "0.7.0";
    private readonly List<Output> outputs = new();
    private ConfigEntry<int> health, stamina, eitr, flash;
    private ConfigEntry<bool> testKey;
    private HarmonyLib.Harmony patches;
    private ConfigEntry<Effect> preview;
    private float previewStart;
    private bool cycling;
    private Effect editing;
    private int swatch;
    private float swatchUntil;
    private int lastColor = Lights.Idle;

    private void Awake()
    {
        if (Application.isBatchMode) return;
        Config.SaveOnConfigSet = false;
        var coldStrength = Config.Bind("Warnings", "ColdStrength", effects.ColdStrength,
            new ConfigDescription("Peak percentage of Cold mixed into the current light. Zero disables the tick.",
                new AcceptableValueRange<int>(0, 100)));
        effects.ColdStrength = coldStrength.Value;
        coldStrength.SettingChanged += (_, _) => effects.ColdStrength = coldStrength.Value;
        var wetStrength = Config.Bind("Warnings", "WetStrength", effects.WetStrength,
            new ConfigDescription("Peak percentage of Wet mixed into the current light. Zero disables the tick.",
                new AcceptableValueRange<int>(0, 100)));
        effects.WetStrength = wetStrength.Value;
        wetStrength.SettingChanged += (_, _) => effects.WetStrength = wetStrength.Value;
        showOverlay = Config.Bind("Test", "ShowOverlay", false,
            "Show the RGB dot and current effect in the HUD status list. Follows Minimal Status Effects if loaded.");
        foreach (var effect in Effects.All)
        {
            if (effect == Effect.None) continue;
            var (primary, accent) = Effects.Defaults(effect);
            var main = BindColor(effect, primary, false);
            var second = accent >= 0 ? BindColor(effect, accent, true) : null;
            var row = new EffectRow(main, second);
            var toggle = Config.Bind("Effects", effect.ToString(), true,
                new ConfigDescription(effect == Effect.Comfort ? "Scale resting heartbeat by comfort." :
                    "Enable " + effect + " during play. Select a color to edit and preview it.",
                    null, new ConfigurationManagerAttributes { CustomDrawer = row.Draw, HideDefaultButton = true }));
            effects.Enabled[(int)effect] = toggle.Value;
            toggle.SettingChanged += (_, _) => effects.Enabled[(int)effect] = toggle.Value;
        }
        var reduced = Config.Bind("Accessibility", "ReducedFlashing", false,
            "Use dimmer, steadier colors and longer environmental ticks. Applies to previews too.");
        effects.Reduced = reduced.Value;
        reduced.SettingChanged += (_, _) => effects.Reduced = reduced.Value;
        preview = Config.Bind("Test", "Preview", Effect.None,
            "Select a lighting effect for a five-second preview, even if disabled. Returns to None automatically.");
        preview.Value = Effect.None;
        preview.SettingChanged += (_, _) =>
        {
            cycling = false;
            swatchUntil = 0;
            previewStart = Time.realtimeSinceStartup;
        };
        eitr = Threshold("Eitr", 20);
        health = Threshold("Health", 30);
        stamina = Threshold("Stamina", 20);
        flash = Config.Bind("Warnings", "HitMilliseconds", 300,
            new ConfigDescription("Damage flash length. Zero disables flashes.", new AcceptableValueRange<int>(0, 2000)));
        testKey = Config.Bind("Test", "EnablePreview", true, "Press Ctrl+L to preview four basic colors for one second each.");
        var modeEntry = Config.Bind("Devices", "SteelSeries", SteelSeriesMode.Auto,
            "Auto uses GameSense while SteelSeries GG runs and direct USB otherwise. DirectUsb conflicts with GG. " +
            "Restart Valheim after changing device settings.");
        // 0.6.0 defaulted to DirectUsb, which fights GG. Move that default to Auto once.
        var devicesVersion = Config.Bind("Devices", "SettingsVersion", 0, new ConfigDescription("Internal migration marker.",
            null, new ConfigurationManagerAttributes { Browsable = false }));
        if (devicesVersion.Value < 1)
        {
            if (modeEntry.Value == SteelSeriesMode.DirectUsb) modeEntry.Value = SteelSeriesMode.Auto;
            devicesVersion.Value = 1;
        }
        var mode = modeEntry.Value;
        // Keep the existing USB color. Automatic also honors the old explicit USB fallback.
        var legacy = Config.Bind("Devices", "SetColorOnRelease", false, "Obsolete USB setting.");
        Config.Remove(legacy.Definition);
        var behavior = Config.Bind("Devices", "ReleaseBehavior", ReleaseBehavior.Automatic,
            "Automatic restores supported outputs and uses ReleaseColor for direct USB. RestorePrevious skips the USB fallback. " +
            "CustomColor and TurnOff send a final color (temporary on GameSense). ReleaseOnly disconnects without a final command.");
        ReleaseSettings Settings(string key, string description)
        {
            var color = Config.Bind("Devices", key, (Color)new Color32(0, 255, 0, 255), description);
            var settings = new ReleaseSettings { Behavior = behavior.Value, Color = Pack(color.Value) };
            behavior.SettingChanged += (_, _) => settings.Behavior = behavior.Value;
            color.SettingChanged += (_, _) => settings.Color = Pack(color.Value);
            return settings;
        }
        var usb = Settings("ReleaseColor", "Direct USB fallback for Automatic and CustomColor. The lamp cannot report its previous color.");
        var gg = Settings("GameSenseReleaseColor", "CustomColor for GameSense until Engine resumes its profile.");
        var wled = Settings("WledReleaseColor", "CustomColor for WLED. CustomColor and TurnOff hold until another controller takes over.");
        var rgb = Settings("OpenRGBReleaseColor", "CustomColor for OpenRGB Direct controllers.");
        bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
        var lamp = new UsbLamp { Yield = GameSense.Running };
        if (mode == SteelSeriesMode.Auto && windows)
            Add(new AutoSteelSeries(lamp, usb, new GameSense(), gg, GameSense.Running,
                message => Logger.LogInfo(message)), usb);
        else if (mode == SteelSeriesMode.DirectUsb && windows)
        {
            if (GameSense.Running())
                Logger.LogWarning("SteelSeries GG is running. DirectUsb fights GG for the lamp and can make it flicker. Use Auto or GameSense.");
            Add(lamp, usb);
        }
        else if (mode is SteelSeriesMode.GameSense or SteelSeriesMode.Auto)
            Add(new GameSense(), gg);

        var ip = Config.Bind("Devices", "WledAddress", "", "Optional WLED controller IPv4 address, UDP port 21324.").Value.Trim();
        int count = Config.Bind("Devices", "WledLeds", 30,
            new ConfigDescription("Number of LEDs to color.", new AcceptableValueRange<int>(1, 490))).Value;
        if (ip.Length != 0)
        {
            if (IPAddress.TryParse(ip, out var address) && address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                Add(new Wled(address, count), wled);
            else Logger.LogWarning("Invalid WLED IPv4 address. WLED disabled.");
        }
        if (Config.Bind("Devices", "OpenRGB", false,
            "Use all Direct-mode controllers on the local OpenRGB SDK server. Restart after changes.").Value)
            Add(new OpenRgb(), rgb);
        Config.SaveOnConfigSet = true;
        Config.Save();
        if (outputs.Count == 0) Logger.LogInfo("No supported output enabled.");
        patches = new HarmonyLib.Harmony(PluginId);
        Hooks.Target = this;
        patches.PatchAll(typeof(Hooks));
    }

    private static int Pack(Color32 c) => c.r << 16 | c.g << 8 | c.b;

    private ConfigEntry<Color> BindColor(Effect effect, int rgb, bool secondary)
    {
        Color initial = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        string usage = secondary ? "Second color of the transition." :
            effect is Effect.Biome or Effect.BossDefeated ? "Starting hue of the rainbow." :
            "Main color or pulse peak.";
        var entry = Config.Bind("Colors", effect + (secondary ? " Accent" : ""), initial,
            new ConfigDescription(usage + " Changes preview for two seconds. Alpha is ignored.",
                null, new ConfigurationManagerAttributes { Browsable = false }));
        effects.SetColor(effect, Pack(entry.Value), secondary);
        entry.SettingChanged += (_, _) =>
        {
            swatch = Pack(entry.Value);
            effects.SetColor(effect, swatch, secondary);
            editing = effect;
            cycling = false;
            swatchUntil = Time.realtimeSinceStartup + 2;
            if (preview.Value != Effect.None) previewStart = swatchUntil;
        };
        return entry;
    }

    private ConfigEntry<int> Threshold(string name, int value) => Config.Bind("Warnings", name, value,
        new ConfigDescription("Warn at or below this percentage. Zero disables.", new AcceptableValueRange<int>(0, 100)));

    private void Add(IDevice device, ReleaseSettings settings) =>
        outputs.Add(new Output(device, message => Logger.LogInfo(message), settings));

    private void Update()
    {
        if (showOverlay == null || (outputs.Count == 0 && !showOverlay.Value)) return;
        float now = Time.realtimeSinceStartup;
        int color = Gameplay(now);
        var active = color == Lights.Idle ? Effect.None : effects.Current;
        if (testKey.Value && Keyboard.current is Keyboard keyboard && keyboard.ctrlKey.isPressed && keyboard.lKey.wasPressedThisFrame)
        {
            preview.Value = Effect.None;
            swatchUntil = 0;
            cycling = true;
            previewStart = now;
        }
        float elapsed = Mathf.Max(0, now - previewStart);
        if (cycling && elapsed >= 4) cycling = false;
        if (now < swatchUntil)
        {
            active = editing;
            color = effects.Reduced ? Effects.Dim(swatch) : swatch;
        }
        else if (cycling)
        {
            active = Lights.Preview[(int)elapsed];
            color = effects.Color(active, 0, 0, effects.Reduced);
        }
        else if (preview.Value != Effect.None)
        {
            if (elapsed >= 5) preview.Value = Effect.None;
            else
            {
                active = preview.Value;
                color = effects.Preview(active, elapsed);
            }
        }
        if (effects.Reduced) color = Effects.Soften(lastColor, color, Time.unscaledDeltaTime);
        lastColor = color;
        if (showOverlay.Value) overlay.Update(active, now < swatchUntil || cycling || preview.Value != Effect.None, now);
        else overlay.Reset();
        foreach (var output in outputs) output.Color = color;
    }

    private void OnApplicationQuit() => StopOutputs();

    private void StopOutputs()
    {
        foreach (var output in outputs) output.Stop();
        outputs.Clear();
    }

    private void OnDestroy()
    {
        StopOutputs();
        if (indicator) Destroy(indicator.gameObject);
        if (dotSprite) Destroy(dotSprite);
        if (dot) Destroy(dot);
        patches?.UnpatchSelf();
        Hooks.Target = null;
        Track(null);
    }
}

public enum SteelSeriesMode { Auto, DirectUsb, GameSense, Disabled }
