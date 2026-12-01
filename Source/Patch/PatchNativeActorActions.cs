using Cultiway.Core.Visuals.ActorActions;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Patch;

/// <summary>把已经发生的原版行为交给人物动作显示。</summary>
internal static class PatchNativeActorActions
{
    /// <summary>原版出手后按实际装备显示拳脚、刺击、斩击或射击。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.punchTargetAnimation))]
    private static void Attack(Actor __instance, Vector3 pDirection, bool pFlip, bool pReverse)
    {
        if (!pFlip) return;
        EquipmentAsset weapon = __instance.hasWeapon() ? __instance.getWeaponAsset() : null;
        ActorActionId action = pReverse ? ActorActionId.Shoot : weapon?.group_id switch
        {
            "spear" or "staff" => ActorActionId.Thrust,
            "hammer" or "axe" => ActorActionId.Heavy,
            null => ActorActionId.Unarmed,
            _ => ActorActionId.Slash
        };
        ActorActions.Play(__instance, action, ActorActionSource.NativeAttack,
            (Vector2)pDirection - __instance.current_position);
    }

    /// <summary>落地动作来自原版已经结束的实际飞行。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.actionLanded))]
    private static void Land(Actor __instance) => ActorActions.Play(__instance, ActorActionId.Land, ActorActionSource.Reaction);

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
        ActorActions.Clear();
        ActorActionControl.Clear();
    }
}
