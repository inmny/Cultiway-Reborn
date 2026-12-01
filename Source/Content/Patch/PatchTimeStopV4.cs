using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using HarmonyLib;

namespace Cultiway.Content.Patch;

/// <summary>在原版人物更新入口暂停行为、重力和动作计时，保留原来的任务、路线及速度。</summary>
internal static class PatchTimeStopV4
{
    /// <summary>并行更新在倒计时和受力前停住，后面的行动阶段沿用原版跳过标记。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updateParallelChecks))]
    private static bool Update(Actor __instance)
    {
        if (!TimeStopV4.StopsActor(__instance)) return true;
        ConstructedActorImpulse.HoldTime(__instance, World.world.getCurWorldTime());
        __instance.skipUpdates();
        return false;
    }

    /// <summary>原版船客在动作标记之外跟着船走，冻结时保留自己的位置。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.u1_checkInside))]
    private static bool Ride(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>原版悬浮在单独步骤更新。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updateHover))]
    private static bool Hover(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>暂停已经排队的着地动作，等原受力过程恢复后再处理。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.actionLanded))]
    private static bool Land(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>暂停原版晚于行动步骤的角色抖动。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updateShake))]
    private static bool Shake(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>暂停独立于行动流程的消耗。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updateNutritionDecay))]
    private static bool Eat(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>暂停独立于行动流程的授粉动作。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updatePollinate))]
    private static bool Pollinate(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>附身角色和自主角色遵守同一个时停范围。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.updatePossessedMovementTowards))]
    private static bool PossessedMove(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>冻结者的直接攻击请求在进入原版和模组结算前被挡住。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.tryToAttack))]
    private static bool Attack(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>原版外力不能替换被冻结的人物已经保留的速度。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.addForce))]
    private static bool Force(Actor __instance) => !TimeStopV4.StopsActor(__instance);

    /// <summary>主动能力沿用现有封术入口，拒绝冻结的人物主动或受控出手。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(ActiveAbilityService), nameof(ActiveAbilityService.IsSilenced))]
    private static void Ability(in SkillCasterContext context, ref bool __result)
    {
        __result |= TimeStopV4.StopsActor(context.Owner.Base) || TimeStopV4.StopsActor(context.Carrier.Base);
    }

    /// <summary>世界清空前撤掉范围，旧世界的施放收尾也无法影响后来的区域。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void Clear() => TimeStopV4.Clear();
}
