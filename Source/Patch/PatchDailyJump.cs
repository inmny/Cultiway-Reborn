using HarmonyLib;
using UnityEngine;

namespace Cultiway.Patch;

/// <summary>只校正两种日常动作新产生的抛跳。外力、战斗和地图外死亡仍走原版。</summary>
internal static class PatchDailyJump
{
    /// <summary>起跳前排除已有外力和已经离地的人物，避免把击飞改成生活动作。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.poop))]
    private static void BeforePoop(Actor __instance, bool pApplyForce, out bool __state) =>
        __state = pApplyForce && CanJump(__instance);

    /// <summary>只在原版确实选择弹跳时修正方向。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.poop))]
    private static void AfterPoop(Actor __instance, bool __state)
    {
        if (__state) KeepInside(__instance);
    }

    /// <summary>记录儿童玩耍前是否站在地图内。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(BehActorRandomJump), nameof(BehActorRandomJump.execute))]
    private static void BeforePlay(Actor pActor, out bool __state) => __state = CanJump(pActor);

    /// <summary>保留原版高度与动作时长，朝内跳跃。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(BehActorRandomJump), nameof(BehActorRandomJump.execute))]
    private static void AfterPlay(Actor pActor, bool __state)
    {
        if (__state) KeepInside(pActor);
    }

    /// <summary>只有从地面发起的自主动作才可调整。</summary>
    private static bool CanJump(Actor actor) => !actor.under_forces && actor.position_height <= 0 && actor.inMapBorder();

    /// <summary>按原版离散重力求飞行时长上界，预留一次落地步长。</summary>
    private static void KeepInside(Actor actor)
    {
        if (!actor.under_forces || actor.velocity.z <= 0) return;
        float gravity = Mathf.Min(20f, actor.stats["mass"] * SimGlobals.m.gravity);
        float travel = gravity > 0 ? actor.velocity_speed *
            (2 * actor.velocity.z / (.3f * gravity) + 2 * World.world.fixed_delta_time) : float.PositiveInfinity;
        actor.velocity.x = Inward(actor.current_position.x, actor.velocity.x, travel, MapBox.width);
        actor.velocity.y = Inward(actor.current_position.y, actor.velocity.y, travel, MapBox.height);
    }

    /// <summary>越界方向向内反射，两边均放不下时只保留另一轴的速度。</summary>
    private static float Inward(float position, float speed, float travel, int size)
    {
        float end = position + speed * travel;
        if (end >= 0 && end < size) return speed;
        float opposite = position - speed * travel;
        return opposite >= 0 && opposite < size ? -speed : 0;
    }
}
