using Cultiway.Content.KnightCombat;
using System.Runtime.CompilerServices;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.Combat;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Patch;

/// <summary>把已经发生的原版行为交给人物动作显示。</summary>
internal static class PatchNativeActorActions
{
    /// <summary>短间隔重复出手时轮换短动作，不推进游戏随机数。</summary>
    private sealed class Rhythm
    {
        internal int Beat;
        internal double Last;
        internal Item Weapon;
    }
    private static ConditionalWeakTable<ActorData, Rhythm> rhythms = new();

    /// <summary>原版出手后按实际装备显示拳脚、刺击、斩击或射击。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.punchTargetAnimation))]
    private static void Attack(Actor __instance, Vector3 pDirection, bool pFlip, bool pReverse)
    {
        if (!pFlip) return;
        EquipmentAsset weapon = __instance.hasWeapon() ? __instance.getWeaponAsset() : null;
        var rhythm = rhythms.GetOrCreateValue(__instance.data);
        double now = World.world.getCurWorldTime();
        Item held = __instance.getWeapon();
        if (now - rhythm.Last > 2.2 || rhythm.Weapon != held) rhythm.Beat = 0;
        rhythm.Last = now;
        rhythm.Weapon = held;
        var action = WeaponCombatProfile.For(weapon?.group_id).Attack(pReverse, rhythm.Beat++);
        ActorActions.Play(__instance, action, ActorActionSource.NativeAttack,
            (Vector2)pDirection - __instance.current_position);
    }

    /// <summary>落地动作来自原版已经结束的实际飞行。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.actionLanded))]
    private static void Land(Actor __instance)
    {
        if (!__instance.under_forces)
            ActorActions.Pulse(__instance, ActorReactionKind.Land, default, World.world.getCurWorldTime());
    }

    /// <summary>原版已经判定格挡时压低一拍，构造接触在自己的真实触点统一显示。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.checkAttackFor))]
    private static void Defended(AttackData pData, BaseSimObject pTargetToCheck, AttackDataResult __result)
    {
        if (__result.state is not (ApplyAttackState.Block or ApplyAttackState.Deflect) || !pTargetToCheck.isActor() ||
            DamageResolutionContext.ForAttack(pData.initiator.getID(), pTargetToCheck.getID())?.ContactPoint != null) return;
        ActorActions.Pulse(pTargetToCheck.a, ActorReactionKind.Guard,
            pTargetToCheck.current_position - (Vector2)pData.initiator_position, World.world.getCurWorldTime());
    }

    /// <summary>只有已经消耗的食物会带来进食动作。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.consumeFoodResource))]
    private static void Eat(Actor __instance) => ActorActions.Play(__instance, ActorActionId.Drink, ActorActionSource.Activity);

    /// <summary>已经吃下地面植物的角色使用同一进食动作。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.consumeTopTile))]
    private static void Graze(Actor __instance) => Eat(__instance);

    /// <summary>角色池清空前解除原世界的显示。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
    private static void Clear()
    {
        rhythms = new();
        ActorActions.Clear();
        ActorActionControl.Clear();
    }
}
