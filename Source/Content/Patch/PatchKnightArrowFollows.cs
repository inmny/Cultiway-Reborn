using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Patch;

/// <summary>让原版箭矢的真实伤害沿同一套接续规则确认。</summary>
internal static class PatchKnightArrowFollows
{
    /// <summary>同一轮射出的各支箭共享原施放的规则与限额。</summary>
    private static readonly ConditionalWeakTable<Projectile, Arrow> arrows = new();
    /// <summary>只为当前飞行且带装饰的箭开一张世界画层。</summary>
    private static ArrowDecorations visuals;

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
    internal static void Track(Projectile projectile, Actor source, Vector2 forward,
        Action<SpellEvent, Vector2> confirm, string[] decorations)
    {
        if (projectile == null || confirm == null) return;
        var arrow = new Arrow(source.id, forward, confirm);
        arrows.Add(projectile, arrow);
        visuals ??= (ArrowDecorations)PixelWorldCast.Start("knight.arrow_decorations",
            new PixelWorldCastInput(source, projectile.getCurrentPosition(), forward.x >= 0f, source.kingdom),
            _ => new ArrowDecorations(), ownsCaster: false);
        visuals?.Add(projectile, arrow, decorations);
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

    /// <summary>读原版箭在当前帧的真实位置和高度，实际飞行的箭沿原版箭身绘制尾迹和可能的装饰。</summary>
    private sealed class ArrowDecorations : PixelWorldCast
    {
        private WorldSpellBrush brush;
        private readonly List<(Projectile Projectile, Arrow Arrow, string[] Tags, double Started)> flying = new();
        protected override bool HoldsCaster => false;
        protected override bool SurvivesSource => true;
        protected override void Begin(PixelWorldCastInput input) => brush = Own(new WorldSpellBrush(Root));
        protected override void OnCancel() => visuals = null;

        /// <summary>同一批离弦的箭各自温和点亮，仍共用一张画层。</summary>
        internal void Add(Projectile projectile, Arrow arrow, string[] tags) =>
            flying.Add((projectile, arrow, tags, Map.getCurWorldTime()));

        /// <summary>贴着真实离手位置绘制一道短的箭尾气流。</summary>
        private void DrawWake(Vector3 at, Vector2 direction)
        {
            Vector3 along = direction;
            brush.Line(at - along * .68f, at - along * .055f, .079f, "#7B664C", .68f);
            brush.Line(at - along * .48f, at - along * .06f, .043f, "#E2C589", .84f);
            brush.Line(at - along * .20f, at, .033f, "#FFF0BF", .86f);
        }

        protected override void Advance(float elapsed)
        {
            brush.Begin(elapsed);
            for (int index = flying.Count - 1; index >= 0; index--)
            {
                var (projectile, arrow, tags, started) = flying[index];
                if (projectile.isFinished() || projectile.isTargetReached() ||
                    !arrows.TryGetValue(projectile, out var current) || current != arrow)
                {
                    flying.RemoveAt(index);
                    continue;
                }
                Vector2 foot = projectile.getCurrentPosition();
                if (!SpatialVisualEffects.IsRelevant(foot, 2f)) continue;
                Vector3 point = new(foot.x, foot.y, projectile.getCurrentHeight());
                Vector2 direction = projectile.getTargetVector() - projectile.getStartVector();
                if (direction.sqrMagnitude < .0001f) direction = arrow.Forward;
                else direction.Normalize();
                DrawWake(point, direction);
                if (tags is not { Length: > 0 }) continue;
                var frame = new SpellFrame(point, direction, Vector3.one,
                    (float)(Map.getCurWorldTime() - started), 1f, projectile.GetHashCode());
                var volume = new SpellVolume(point, new Vector3(.08f, .27f, .10f), direction, true);
                foreach (string tag in tags)
                    if (SpellV4Decorations.Painters.TryGetValue(tag, out var draw)) draw(frame, volume, brush);
            }
            brush.Publish();
            if (flying.Count == 0) Complete();
        }
    }
}
