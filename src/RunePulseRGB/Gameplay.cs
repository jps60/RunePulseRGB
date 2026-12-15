using UnityEngine;
using static RunePulseRGB.Effect;

namespace RunePulseRGB;

public sealed partial class Plugin
{
    private readonly Effects effects = new();
    private Player player;
    private bool dead;
    private float nextSample;

    private void OnDamage(float amount, Character attacker)
    {
        if (amount > 0) Signal(Damage, flash.Value / 1000f);
    }

    internal void Signal(Effect effect, float duration)
    {
        effects.Fire(effect, Time.realtimeSinceStartup, duration);
    }

    private void Track(Player next)
    {
        if (ReferenceEquals(next, player)) return;
        if (!ReferenceEquals(player, null)) player.m_onDamaged -= OnDamage;
        player = next;
        if (player) player.m_onDamaged += OnDamage;
        nextSample = 0;
        if (!dead) effects.Clear();
    }

    internal void Died()
    {
        if (dead) return;
        dead = true;
        effects.Clear();
        Signal(Death, float.PositiveInfinity);
    }

    private int Gameplay(float now)
    {
        Track(Player.m_localPlayer);
        if (!Game.instance || Game.instance.IsShuttingDown())
        {
            dead = false;
            effects.Clear();
            return Lights.Idle;
        }
        if (!player) return dead ? effects.Render(now) : Lights.Idle;
        if (player.IsDead()) Died();
        else
        {
            if (dead)
            {
                dead = false;
                effects.Clear();
                Signal(Respawn, 2);
                nextSample = 0;
            }
            if (now >= nextSample)
            {
                Sample(now);
                nextSample = now + .08f;
            }
        }
        return effects.Render(now);
    }

    private void Sample(float now)
    {
        var se = player.GetSEMan();
        void Set(Effect effect, bool active) => effects.Set(effect, active, now);
        Set(Healthy, true);
        effects.Resources(player.GetHealthPercentage(), player.GetStaminaPercentage(), player.GetEitr(),
            player.GetMaxEitr(), health.Value, stamina.Value, eitr.Value, now);
        Set(Burning, se.HaveStatusEffect(SEMan.s_statusEffectBurning));
        Set(Poison, se.HaveStatusEffect(SEMan.s_statusEffectPoison));
        Set(Wet, se.HaveStatusEffect(SEMan.s_statusEffectWet));
        Set(Cold, se.HaveStatusEffect(SEMan.s_statusEffectCold));
        Set(Freezing, se.HaveStatusEffect(SEMan.s_statusEffectFreezing));
        Set(Smoked, se.HaveStatusEffect(SEMan.s_statusEffectSmoked));
        Set(Tarred, se.HaveStatusEffect(SEMan.s_statusEffectTared));
        Set(Drowning, player.IsSwimming() && !player.IsOnGround() && !player.HaveStamina());

        bool hasShield = false;
        foreach (var status in se.GetStatusEffects())
            if (status is SE_Shield) { hasShield = true; break; }
        Set(Shield, hasShield);
        Set(Sleeping, player.IsSleeping());
        Set(Resting, se.HaveStatusEffect(SEMan.s_statusEffectResting));
        effects.ComfortLevel = player.GetComfortLevel();
        var buff = se.GetStatusEffect(SEMan.s_statusEffectRested);
        var foods = player.GetFoods();
        bool expiring = false;
        foreach (var food in foods)
            if (food.m_time <= 60) { expiring = true; break; }
        Set(EmptyFood, foods.Count < 3);
        Set(FoodExpiring, expiring);

        var boss = EnemyHud.instance ? EnemyHud.instance.GetActiveBoss() : null;
        Set(Boss, boss && !boss.IsDead());
        var events = RandEventSystem.instance;
        var current = events ? events.GetCurrentRandomEvent() : null;
        effects.Transitions(now, buff ? buff.GetRemaningTime() : null, player.IsStaggering(),
            player.m_guardianPowerCooldown > 0, !string.IsNullOrEmpty(player.GetGuardianPowerName()),
            current, current != null && current == events.GetActiveEvent());
    }
}
