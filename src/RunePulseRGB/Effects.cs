using System;
using static RunePulseRGB.Effect;

namespace RunePulseRGB;

// First visible effect wins. Momentary warnings leave gaps for lower priorities.
public enum Effect
{
    None, Death, Drowning, Burning, Freezing, Poison, RaidStart,
    Damage, LowHealth, Smoked, Tarred, Cold, Wet,
    LowStamina, LowEitr, FoodExpiring, EmptyFood, RestedExpiring,
    Stagger, Parry, CriticalHit, ShieldBreak, PowerActivated, BossDefeated,
    Portal, Boss, Shield,
    Respawn, RaidEnd, PowerReady, RestedGained, RestedExpired, Biome, Skill, Recipe,
    Sleeping, Resting, Comfort, Healthy
}

internal sealed class Effects
{
    public static readonly Effect[] All = (Effect[])Enum.GetValues(typeof(Effect));
    private readonly float[] start = new float[All.Length];
    private readonly float[] end = new float[All.Length];
    private bool initialized, rested, cooling, staggered;
    private object raid;
    public readonly bool[] Enabled = new bool[All.Length];
    public bool Reduced { get; set; }
    public int ColdStrength { get; set; } = 12;
    public int WetStrength { get; set; } = 12;
    public int ComfortLevel { get; set; }
    public Effects()
    {
        Array.Fill(Enabled, true);
        foreach (var effect in All)
            (primary[(int)effect], accent[(int)effect]) = Defaults(effect);
    }
    public void Clear()
    {
        Array.Clear(end, 0, end.Length);
        initialized = rested = cooling = staggered = false;
        raid = null;
    }

    public void Transitions(float now, float? restedSeconds, bool stagger, bool cooldown,
        bool hasPower, object currentRaid, bool insideRaid)
    {
        bool buff = restedSeconds.HasValue;
        if (initialized && rested != buff)
            Fire(buff ? RestedGained : RestedExpired, now, buff ? 2 : 1.4f);
        rested = buff;
        Set(RestedExpiring, restedSeconds <= 60, now);
        if (stagger && !staggered) Fire(Stagger, now, .85f);
        staggered = stagger;
        if (initialized && cooling && !cooldown && hasPower) Fire(PowerReady, now, .95f);
        cooling = cooldown;
        // Leaving the radius does not end a raid. Boss events are separate.
        if (raid != null && currentRaid != raid)
        {
            Set(RaidStart, false, now);
            Fire(RaidEnd, now, 2);
            raid = null;
        }
        if (currentRaid != null && currentRaid != raid && insideRaid)
        {
            Fire(RaidStart, now, 3);
            raid = currentRaid;
        }
        initialized = true;
    }

    public void Fire(Effect effect, float now, float seconds = 1f)
    {
        int i = (int)effect;
        start[i] = now;
        end[i] = now + seconds;
    }

    public void Set(Effect effect, bool active, float now)
    {
        int i = (int)effect;
        if (!active) end[i] = 0;
        else if (end[i] <= now) Fire(effect, now, float.PositiveInfinity);
    }

    public void Resources(float hp, float stamina, float eitr, float maxEitr, int healthLimit,
        int staminaLimit, int eitrLimit, float now)
    {
        Set(LowHealth, healthLimit > 0 && hp <= healthLimit / 100f, now);
        Set(LowStamina, staminaLimit > 0 && stamina <= staminaLimit / 100f, now);
        Set(LowEitr, eitrLimit > 0 && maxEitr > 0 && eitr / maxEitr <= eitrLimit / 100f, now);
    }

    internal static bool Tick(Effect e) => e is Drowning or Burning or Freezing or Poison or Smoked or Tarred or Cold or Wet;
    private float TickDuration => Reduced ? .65f : .24f;
    internal bool TickVisible(float t) => t % 1.5f < TickDuration;

    public Effect Winner(float now) => FirstVisible(now, 1);

    private Effect FirstVisible(float now, int first)
    {
        for (int i = first; i < end.Length; i++)
        {
            if (!Enabled[i] || now >= end[i]) continue;
            var effect = (Effect)i;
            if ((effect == Cold && ColdStrength == 0) || (effect == Wet && WetStrength == 0)) continue;
            float t = now - start[i];
            if (Tick(effect) && !TickVisible(t)) continue;
            if (effect == FoodExpiring && t % 8 >= .8f) continue;
            // Food is cleared on death. Give the respawn animation time to finish.
            if (effect == EmptyFood && (t < 3 || (t - 3) % 12 >= 1.2f)) continue;
            if (effect == RestedExpiring && t % 6 >= 1.2f) continue;
            return effect;
        }
        return None;
    }

    public Effect Current { get; private set; }

    public int Render(float now)
    {
        var e = Current = Winner(now);
        int comfort = Enabled[(int)Comfort] ? ComfortLevel : 0;
        if (e is not (Cold or Wet)) return Color(e, now - start[(int)e], comfort, Reduced);
        // Both are tints. Never use a full-strength Wet tick as the base of Cold.
        var under = FirstVisible(now, (int)Wet + 1);
        int background = under == None ? 0 : Color(under, now - start[(int)under], comfort, Reduced);
        return WeatherTint(e, background, now - start[(int)e]);
    }

    private int WeatherTint(Effect effect, int background, float elapsed)
    {
        float phase = elapsed % 1.5f / TickDuration;
        if (phase >= 1) return background;
        int strength = effect == Cold ? ColdStrength : WetStrength;
        return Mix(background, Color(effect, elapsed, 0, Reduced), Wave(phase) * strength / 100f);
    }

    public int Preview(Effect effect, float elapsed)
    {
        if (effect is Cold or Wet) return WeatherTint(effect, Enabled[(int)Healthy] ? Color(Healthy, 0, 0, Reduced) : 0, elapsed);
        if (Tick(effect)) return TickVisible(elapsed) ? Color(effect, elapsed, 0, Reduced) : 0;
        return Color(effect, elapsed, 0, Reduced);
    }

    // Limit abrupt transitions too, including repeated damage and switching between effects.
    internal static int Soften(int previous, int target, float seconds)
    {
        if (target == Lights.Idle) return target;
        if (previous == Lights.Idle) previous = 0;
        int step = Math.Max(1, (int)(Math.Min(.1f, seconds) * 400));
        int Move(int shift)
        {
            int from = (previous >> shift) & 255, to = (target >> shift) & 255;
            return Math.Max(from - step, Math.Min(from + step, to));
        }
        return Move(16) << 16 | Move(8) << 8 | Move(0);
    }

    private static float Clamp(float x) => Math.Max(0, Math.Min(1, x));
    private static float Wave(float t) => .5f - .5f * (float)Math.Cos(t * 2 * Math.PI);
    private static float Beat(float t) => Math.Max(Clamp(1 - Math.Abs(t - .17f) * 6), .64f * Clamp(1 - Math.Abs(t - .51f) * 6));
    private static int Mix(int a, int b, float amount)
    {
        float k = Clamp(amount);
        int Channel(int shift) => (int)(((a >> shift) & 255) * (1 - k) + ((b >> shift) & 255) * k);
        return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
    }
    // Primary is the solid color or peak of a pulse. A second picker is only
    // needed for animations that move between two distinct colors.
    public static (int primary, int accent) Defaults(Effect e) => e switch
    {
        Death => (0xff0000, -1),
        Drowning => (0x0000a0, -1),
        Burning => (0xff0000, 0xff4600),
        Freezing => (0x6345ff, -1),
        Poison => (0xbaff00, -1),
        RaidStart => (0xff0000, 0xff7800),
        Damage => (Lights.Hit, -1),
        LowHealth => (Lights.Critical, -1),
        Smoked => (0xcf3100, -1),
        Tarred => (0x6200a0, -1),
        Cold => (0x00cfff, -1),
        Wet => (0x0045ff, -1),
        LowStamina => (Lights.Tired, -1),
        LowEitr => (0xa000ff, -1),
        FoodExpiring => (0xffdb00, -1),
        EmptyFood => (0xffb500, -1),
        RestedExpiring => (0xff7600, -1),
        Stagger => (0xff00a0, 0x7600ff),
        Parry => (0xffd400, 0xff6800),
        CriticalHit => (0xffb000, -1),
        ShieldBreak => (0xe400ff, -1),
        PowerActivated => (0x00ffa0, -1),
        BossDefeated => (0xff0000, -1),
        Portal => (0xff3900, 0xffd800),
        Boss => (0xbb0000, -1),
        Shield => (0x7400ff, -1),
        Respawn => (0xffffff, Lights.Ready),
        RaidEnd => (0x44ff00, Lights.Ready),
        PowerReady => (0x00ffff, -1),
        RestedGained => (0xff9900, Lights.Ready),
        RestedExpired => (0xff6700, -1),
        Biome => (0x00ff44, -1),
        Skill => (0xffcc00, -1),
        Effect.Recipe => (0x00ff88, -1),
        Sleeping => (0x00115c, -1),
        Resting => (0x00b000, -1),
        Comfort => (0x66ff00, -1),
        Healthy => (Lights.Ready, -1),
        _ => (Lights.Idle, -1)
    };

    private readonly int[] primary = new int[All.Length];
    private readonly int[] accent = new int[All.Length];
    public void SetColor(Effect e, int rgb, bool secondary = false) =>
        (secondary ? accent : primary)[(int)e] = rgb;

    // Rotate hue without adding a white component or changing the chosen brightness.
    private static int Rainbow(int rgb, float t)
    {
        int r = rgb >> 16, g = rgb >> 8 & 255, b = rgb & 255;
        int hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b));
        float span = hi - lo;
        if (span == 0 || t == 0) return rgb;
        float h = (hi == r ? (g - b) / span : hi == g ? 2 + (b - r) / span : 4 + (r - g) / span);
        h = (h + 6 + t * 6) % 6;
        int Channel(int offset) => lo + (int)Math.Round(span * Clamp(Math.Abs((h + offset) % 6 - 3) - 1));
        return Channel(0) << 16 | Channel(4) << 8 | Channel(2);
    }

    internal static int Dim(int color) => Mix(0, color, .52f);

    internal int Color(Effect e, float t, int comfort, bool reduced)
    {
        if (e == None) return Lights.Idle;
        if (e == Comfort) { e = Resting; comfort = 18; }
        float warmth = Clamp(comfort / 18f);
        float p = reduced ? .17f : t;
        int a = primary[(int)e], b = accent[(int)e];
        int Pulse(float floor, float phase) => Mix(0, a, floor + (1 - floor) * phase);
        int color = e switch
        {
            Death => Mix(a, 0, t / 2),
            Burning => Mix(a, b, Wave(p * 4 + (float)Math.Floor(p / 1.5f) * .37f)),
            RaidStart => Mix(a, b, Wave(p * 1.5f)),
            LowEitr => Pulse(.25f, Wave(p / 1.6f)),
            FoodExpiring => Pulse(.36f, Wave(p * 2)),
            EmptyFood => Pulse(.22f, Wave(p / 1.2f)),
            RestedExpiring => Pulse(.22f, Beat(p)),
            Stagger or Parry => Mix(a, b, p * 2),
            CriticalHit => Pulse(.36f, Beat(p)),
            ShieldBreak => p < .32f ? a : 0,
            PowerActivated => Pulse(.32f, 1 - Clamp(p)),
            BossDefeated => Rainbow(a, reduced ? 0 : p / 2.6f),
            Portal => Mix(a, b, Wave(p * 1.4f)),
            Boss => Pulse(.18f, Wave(p / 3)),
            Shield => Pulse(.34f, Wave(p * 1.2f)),
            Respawn or RaidEnd or RestedGained => Mix(a, b, t / 2),
            PowerReady or Effect.Recipe => Pulse(.14f, Beat(p)),
            RestedExpired => Pulse(.18f, 1 - Clamp(t / 1.4f)),
            Biome => Rainbow(a, reduced ? 0 : p / 1.6f),
            Skill => Pulse(.27f, Clamp(t)),
            Sleeping => Pulse(.15f, Wave(t / 5)),
            Resting => Mix(0, Mix(a, primary[(int)Comfort], warmth),
                .25f + warmth * .15f + Beat(p % 2) * (.75f - warmth * .15f)),
            _ => a
        };
        return reduced ? Dim(color) : color;
    }
}
