using Cultiway.Core.ActorAI;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>控制权在别处时，原版不会采集探索者作为目标或替试点角色选择任务。</summary>
internal static class PatchSubWorldActorOwnership
{
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.isInsideSomething))]
    private static void ShowAwayAsUnavailable(Actor __instance, ref bool __result)
    {
        __result |= ModClass.I?.SubWorldManager?.IsAway(__instance) == true;
    }

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.getHit))]
    private static bool OnlyActiveWorldMayHit(Actor __instance) => ModClass.I?.SubWorldManager?.IsAway(__instance) != true;

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.b2_checkCurrentEnemyTarget))]
    private static bool MaintainTarget(Actor __instance) => UseVanillaTasksWhenUnassigned(__instance);

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.b3_findEnemyTarget))]
    private static bool SeekTarget(Actor __instance) => UseVanillaTasksWhenUnassigned(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.b4_checkTaskVerifier))]
    private static bool CheckTask(Actor __instance) => SelectJob(__instance);

    private static bool UseVanillaTasksWhenUnassigned(Actor __instance)
    {
        if (ModClass.I?.SubWorldManager?.IsAway(__instance) == true ||
            Content.Autonomy.SettlementWatch.Sheltered(__instance)) return false;
        if (!AerialActors.Owns(__instance)) return !MainWorldActorTasks.Instance.Owns(__instance);
        AerialActors.Enroll(__instance);
        return false;
    }

    /// <summary>已经接管的活动者在空闲时也只向自主层请求下一项活动。</summary>
    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.b6_0_updateDecision))]
    private static bool SelectJob(Actor __instance) => UseVanillaTasksWhenUnassigned(__instance) &&
        Content.Pasture.HomeOf(__instance) == 0 && !Wildlife.Owns(__instance) && !Core.Combat.Tactical.CombatWorldService.ReservesAction(__instance);

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), nameof(Actor.b6_updateAI))]
    private static bool UpdateAction(Actor __instance, out bool __state)
    {
        __state = false;
        if (!UseVanillaTasksWhenUnassigned(__instance) || Core.Combat.Tactical.CombatWorldService.ReservesAction(__instance)) return false;
        if (Content.Pasture.Guide(__instance)) return false;
        if (!Wildlife.Owns(__instance))
        {
            __state = __instance.data != null && __instance.asset.civ && !__instance._update_done &&
                !__instance._beh_skip && !__instance.is_unconscious && !__instance._has_status_possessed;
            Content.Testing.SimulationLab.Active?.ActionWindow(__instance);
            return true;
        }
        Wildlife.Decide(__instance);
        return false;
    }

    /// <summary>等原动作交割完才唤醒日历调度器，回调内不抢占控制权。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.b6_updateAI))]
    private static void NotifyCompletion(Actor __instance, bool __state)
    {
        if (__state && __instance.data != null && __instance.isAlive())
            Content.Autonomy.PersonalPlans.Main.Completed(__instance);
    }

    /// <summary>特殊身体的原版受击回调会强行更换任务。受击只提前唤醒当地判断。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Dragon), nameof(Dragon.getHit))]
    private static bool WakeOnDragonHit(BaseSimObject pSelf, BaseSimObject pAttackedBy) => WakeOnDamage(pSelf, pAttackedBy);

    [HarmonyPatch(typeof(UFO), nameof(UFO.getHit))]
    private static bool WakeOnDamage(BaseSimObject pSelf, BaseSimObject pAttackedBy)
    {
        if (pSelf is not Actor actor || !AerialActors.Owns(actor)) return true;
        AerialActors.WakeUp(actor, pAttackedBy);
        return false;
    }

    /// <summary>液面变化交给同一套起降判断。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Dragon), nameof(Dragon.checkLiquid))]
    private static bool CheckLocalWater(Dragon __instance) => !AerialActors.Owns(__instance.actor);

    /// <summary>保留玩家唤醒操作，取消原版强制派工。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(UFO), nameof(UFO.click))]
    private static bool BeamOnClick(BaseSimObject pTarget, ref bool __result)
    {
        if (pTarget is not Actor actor || !AerialActors.Owns(actor)) return true;
        __result = AerialActors.Enroll(actor)?.OrderProjection() == true;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Dragon), nameof(Dragon.clickToWakeup))]
    private static bool WakeOnClick(BaseSimObject pTarget, ref bool __result)
    {
        if (pTarget is not Actor actor || !AerialActors.Owns(actor)) return true;
        AerialActors.WakeUp(actor, null);
        __result = true;
        return false;
    }
}
