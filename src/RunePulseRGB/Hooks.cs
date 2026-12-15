using HarmonyLib;
using UnityEngine;

namespace RunePulseRGB;

[HarmonyPatch]
internal static class Hooks
{
    internal static Plugin Target;
    private static bool Local(Character character) => character && character == Player.m_localPlayer;

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.OnDeath))]
    private static void Death(Player __instance)
    {
        if (Local(__instance)) Target.Died();
    }

    // The game emits these exact effect lists only on successful timed blocks
    // and bonus damage to staggered enemies. Ignore other players' effects.
    [HarmonyPostfix, HarmonyPatch(typeof(EffectList), nameof(EffectList.Create))]
    private static void Combat(EffectList __instance, Transform __2, ZDOID __5)
    {
        var local = Player.m_localPlayer;
        if (!local || __5 == ZDOID.None) return;
        if (__instance == local.m_perfectBlockEffect)
            Target.Signal(Effect.Parry, .65f);
        else if (__2 && __5 == local.GetZDOID() && __2.TryGetComponent<Character>(out var victim)
            && __instance == victim.m_critHitEffects)
            Target.Signal(Effect.CriticalHit, .75f);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SE_Shield), nameof(SE_Shield.IsDone))]
    private static void Broken(SE_Shield __instance, bool __result, float ___m_damage, float ___m_totalAbsorbDamage)
    {
        if (__result && ___m_damage > ___m_totalAbsorbDamage && Local(__instance.m_character))
            Target.Signal(Effect.ShieldBreak, .85f);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Game), nameof(Game.RPC_RegisterKill))]
    private static void Kill(int __2)
    {
        if (__2 > 0 && Player.m_localPlayer) Target.Signal(Effect.BossDefeated, 3);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.ActivateGuardianPower))]
    private static void Power(Player __instance)
    {
        if (!Local(__instance)) return;
        __instance.GetGuardianPowerHUD(out var power, out float cooldown);
        if (power && cooldown <= 0) Target.Signal(Effect.PowerActivated, 1.1f);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(TeleportWorld), nameof(TeleportWorld.Teleport))]
    private static void Portal(Player __0)
    {
        if (Local(__0) && __0.IsTeleporting()) Target.Signal(Effect.Portal, 2.5f);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Player), "AddKnownBiome")]
    private static void Discovery(Player __instance, BiomeSector __0)
    {
        if (Local(__instance) && !__instance.IsBiomeKnown(__0)) Target.Signal(Effect.Biome, 1.6f);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.OnSkillLevelup))]
    private static void Skill(Player __instance)
    {
        if (Local(__instance)) Target.Signal(Effect.Skill, 1.2f);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Player), "AddKnownRecipe")]
    private static void RecipeUnlock(Player __instance, Recipe __0)
    {
        if (Local(__instance) && !__instance.IsRecipeKnown(__0.m_item.m_itemData.m_shared.m_name))
            Target.Signal(Effect.Recipe, 1.3f);
    }
}
