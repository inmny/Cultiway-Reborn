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
