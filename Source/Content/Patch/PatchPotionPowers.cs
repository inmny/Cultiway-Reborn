using Cultiway.Content.ExternalPotions;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>只在对应魔药或仪式生效时改变原版行为。</summary>
internal static class PatchPotionPowers
{
    /// <summary>仅已接战的争夺对手与协战卫狼跳过原版打架认输，其他伤害和控制照常结算。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.checkSpecialAttackLogic))]
    private static bool Duel(Actor __instance, Actor pAttacker, float pInitialDamage, ref float pDamageFinal)
    {
        if (!PotionRivalry.MortalCombat(pAttacker, __instance)) return true;
        pDamageFinal = pInitialDamage;
        return false;
    }

    /// <summary>只在生命仪式期间放宽个人在世子女上限，不改物种、世界人口和生育许可。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.getMaxOffspring))]
    private static void FamilyLimit(Actor __instance, ref int __result)
    {
        if (__result > 0) __result += PotionRites.HouseholdBonus(__instance);
    }

    /// <summary>胎生在原版分娩完成后只抽一次，不再调用分娩入口。</summary>
    /// <param name="pActor">分娩者。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BabyMaker), nameof(BabyMaker.makeBabyFromPregnancy))]
    private static void Twins(Actor pActor) => ExtraChild(pActor, pActor.lover, false);

    /// <summary>即时出生物种使用同一次额外多胎判定。</summary>
    /// <param name="pParentA">第一位亲本。</param>
    /// <param name="pParentB">第二位亲本。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(BabyMaker), nameof(BabyMaker.makeBabiesViaSexual))]
    private static void ImmediateTwins(Actor pParentA, Actor pParentB) => ExtraChild(pParentA, pParentB, true);

    /// <summary>仅为已完成的自然生育增加一次机会。沿用原版新生儿、遗传和亲缘登记。</summary>
    /// <param name="a">第一位亲本。</param>
    /// <param name="b">第二位亲本。</param>
    /// <param name="immediate">是否当场出生。</param>
    private static void ExtraChild(Actor a, Actor b, bool immediate)
    {
        if (!PotionRites.FamilyBlessing(a, b) || b == null || !a.isAlive() || !b.isAlive() ||
            a.city == null || a.city != b.city || !a.city.hasFreeHouseSlots() ||
            !WorldLawLibrary.world_law_civ_babies.isEnabled() || a.hasReachedOffspringLimit() ||
            b.hasReachedOffspringLimit() || BabyHelper.isMetaLimitsReached(a) ||
            !a.haveNutritionForNewBaby() || !Randy.randomChance(.25f)) return;
        if (immediate) BabyMaker.newImmediateBabySpawn(a, b);
        else BabyMaker.makeBaby(a, b, pAddToFamily: true);
    }

    /// <summary>不死之印只抵御自然死亡，受击和饥饿仍按原规则结算。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.checkNaturalDeath))]
    private static bool Age(Actor __instance, ref bool __result)
    {
        var p = PotionWorld.Get(__instance);
        if (p == null || !p.Divine && !(p.Active && p.Path == Pathway.Miracle)) return true;
        __result = false;
        return false;
    }

    /// <summary>灭国由原版管理器确认，单次死亡不提前完成仪式。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(KingdomManager), nameof(KingdomManager.removeObject))]
    private static void Removed(Kingdom pKingdom)
    {
        if (!ModClass.I.WorldSaves.Restoring && pKingdom?.data != null) PotionRites.Vanished(pKingdom.id);
    }

    /// <summary>不修改户籍，伪装时仅临时借用名字。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.getName))]
    private static void Alias(Actor __instance, ref string __result)
    {
        var p = PotionWorld.Get(__instance);
        if (p == null || p.Mask <= 0 || p.FormUntil <= PotionWorld.TimeOf(__instance)) return;
        var model = World.world.units.get(p.Mask);
        if (!FormationSpace.Together(__instance, model, out _, out _, out _)) return;
        string name = model.data.name;
        if (!string.IsNullOrEmpty(name)) __result = name;
    }

    /// <summary>奇迹仪式中只自卫。影遁阻止直接锁定，兽语安抚动物。范围伤害仍可命中。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BaseSimObject), nameof(BaseSimObject.canAttackTarget))]
    private static void Conceal(BaseSimObject __instance, BaseSimObject pTarget, ref bool __result)
    {
        if (!__result || pTarget == null) return;
        if (__instance.a is Actor actor && Cultiway.Const.GeneralSettings.EnableSkillSystems &&
            PotionWorld.Get(actor) is { Active: true, Path: Pathway.Miracle } candidate &&
            candidate.FrenzyUntil <= PotionWorld.TimeOf(actor) && !ControllableUnit.isControllingUnit(actor) &&
            actor.attackedBy != pTarget && (pTarget.a == null ||
                pTarget.a.attack_target != actor && !actor.isInAggroList(pTarget.a)))
        {
            __result = false;
            return;
        }
        if (pTarget.a == null) return;
        var p = PotionWorld.Get(pTarget.a);
        if (p == null) return;
        if (p.Rank == 1 && __instance.a != null && (PotionWorld.Book.Protected(__instance.a.id, pTarget.a.id) ||
            PotionRivalry.ProtectedFromWolf(__instance.a.id, pTarget.a.id)))
        {
            __result = false;
            return;
        }
        if (p.HiddenUntil > PotionWorld.TimeOf(pTarget.a) || p.HasKey((int)Pathway.Miracle * 10 + 9) &&
            __instance.a != null && __instance.a.isAnimal() && pTarget.a.attack_target != __instance)
            __result = false;
    }
}
