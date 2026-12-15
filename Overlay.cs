using BepInEx.Configuration;
using UnityEngine;

namespace RunePulseRGB;

public sealed partial class Plugin
{
    private ConfigEntry<bool> showOverlay;
    private readonly OverlayStatus overlay = new();
    private Texture2D dot;
    private GUIStyle label;

    private void EnsureDot()
    {
        if (!dot)
        {
            dot = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float distance = new Vector2(x - 15.5f, y - 15.5f).magnitude;
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(16 - distance)));
            }
            dot.Apply(false, true);
        }
    }

    // The title screen has no status list. Keep previews visible there only.
    private void OnGUI()
    {
        if (showOverlay == null || !showOverlay.Value || Hud.instance || lastColor == Lights.Idle ||
            Event.current.type != EventType.Repaint) return;
        EnsureDot();
        label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
        label.normal.textColor = Color.white;
        float scale = Mathf.Clamp(Screen.height / 1080f, .85f, 2f);
        label.fontSize = Mathf.RoundToInt(16 * scale);
        float width = Mathf.Min(360 * scale, Screen.width);
        float left = (Screen.width - width) / 2;
        float top = 72 * scale;
        var oldColor = GUI.color;
        int oldDepth = GUI.depth;
        try
        {
            GUI.depth = -20;
            GUI.color = new Color(.035f, .045f, .06f, .88f);
            GUI.DrawTexture(new Rect(left, top, width, 56 * scale), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(left + 12 * scale, top + 17 * scale, 22 * scale, 22 * scale), dot);
            GUI.color = lastColor == Lights.Idle ? Color.gray :
                new Color32((byte)(lastColor >> 16), (byte)(lastColor >> 8), (byte)lastColor, 255);
            GUI.DrawTexture(new Rect(left + 14 * scale, top + 19 * scale, 18 * scale, 18 * scale), dot);
            GUI.color = Color.white;
            GUI.Label(new Rect(left + 44 * scale, top + 4 * scale, width - 48 * scale, 25 * scale), overlay.Title, label);
            label.fontSize = Mathf.RoundToInt(13 * scale);
            GUI.color = new Color(.8f, .84f, .88f);
            GUI.Label(new Rect(left + 44 * scale, top + 27 * scale, width - 48 * scale, 23 * scale), overlay.Detail, label);
        }
        finally { GUI.color = oldColor; GUI.depth = oldDepth; }
    }
}
