using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RunePulseRGB;

public sealed partial class Plugin
{
    private const string MinimalId = "randyknapp.mods.minimalstatuseffects";
    private static readonly AccessTools.FieldRef<Hud, List<RectTransform>> StatusRows =
        AccessTools.FieldRefAccess<Hud, List<RectTransform>>("m_statusEffects");
    private RectTransform indicator;
    private Image light;
    private TMP_Text caption, subtitle;
    private Sprite dotSprite;
    private bool vertical;
    private ConfigFile minimalConfig;
    private string lastCaption, lastSubtitle;
    private (float size, float width, float font) verticalStyle;
    private float templateFont;

    private void Start()
    {
        if (Chainloader.PluginInfos.TryGetValue(MinimalId, out var plugin) && plugin.Instance)
        {
            minimalConfig = plugin.Instance.Config;
            Logger.LogInfo("Detected Minimal Status Effects. Following its HUD layout.");
        }
    }

    private T Setting<T>(string section, string key, T fallback) =>
        minimalConfig != null && minimalConfig.TryGetEntry<T>(section, key, out var entry) ? entry.Value : fallback;

    private void LateUpdate()
    {
        var hud = Hud.instance;
        if (showOverlay == null || !showOverlay.Value || !hud || !Player.m_localPlayer ||
            !hud.m_statusEffectListRoot || !hud.m_statusEffectTemplate)
        {
            if (indicator && indicator.gameObject.activeSelf) indicator.gameObject.SetActive(false);
            return;
        }

        bool minimal = minimalConfig != null && (!Game.m_noMap || Setting("Nomap", "Enabled", true));
        if (!indicator || indicator.parent != hud.m_statusEffectListRoot || vertical != minimal)
            CreateIndicator(hud, minimal);

        var rows = StatusRows(hud);
        if (minimal)
            PlaceVertical(rows, Game.m_noMap ? "Nomap" : "General");
        else
        {
            int columns = Mathf.Max(1, hud.m_effectsPerRow);
            indicator.anchoredPosition = new Vector2(-4f - rows.Count % columns * hud.m_statusEffectSpacing,
                -(rows.Count / columns) * hud.m_statusEffectSpacing);
        }

        light.color = lastColor == Lights.Idle ? Color.gray :
            new Color32((byte)(lastColor >> 16), (byte)(lastColor >> 8), (byte)lastColor, 255);
        if (overlay.HudTitle != lastCaption || overlay.HudDetail != lastSubtitle)
        {
            lastCaption = overlay.HudTitle;
            lastSubtitle = overlay.HudDetail;
            caption.text = minimal && lastSubtitle.Length > 0
                ? lastCaption + " <color=#ffb75c>" + lastSubtitle + "</color>" : lastCaption;
            subtitle.gameObject.SetActive(!minimal && lastSubtitle.Length > 0);
            subtitle.text = lastSubtitle;
        }
        if (!indicator.gameObject.activeSelf) indicator.gameObject.SetActive(true);
    }

    private void CreateIndicator(Hud hud, bool minimal)
    {
        if (indicator) Destroy(indicator.gameObject);
        vertical = minimal;
        verticalStyle = default;
        lastCaption = lastSubtitle = null;
        // Keep this display-only sibling out of Valheim's managed list of status effects.
        indicator = Instantiate(hud.m_statusEffectTemplate, hud.m_statusEffectListRoot);
        indicator.name = "RunePulseRGB";
        indicator.Find("Cooldown").gameObject.SetActive(false);
        foreach (var animator in indicator.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (var graphic in indicator.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        light = indicator.Find("Icon").GetComponent<Image>();
        caption = indicator.Find("Name").GetComponent<TMP_Text>();
        subtitle = indicator.Find("TimeText").GetComponent<TMP_Text>();
        if (!dotSprite)
        {
            EnsureDot();
            dotSprite = Sprite.Create(dot, new Rect(0, 0, dot.width, dot.height), new Vector2(.5f, .5f));
        }
        light.sprite = dotSprite;
        light.type = Image.Type.Simple;
        light.preserveAspect = true;
        // Valheim's illustrated icons include transparent padding around the artwork.
        light.rectTransform.localScale *= minimal ? .85f : .75f;
        var rim = light.gameObject.AddComponent<UnityEngine.UI.Outline>();
        rim.effectColor = new Color(0, 0, 0, .85f);
        rim.effectDistance = new Vector2(1.5f, -1.5f);
        caption.richText = true;
        templateFont = caption.enableAutoSizing ? caption.fontSizeMax : caption.fontSize;
        caption.fontSizeMax = templateFont;
        caption.textWrappingMode = TextWrappingModes.NoWrap;
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 10;
        subtitle.fontSizeMax = subtitle.fontSize;
        subtitle.textWrappingMode = TextWrappingModes.NoWrap;
        subtitle.enableAutoSizing = true;
        subtitle.fontSizeMin = 9;
    }

    private void PlaceVertical(List<RectTransform> rows, string section)
    {
        // Minimal Status Effects lays out rows in local space. Use live geometry when
        // available, and its settings for an empty list or the first spacing interval.
        float spacing = Setting(section, "EntrySpacing", 42f);
        if (rows.Count > 1) spacing = rows[0].localPosition.y - rows[1].localPosition.y;
        indicator.localPosition = new Vector3(0, -rows.Count * spacing, 0);
        float size = Setting(section, "IconSize", 32f);
        float width = Setting(section, "ListSize", new Vector2(200, 400)).x;
        // The game's TMP template can cap the mod's requested size. Match that cap.
        float font = Mathf.Min(templateFont, Setting(section, "FontSize", 20));
        if (verticalStyle == (size, width, font)) return;
        verticalStyle = (size, width, font);
        var icon = light.rectTransform;
        icon.anchorMin = icon.anchorMax = new Vector2(.5f, .5f);
        icon.sizeDelta = new Vector2(size, size);
        icon.anchoredPosition = new Vector2(size, 0);
        var text = caption.rectTransform;
        text.anchorMin = new Vector2(0, .5f);
        text.anchorMax = new Vector2(1, .5f);
        text.anchoredPosition = new Vector2(120 + size, 2);
        text.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        text.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size + 20);
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        caption.fontSizeMax = font;
    }
}
