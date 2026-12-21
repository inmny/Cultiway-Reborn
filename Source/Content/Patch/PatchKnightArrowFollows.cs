using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using Point = System.Numerics.Vector3;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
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

    /// <summary>原版处理普通飞箭时的真实出手身份。</summary>
    [ThreadStatic] private static Arrow nativeArrow;

    /// <summary>离手后保留本箭纪实和出手身份，受击回报仍沿用该次施放。</summary>
    private sealed class Arrow(Actor source, Vector2 forward, Action<SpellEvent, Vector2> confirm,
        KnightArrowFlight flight, bool strong, ConstructionWorldScope scope, float power)
    {
        internal readonly long Source = source.id;
        internal readonly ActorData Identity = source.data;
        internal readonly MapBox Map = World.world;
        internal readonly Vector2 Forward = forward;
        internal readonly Action<SpellEvent, Vector2> Confirm = confirm;
        internal readonly KnightArrowFlight Flight = flight;
        internal readonly bool Strong = strong;
        internal readonly ConstructionWorldScope Scope = scope;
        internal readonly GetHitEvent Damage = CombatDamageEffects.PrepareEffect(source, source.stats[strings.S.damage] * power,
            ElementComposition.Static.Iron, attackType: AttackType.Weapon);
        internal readonly long[] Struck = flight == KnightArrowFlight.Pierce ? new long[3] : null;
        internal bool SweepsBodies => Flight is KnightArrowFlight.Pierce or KnightArrowFlight.Rain;
        internal int Contacts;
        internal bool Touched;
    }

    /// <summary>只给战技的实际箭矢登记装饰和结算回报。</summary>
    internal static void Track(Projectile projectile, Actor source, Vector2 forward, Action<SpellEvent, Vector2> confirm,
        string[] decorations, KnightArrowFlight flight, bool strong, int stage, ConstructionWorldScope scope, float power)
    {
        var arrow = new Arrow(source, forward, confirm, flight, strong, scope, power);
        arrows.Add(projectile, arrow);
        Vector3 point = projectile.getCurrentPosition();
        point.z = projectile.getCurrentHeight();
        Note(arrow, "BowRelease", point, strength: stage + 1);
        visuals ??= (ArrowDecorations)PixelWorldCast.Start("knight.arrow_decorations",
            new PixelWorldCastInput(source, point, forward.x >= 0f, source.kingdom),
            _ => new ArrowDecorations(), ownsCaster: false);
        visuals?.Add(projectile, arrow, decorations, point);
    }

    /// <summary>反弹或原版回收再用时停止原施放的结果归属。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Projectile), nameof(Projectile.start))]
    private static void Reset(Projectile __instance) => arrows.Remove(__instance);

    /// <summary>只有长矢和落雨接管人物碰撞，普通箭继续走原版受击。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Projectile), "checkHitOnNearbyUnits")]
    private static bool Enter(Projectile __instance, ref AttackDataResult __result, out Arrow __state)
    {
        __state = nativeArrow;
        arrows.TryGetValue(__instance, out nativeArrow);
        if (nativeArrow?.SweepsBodies != true) return true;
        __result = __instance.getCurrentHeight() > 0f ? AttackDataResult.Continue : AttackDataResult.Miss;
        return false;
    }

    /// <summary>空箭保留原版插地，原版挡住或拨开时使用真正的停止点。</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(Projectile), "checkHitOnNearbyUnits")]
    private static void FinishNativeContact(Projectile __instance, AttackDataResult __result)
    {
        if (nativeArrow == null) return;
        Vector3 point = __instance.getCurrentPosition();
        point.z = __instance.getCurrentHeight();
        if (__result.state is ApplyAttackState.Block or ApplyAttackState.Deflect) Blocked(__instance, point);
        else if (point.z <= 0f && __result.state == ApplyAttackState.Miss)
        {
            Note(nativeArrow, "BowGround", point);
            visuals?.Flash(nativeArrow, point, ArrowFlash.Ground);
        }
    }

    /// <summary>结束一次原版箭的检查，恢复外层作用域。</summary>
    [HarmonyFinalizer, HarmonyPatch(typeof(Projectile), "checkHitOnNearbyUnits")]
    private static Exception Leave(Exception __exception, Arrow __state)
    {
        nativeArrow = __state;
        return __exception;
    }

    /// <summary>普通箭的扣血沿原版受击队列回报。</summary>
    internal static DamageObservation Observe(in AttackData attack, BaseSimObject target)
    {
        Arrow arrow = nativeArrow;
        if (arrow == null || !attack.is_projectile || target?.isActor() != true ||
            attack.initiator.getID() != arrow.Source) return null;
        Actor actor = target.a;
        ActorData identity = actor.data;
        Vector3 point = attack.hit_position;
        return new DamageObservation(arrow.Source, actor.id, damage => ConfirmHit(arrow, actor, identity, point, damage))
            { TargetIdentity = identity };
    }

    /// <summary>登记过的弓技箭已经查过本步屏障。</summary>
    internal static bool IsTracked(Projectile projectile) => arrows.TryGetValue(projectile, out _);

    /// <summary>箭被硬面截住时在实际挡点出声和飞屑。</summary>
    internal static void Blocked(Projectile projectile, Vector3 point)
    {
        if (!arrows.TryGetValue(projectile, out Arrow arrow) || arrow.Touched) return;
        arrow.Touched = true;
        Note(arrow, "BowBlocked", point);
        visuals?.Flash(arrow, point, ArrowFlash.Guard);
        SpatialCombatFeedback.Sound(CombatContactFeedback.Metal, point);
    }

    /// <summary>箭步先找墙和盾，贯列再沿未受阻的区段按前后次序核对人物。</summary>
    internal static bool CustomStep(Projectile projectile, Vector3 from, Vector3 to, out Vector3 stop)
    {
        stop = to;
        if (!arrows.TryGetValue(projectile, out var arrow)) return false;
        float distance = Vector2.Distance(from, to);
        if (arrow.Scope?.IsValid() == false) { stop = from; return true; }
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance * 5f));
        bool wall = false;
        float limit = 1f;
        for (int i = 1; i <= steps; i++)
        {
            Vector3 point = Vector3.Lerp(from, to, i / (float)steps);
            WorldTile tile = World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            if (tile != null && arrow.Scope?.Allows("contact", tile) != false &&
                (point.z > 1.35f || !tile.Type.block && tile.top_type?.wall != true)) continue;
            stop = point;
            limit = i / (float)steps;
            wall = true;
            break;
        }
        Action confirm = null;
        float radius = Mathf.Min(.15f, projectile.asset.size);
        if (ConstructedAbilityService.FindFlightBarrier(from, to, radius, projectile.kingdom, arrow.Source,
                12f, wall ? limit : float.PositiveInfinity, out float barrierAt, out Vector3 at, out confirm))
        {
            wall = true;
            limit = barrierAt;
            stop = at;
        }
        if (ConstructedAbilityService.FindArrowGuard(from, to, radius, projectile.kingdom, arrow.Source, 12f,
                wall ? limit : float.PositiveInfinity, out Vector3 guardPoint, out Action guard))
        {
            wall = true;
            stop = guardPoint;
            confirm = guard;
        }
        if (arrow.SweepsBodies && SweepArrow(projectile, arrow, from, stop, out Vector3 last))
        {
            stop = last;
            return true;
        }
        if (!wall) return false;
        confirm?.Invoke();
        Blocked(projectile, stop);
        return true;
    }

    /// <summary>沿每支实箭的真实飞行段按顺序结算，贯列才会继续穿过已接触的人物。</summary>
    private static bool SweepArrow(Projectile projectile, Arrow arrow, Vector3 from, Vector3 to, out Vector3 last)
    {
        last = default;
        if ((to - from).sqrMagnitude < .00001f ||
            arrow.Flight == KnightArrowFlight.Rain && (to.z > 1.05f || from.z < to.z)) return false;
        var enemies = new CombatTargeting.CastEnemies(arrow.Source, projectile.kingdom);
        var a = new AbilityCapsule(0, from, from, .14f, null);
        var b = new AbilityCapsule(0, to, to, .14f, null);
        using var candidates = new ListPool<(Actor Target, float Fraction)>();
        foreach (Actor enemy in CombatTargeting.CandidateChunks((from + to) * .5f, Vector2.Distance(from, to) * .5f + 1.5f))
        {
            if (!enemies.Matches(enemy) || enemy.hasStatus("dodge") ||
                arrow.Struck != null && Array.IndexOf(arrow.Struck, enemy.id) >= 0) continue;
            Vector3 foot = enemy.current_position;
            foot.z = enemy.position_height;
            var body = ActorHitBoundary.Create(foot, SpatialActorPose.Height(enemy), Vector3.zero);
            if (AbilityPairSweep.Find(a, b, body, body, out float at, out _, out _)) candidates.Add((enemy, at));
        }
        if (candidates.Count == 0) return false;
        candidates.Sort((left, right) =>
        {
            int order = left.Fraction.CompareTo(right.Fraction);
            return order != 0 ? order : left.Target.id.CompareTo(right.Target.id);
        });
        foreach (var (enemy, fraction) in candidates)
        {
            if (arrow.Struck != null && Array.IndexOf(arrow.Struck, enemy.id) >= 0) continue;
            Vector3 point = Vector3.Lerp(from, to, fraction);
            var actor = enemy;
            ActorData identity = actor.data;
            if (!CombatDamageEffects.QueueContact(arrow.Damage, actor.id, point, 1f - .24f * arrow.Contacts,
                    result => ConfirmHit(arrow, actor, identity, point, result))) continue;
            if (arrow.Struck != null)
            {
                arrow.Struck[arrow.Contacts++] = actor.id;
                if (arrow.Contacts < arrow.Struck.Length) continue;
            }
            last = point;
            return true;
        }
        return false;
    }

    /// <summary>只有真实扣血或护罩承力才出现各自的触点反馈。</summary>
    private static void ConfirmHit(Arrow arrow, Actor actor, ActorData identity, Vector3 point, DamageSettlement damage)
    {
        if (World.world != arrow.Map || actor.data != identity) return;
        if (damage.HealthLost <= 0f)
        {
            if (damage.ShieldAbsorbed > 0f)
            {
                visuals?.Flash(arrow, point, ArrowFlash.Guard);
                Note(arrow, "BowAbsorbed", point, actor.id, damage.ShieldAbsorbed);
            }
            return;
        }
        Note(arrow, "BowHit", point, actor.id, damage.HealthLost);
        visuals?.Flash(arrow, point, ArrowFlash.Hit);
        Actor source = World.world.units.get(arrow.Source);
        if (source?.data == arrow.Identity && source.isAlive() && arrow.Strong && actor.isAlive())
        {
            float strength = arrow.Flight == KnightArrowFlight.Pierce ? 1.25f : 2.2f;
            if (ConstructedAbilityService.ApplyLegacyGroundSlide(actor, source,
                    arrow.Forward.x * strength, arrow.Forward.y * strength))
                arrow.Confirm?.Invoke(new SpellEvent(SpellEventKind.Travelled, point, actor.id, strength, arrow.Forward), arrow.Forward);
        }
        arrow.Confirm?.Invoke(new SpellEvent(SpellEventKind.Damage, point, actor.id, damage.HealthLost, arrow.Forward), arrow.Forward);
    }

    /// <summary>离弦、命中和撞挡均按原版实际世界时点记录。</summary>
    private static void Note(Arrow arrow, string marker, Vector3 point, long target = 0, float strength = 0f)
    {
        if (!PixelFxExport.Recording) return;
        var fact = new EffectEvent(EffectEventKind.Marker, World.world.getCurWorldTime(),
            new Point(point.x, point.y, point.z), new Point(arrow.Forward.x, arrow.Forward.y, 0f),
            strength, -1, 0, arrow.Source, target, marker);
        PixelFxExport.Note("knight.arrow", 0, fact);
    }

    private enum ArrowFlash { Release, Hit, Guard, Ground }

    /// <summary>贴着真实离手位置绘制一道短的箭尾气流。</summary>
    internal static void DrawWake(WorldSpellBrush brush, Vector3 at, Vector2 direction, KnightArrowFlight flight, bool strong,
        bool nativeArrow = false)
    {
        Vector3 along = direction;
        float span = flight == KnightArrowFlight.Pierce ? 1.95f : strong ? 1.22f : .64f;
        float thickness = strong ? .09f : .045f;
        // 主图的箭由原版投射物自带阴影，独立场地以相同的箭头、方向补画。
        if (!nativeArrow) brush.Shade.ShadowEdge(at - along * Mathf.Min(.78f, span), at, .065f);
        brush.Line(at - along * span, at - along * .05f, thickness * 1.70f, "#58442F", .82f);
        brush.Line(at - along * (span * .83f), at - along * .055f, thickness, "#E5AB59", .99f);
        brush.Line(at - along * (span * .62f), at, thickness * .44f, "#FFF5CA", 1f);
        if (!strong) return;
        Vector3 side = new(-direction.y, direction.x, 0f);
        brush.Line(at - along * (.75f * span) + side * .14f, at - along * .17f, .026f, "#FFD48A", .89f);
        brush.Line(at - along * (.56f * span) - side * .13f, at - along * .11f, .032f, "#F2CB88", .90f);
    }

    private sealed class ArrowDecorations : PixelWorldCast
    {
        private WorldSpellBrush brush;
        private readonly List<(Arrow Arrow, Vector3 Point, ArrowFlash Kind, double At)> flashes = new();
        private readonly List<(Projectile Projectile, Arrow Arrow, string[] Tags, double Started)> flying = new();
        protected override bool HoldsCaster => false;
        protected override bool SurvivesSource => true;
        protected override void Begin(PixelWorldCastInput input) => brush = Own(new WorldSpellBrush(Root));
        protected override void OnCancel() => visuals = null;

        /// <summary>同一批离弦的箭各自温和点亮，仍共用一张画层。</summary>
        internal void Add(Projectile projectile, Arrow arrow, string[] tags, Vector3 point)
        {
            flying.Add((projectile, arrow, tags, Map.getCurWorldTime()));
            if (flying.Count == 1 || flashes.Count == 0 || (flashes[flashes.Count - 1].Point - point).sqrMagnitude > .01f ||
                flashes[flashes.Count - 1].At != Map.getCurWorldTime()) Flash(arrow, point, ArrowFlash.Release);
        }

        /// <summary>余光留在真实点位，箭飞完后也能完整淡出。</summary>
        internal void Flash(Arrow arrow, Vector3 point, ArrowFlash kind) => flashes.Add((arrow, point, kind, Map.getCurWorldTime()));

        /// <summary>出手是弦口短弧，命中压出亮芯，硬挡沿触面向两侧开。</summary>
        private void PaintFlash((Arrow Arrow, Vector3 Point, ArrowFlash Kind, double At) flash, float age, float fade)
        {
            Vector3 at = flash.Point, forward = flash.Arrow.Forward;
            Vector3 side = new(-forward.y, forward.x, 0f);
            float size = flash.Arrow.Strong ? .60f : .37f;
            if (flash.Kind == ArrowFlash.Release)
            {
                brush.Line(at - side * size * .6f, at + forward * size * .36f, .08f, "#6A4D36", fade);
                brush.Line(at + forward * size * .36f, at + side * size * .68f, .043f, "#FFF6CC", fade);
                brush.Line(at - forward * .19f, at + forward * (size + age), .065f, "#FFD890", fade);
                return;
            }
            bool guard = flash.Kind == ArrowFlash.Guard, ground = flash.Kind == ArrowFlash.Ground;
            if (guard || ground) size *= 1.33f;
            string edge = guard ? "#F9E0AC" : ground ? "#BD965C" : "#FFE8AB";
            brush.Line(at - forward * size * .38f, at + forward * size, .12f, "#755135", fade);
            brush.Line(at - side * size * .56f, at + side * size * .52f, .06f, edge, fade);
            for (int i = -2; i <= 2; i++)
            {
                float ray = i * .43f;
                Vector3 end = at + ((guard ? -.23f : .55f) * forward + side * ray) * size * (1f + age * 5f);
                end.z += Mathf.Max(0f, (.22f - .06f * Mathf.Abs(i)) * fade);
                brush.Line(Vector3.Lerp(at, end, .67f), end, .045f, edge, fade * fade);
            }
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
                if (arrow.Flight == KnightArrowFlight.Rain)
                {
                    Vector3 landing = projectile.getTargetVector();
                    Vector3 across = new(-direction.y, direction.x, 0f);
                    brush.Line(landing - across * .21f, landing + across * .21f, .07f, "#72483A", .70f);
                    brush.Line(landing - (Vector3)direction * .16f, landing + (Vector3)direction * .16f, .035f, "#F0C77A", .85f);
                }
                DrawWake(brush, point, direction, arrow.Flight, arrow.Strong, nativeArrow: true);
                if (tags is not { Length: > 0 }) continue;
                var frame = new SpellFrame(point, direction, Vector3.one,
                    (float)(Map.getCurWorldTime() - started), 1f, projectile.GetHashCode());
                var volume = new SpellVolume(point, new Vector3(.08f, .27f, .10f), direction, true);
                foreach (string tag in tags)
                    if (SpellV4Decorations.Painters.TryGetValue(tag, out var draw)) draw(frame, volume, brush);
            }
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var flash = flashes[i];
                float age = (float)(Map.getCurWorldTime() - flash.At);
                float life = flash.Kind == ArrowFlash.Release ? .13f : .24f;
                if (age >= life) { flashes.RemoveAt(i); continue; }
                if (SpatialVisualEffects.IsRelevant(flash.Point, 3f)) PaintFlash(flash, age, 1f - age / life);
            }
            brush.Publish();
            if (flying.Count == 0 && flashes.Count == 0) Complete();
        }
    }
}
