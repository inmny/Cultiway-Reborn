using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>把木鳞接在现有原版弹丸拦截点，保留路径上先碰到的其他屏障。</summary>
internal static class PatchBarkScaleProjectile
{
    /// <summary>用原版结束状态回收已经停下的箭。</summary>
    private static readonly Action<Projectile, ProjectileState> SetState =
        AccessTools.MethodDelegate<Action<Projectile, ProjectileState>>(AccessTools.Method(typeof(Projectile), "setState"));

    /// <summary>从同一次原版拦截带到紧接着的原版碰撞回调。</summary>
    private static Projectile stoppedArrow;

    /// <summary>本步可能发生的木鳞接触，保留未经缩短的入射方向。</summary>
    /// <param name="scale">路径上的第一片木鳞。</param>
    /// <param name="point">箭进入木鳞表面的点。</param>
    /// <param name="direction">原版本步的行进方向。</param>
    private readonly struct Crossing(BarkScaleCast scale, Vector3 point, Vector3 direction)
    {
        /// <summary>本步可能命中的木鳞和它对应的箭路资料。</summary>
        internal readonly BarkScaleCast Scale = scale;
        internal readonly Vector3 Point = point, Direction = direction;
    }

    /// <summary>截短原有屏障查询到第一片木鳞，让前面的拦截照常优先。</summary>
    /// <param name="projectile">原版这一步正在推进的弹丸。</param>
    /// <param name="from">原版本步开始处。</param>
    /// <param name="to">原版本步预计终点。</param>
    /// <param name="__state">保存可能发生的木鳞接触。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(ConstructedAbilityService), nameof(ConstructedAbilityService.InterceptProjectile))]
    private static void LimitPath(Projectile projectile, Vector3 from, ref Vector3 to, out Crossing __state)
    {
        __state = default;
        if (projectile.asset?.id != "arrow" || !projectile.canBeCollided()) return;
        BarkScaleCast scale = BarkScaleCast.FirstAlong(from, to, out Vector3 point);
        if (scale == null) return;
        __state = new Crossing(scale, point, to - from);
        to = point;
    }

    /// <summary>前方没有更近的拦截时才消耗木鳞，使用原有入口写回箭的触点。</summary>
    /// <param name="projectile">原版实际来箭。</param>
    /// <param name="hit">写回原版箭的停止位置。</param>
    /// <param name="__state">本步可能发生的木鳞接触。</param>
    /// <param name="__result">原有拦截是否已接住本支箭。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(ConstructedAbilityService), nameof(ConstructedAbilityService.InterceptProjectile))]
    private static void Confirm(Projectile projectile, ref Vector3 hit, Crossing __state, ref bool __result)
    {
        if (__result || __state.Scale == null) return;
        __state.Scale.Strike(__state.Point, __state.Direction);
        MarkStopped(projectile);
        hit = __state.Point;
        __result = true;
    }

    internal static void MarkStopped(Projectile projectile) => stoppedArrow = projectile;

    /// <summary>只把刚被木鳞接住的箭收掉，避免原版碰撞让它重飞。</summary>
    /// <param name="__instance">原版正要处理碰撞的弹丸。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Projectile), nameof(Projectile.getCollided))]
    private static bool StopArrow(Projectile __instance)
    {
        if (__instance != stoppedArrow) return true;
        stoppedArrow = null;
        SetState(__instance, ProjectileState.ToRemove);
        return false;
    }
}
