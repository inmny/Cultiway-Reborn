using System.Collections.Generic;
using System.Reflection.Emit;
using Cultiway.Core.Combat;
using HarmonyLib;
using Cultiway.Utils.Extension;

namespace Cultiway.Patch;

/// <summary>只在原版攻击附效处理本次目标时携带来源。世界事件和复苏沿用自己的时钟。</summary>
internal static class PatchCombatControl
{
    /// <summary>原版投射物通过地形作用对范围内每人分别震晕和施力。保留其来源及实际目标。
    /// 玩家神力和无主地形事件仍由原版直接处理。</summary>
    [HarmonyTranspiler, HarmonyPatch(typeof(MapBox), nameof(MapBox.applyForceOnTile))]
    private static IEnumerable<CodeInstruction> ResolveArea(IEnumerable<CodeInstruction> instructions)
    {
        var stun = AccessTools.Method(typeof(Actor), nameof(Actor.makeStunned));
        var force = AccessTools.Method(typeof(Actor), nameof(Actor.calculateForce));
        var areaStun = AccessTools.Method(typeof(PatchCombatControl), nameof(Stun));
        var areaForce = AccessTools.Method(typeof(PatchCombatControl), nameof(Push));
        foreach (var call in instructions)
        {
            var replace = call.Calls(stun) ? areaStun : call.Calls(force) ? areaForce : null;
            if (replace == null)
            {
                yield return call;
                continue;
            }
            // 实例方法第七个形参是 pByWho。
            yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)7).MoveLabelsFrom(call);
            yield return new CodeInstruction(OpCodes.Call, replace).MoveBlocksFrom(call);
        }
    }

    private static void Stun(Actor actor, float seconds, BaseSimObject source)
    {
        using var scope = new CombatControl.SourceScope(source as Actor, actor);
        actor.makeStunned(seconds);
    }

    private static void Push(Actor actor, float x, float y, float endX, float endY, float amount, float height,
        bool stopJob, BaseSimObject source)
    {
        if (source is Actor attacker)
        {
            if (!CombatControl.AcceptImpulse(actor, attacker, amount)) return;
            float scale = actor.GetExtend().ForceResponseScale(attacker);
            amount *= scale;
            height *= scale;
        }
        actor.calculateForce(x, y, endX, endY, amount, height, stopJob);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.attackTargetActions))]
    private static void Begin(Actor __instance, BaseSimObject pTarget, out CombatControl.SourceScope __state) =>
        __state = new CombatControl.SourceScope(__instance, pTarget as Actor);

    [HarmonyFinalizer, HarmonyPatch(typeof(Actor), nameof(Actor.attackTargetActions))]
    private static void End(CombatControl.SourceScope __state) => __state.Dispose();

    /// <summary>战斗昏迷先交给原生状态检查免疫。用状态本身约束行动，避免免疫或唤醒后仍有等待。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.makeStunned))]
    private static bool BeforeStun(Actor __instance, float pTime)
    {
        if (CombatControl.SourceFor(__instance) == null) return true;
        if (__instance.addStatusEffect("stunned", pTime))
        {
            __instance.cancelAllBeh();
            __instance.finishAngryStatus();
        }
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.addStatusEffect), typeof(StatusAsset), typeof(float), typeof(bool))]
    private static bool Before(Actor __instance, StatusAsset pStatusAsset, ref float pOverrideTimer)
    {
        Actor source = CombatControl.SourceFor(__instance);
        if (source == null || source == __instance || !__instance.isAlive()) return true;
        ControlGroup group = CombatControl.Group(pStatusAsset);
        if (group == ControlGroup.None) return true;
        float asked = pOverrideTimer > 0f ? pOverrideTimer : pStatusAsset.duration;
        pOverrideTimer = CombatControl.Duration(__instance.GetExtend(), group, asked, CombatControl.SourcePower(source));
        if (pOverrideTimer > 0f && (!__instance.getStatusesDict().TryGetValue(pStatusAsset.id, out var active) ||
            !active.is_finished && active.getRemainingTime() < pOverrideTimer)) return true;
        CombatControl.Trace(__instance, source, pStatusAsset.id, 0f);
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.addStatusEffect), typeof(StatusAsset), typeof(float), typeof(bool))]
    private static void Applied(Actor __instance, StatusAsset pStatusAsset, bool __result)
    {
        if (!__result || CombatControl.Group(pStatusAsset) == ControlGroup.None ||
            !__instance.getStatusesDict().TryGetValue(pStatusAsset.id, out var status)) return;
        var source = CombatControl.SourceFor(__instance);
        if (source == null) CombatControl.Trace(__instance, null, pStatusAsset.id, (float)status.getRemainingTime());
        else CombatControl.Confirm(__instance, source, pStatusAsset.id, CombatControl.Group(pStatusAsset),
            (float)status.getRemainingTime());
    }
}
