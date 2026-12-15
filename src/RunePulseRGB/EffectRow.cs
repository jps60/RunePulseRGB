using System;
using BepInEx.Configuration;
using UnityEngine;

namespace RunePulseRGB;

// Configuration Manager reads these fields by name without a hard dependency.
internal sealed class ConfigurationManagerAttributes
{
    public bool? Browsable;
    public bool? HideDefaultButton;
    public Action<ConfigEntryBase> CustomDrawer;
}

internal sealed class EffectRow
{
    private readonly ConfigEntry<Color> main, accent;
    private ConfigEntry<Color> selected;
    private string hex;

    public EffectRow(ConfigEntry<Color> main, ConfigEntry<Color> accent)
    {
        this.main = main;
        this.accent = accent;
    }

    public void Draw(ConfigEntryBase setting)
    {
        var toggle = (ConfigEntry<bool>)setting;
        GUILayout.BeginVertical();
        GUILayout.BeginHorizontal();
        bool enabled = GUILayout.Toggle(toggle.Value, toggle.Value ? "On" : "Off", GUILayout.Width(56));
        if (enabled != toggle.Value) toggle.Value = enabled;
        Swatch(main, "Main");
        if (accent != null) Swatch(accent, "Accent");
        if (GUILayout.Button("Reset", GUILayout.Width(65)))
        {
            toggle.BoxedValue = toggle.DefaultValue;
            main.BoxedValue = main.DefaultValue;
            if (accent != null) accent.BoxedValue = accent.DefaultValue;
            selected = null;
        }
        GUILayout.EndHorizontal();
        if (selected != null) EditColor();
        GUILayout.EndVertical();
    }

    private void Swatch(ConfigEntry<Color> entry, string label)
    {
        var rect = GUILayoutUtility.GetRect(38, 24, GUILayout.ExpandWidth(true));
        if (GUI.Button(rect, new GUIContent("", label + " #" + ColorUtility.ToHtmlStringRGB(entry.Value))))
        {
            selected = selected == entry ? null : entry;
            hex = ColorUtility.ToHtmlStringRGB(entry.Value);
        }
        var previous = GUI.color;
        GUI.color = entry.Value;
        GUI.DrawTexture(new Rect(rect.x + 5, rect.y + 4, rect.width - 10, rect.height - 8), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private void EditColor()
    {
        var entry = selected;
        GUILayout.BeginHorizontal();
        GUILayout.Label(entry == main ? "Main #" : "Accent #", GUILayout.Width(80));
        string input = GUILayout.TextField(hex, 7).TrimStart('#');
        if (input != hex)
        {
            hex = input;
            if (hex.Length == 6 && ColorUtility.TryParseHtmlString("#" + hex, out var parsed))
                entry.Value = parsed;
        }
        if (GUILayout.Button("Done", GUILayout.Width(65))) selected = null;
        GUILayout.EndHorizontal();
        Color32 c = entry.Value;
        var updated = new Color32(Channel("R", c.r), Channel("G", c.g), Channel("B", c.b), 255);
        if (updated.r == c.r && updated.g == c.g && updated.b == c.b) return;
        entry.Value = updated;
        hex = ColorUtility.ToHtmlStringRGB(updated);
    }

    private static byte Channel(string label, byte value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(20));
        int next = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, 0, 255));
        GUILayout.Label(next.ToString(), GUILayout.Width(40));
        GUILayout.EndHorizontal();
        return (byte)next;
    }
}
