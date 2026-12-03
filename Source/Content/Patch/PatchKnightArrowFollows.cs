using System;
using System.Runtime.CompilerServices;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>让原版箭矢的真实伤害沿同一套接续规则确认。</summary>
internal static class PatchKnightArrowFollows
{
    /// <summary>同一轮射出的各支箭共享原施放的规则与限额。</summary>
    private static readonly ConditionalWeakTable<Projectile, Arrow> arrows = new();

    /// <summary>只在当前原版箭矢检查命中时提供该支箭的实际来源。</summary>
    [ThreadStatic] private static Arrow current;

    /// <summary>已离弦箭矢的真实放箭身份与回报接口。</summary>
    private sealed class Arrow(long source, Vector2 forward, Action<SpellEvent, Vector2> confirm)
    {
        internal readonly long Source = source;
        internal readonly Vector2 Forward = forward;
        internal readonly Action<SpellEvent, Vector2> Confirm = confirm;
    }

    /// <summary>仅登记实际带接续的箭矢，其余原版箭不分配记录。</summary>
    internal static void Track(Projectile projectile, long source, Vector2 forward, Action<SpellEvent, Vector2> confirm)
    {
        if (projectile != null && confirm != null) arrows.Add(projectile, new Arrow(source, forward, confirm));
    }

    /// <summary>箭被反弹或原版把对象回收再用时，旧施放不再取得结果。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Projectile), nameof(Projectile.start))]
    private static void Reset(Projectile __instance) => arrows.Remove(__instance);

    /// <summary>原版检查实际落点时，只借用本次箭矢的作用域。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Projectile), "checkHitOnNearbyUnits")]
    private static void Enter(Projectile __instance, out Arrow __state)
    {
        __state = current;
        arrows.TryGetValue(__instance, out current);
    }

    /// <summary>恢复外层作用域，保持其他原版投射物行为。</summary>
    [HarmonyFinalizer, HarmonyPatch(typeof(Projectile), "checkHitOnNearbyUnits")]
    private static Exception Leave(Exception __exception, Arrow __state)
    {
        current = __state;
        return __exception;
    }

    /// <summary>按原版受击队列等待实际扣血，落空和防住时没有扣血接续。</summary>
    internal static DamageObservation Observe(in AttackData attack, BaseSimObject target)
    {
        Arrow arrow = current;
        if (arrow == null || !attack.is_projectile || target?.isActor() != true ||
            attack.initiator.getID() != arrow.Source) return null;
        long id = target.getID();
        Vector3 point = attack.hit_position;
        MapBox map = World.world;
        return new DamageObservation(arrow.Source, id, damage =>
        {
            if (World.world == map && damage.HealthLost > 0)
                arrow.Confirm(new SpellEvent(SpellEventKind.Damage, point, id, damage.HealthLost, arrow.Forward),
                    arrow.Forward);
        }) { TargetIdentity = target.a.data };
    }
}
