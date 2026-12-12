using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WaterPressCast;
using static Cultiway.Content.Combat.BasicSpells.WaterPressEffects;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>四代压浪按阵位推进水楔，触地后把实际脚点交给配方效果。</summary>
internal static class WaterPressV4
{
    /// <summary>原式从地影出现到开始垂落，再到实际落地的节拍。</summary>
    private const float FallTime = LandAt - GatherAt;

    /// <summary>从准备阶段取得阵位原本的尺寸，画地影时去掉纯外观放大。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, SpellInstance>> parts = new();

    /// <summary>默认从阵位上方垂落一次。脚点事件与推移效果可以独立使用。</summary>
    internal static SpellRecipe Recipe { get; } = new(new PressShape())
    {
        Origin = AboveSlot,
        Trajectory = FallToSlot,
        Windup = GatherAt,
        Duration = FallTime,
        Contact = new ContactRule(SpellEventKind.Ground | SpellEventKind.Obstacle,
            SpellEventKind.Ground | SpellEventKind.Obstacle),
        ContactEvents =
        [
            new(SpellEventKind.Ground, SpellOperations.Bind(CollectFoot, SpellOperations.Touch), SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(PushFoot, SpellOperations.Move(1f)), SpellRepeat.OncePerPart,
                emits: SpellEventKind.Arrived | SpellEventKind.Blocked | SpellEventKind.Interrupted),
        ],
    };

    /// <summary>原式从各自的地面阵位正上方出手。</summary>
    private static Vector3 AboveSlot(in CastAim aim, Vector3 slot) =>
        new(slot.x, slot.y, WaterPressDrawing.FallHeight);

    /// <summary>水楔从配方指定的发端加速压向本份阵位。</summary>
    private static Vector3 FallToSlot(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / FallTime);
        return Vector3.Lerp(step.Origin, (Vector2)step.Aim, progress * progress);
    }

    /// <summary>圆形作用区采用较大的地面尺寸，和原水楔的选敌范围一致。</summary>
    private static float GroundScale(Vector3 size) => Mathf.Max(size.x, size.y);

    /// <summary>只在实际落地处选一名合格的敌人，发布其真实脚点。</summary>
    private static void CollectFoot(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        Vector2 centre = effect.Result.Point;
        Actor caster = cast.Caster;
        long selected = effect.Part.Step.TargetId;
        var enemies = new CombatTargeting.CastEnemies(caster.id, cast.Order.AttackKingdom ?? caster.kingdom, selected);
        Actor target = FindTarget(World.world, centre, effect.Part.Volume.Half.x, enemies,
            cast.Order.WorldScope, cast.WorldAbility, selected, null, out Vector3 foot);
        if (target != null)
            effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, target.id));
    }

    /// <summary>使用原压浪的抗力、挡路与贴地受力规则，实际推距随效果倍率改变。</summary>
    private static void PushFoot(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        MapBox map = World.world;
        SpellEvent contact = effect.Result;
        Actor target = map.units.get(contact.Target);
        Vector2 centre = effect.Part.Frame.Position;
        if (target == null || !cast.Allows(centre)) return;

        Vector3 foot = SpatialActorPose.Foot(target);
        var scope = cast.Order.WorldScope;
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.Order.AttackKingdom ?? cast.Caster.kingdom);
        float radius = effect.Part.Volume.Half.x;
        if (((Vector2)foot - centre).sqrMagnitude > radius * radius || !enemies.Matches(target) || !CanPush(target) ||
            !CanTouch(target, map, centre, foot, scope, cast.WorldAbility))
            return;

        float requested = Distance(target, cast.Caster) * cast.EffectScale;
        if (requested < StopGap) return;
        Push push = BeginPush(target, map, foot, effect.Part.Frame.Forward, requested, scope, cast.WorldAbility);
        if (push == null)
        {
            effect.Emit(new SpellEvent(SpellEventKind.Blocked, foot, contact.Target));
            return;
        }
        effect.AwaitResult(confirm =>
        {
            map.StartCoroutine(ReadPush(map, cast, push, confirm));
            return true;
        });
    }

    /// <summary>水楔退场以后仍能等待受力结束，只从实际停点报告推抵或止步。</summary>
    private static IEnumerator ReadPush(MapBox map, WorldSpellCast cast, Push push, Action<SpellEvent> confirm)
    {
        double startedAt = map.getCurWorldTime();
        while (World.world == map && !cast.Ended)
        {
            if (push.TryRead((float)(map.getCurWorldTime() - startedAt), out PushResult result))
            {
                SpellEventKind kind = result.Interrupted ? SpellEventKind.Interrupted :
                    result.Arrived ? SpellEventKind.Arrived :
                    result.Stopped ? SpellEventKind.Blocked : SpellEventKind.None;
                confirm(new SpellEvent(kind, result.Foot, result.Target, Mathf.Max(0f, result.Moved)));
                yield break;
            }
            yield return null;
        }
    }

    /// <summary>让水楔尖端、实际触地范围和画法读取四代当前的阵位姿态。</summary>
    private sealed class PressShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            parts.GetValue(cast, static _ => new())[part.Step.Index] = part;
        }

        /// <summary>每份阵位在排阵和出手时都要有能承接水楔的地块。</summary>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            AllowsGround(World.world, step.Aim, cast.Order.WorldScope, cast.WorldAbility);

        /// <summary>保存阵位，供绘制读取实际范围和是否使用巨相画法。</summary>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
            parts.GetValue(cast, static _ => new())[part.Step.Index] = part;

        /// <summary>水楔体积从轨迹给出的尖端向上延伸，地面半径与落点选敌一致。</summary>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius * GroundScale(frame.Size);
            float halfHeight = .5f * frame.Size.z;
            return new SpellVolume(frame.Position + Vector3.forward * halfHeight,
                new Vector3(radius, radius, halfHeight), frame.Forward, true);
        }

        /// <summary>下缘实际穿过地面时复核落点。无效地块只记受阻。</summary>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellEventKind queries = part.Queries;
            Vector3 from = part.Frame.Position, to = next.Position;
            if ((queries & SpellEventKind.Ground) != 0 && from.z >= 0f && to.z <= 0f && to.z < from.z)
            {
                float fraction = Mathf.Clamp01(from.z / (from.z - to.z));
                Vector3 point = Vector3.Lerp(from, to, fraction);
                point.z = 0f;
                bool ground = cast.Allows(point) &&
                    AllowsGround(World.world, point, cast.Order.WorldScope, cast.WorldAbility);
                SpellEventKind kind = ground ? SpellEventKind.Ground : SpellEventKind.Obstacle;
                if ((queries & kind) != 0)
                    contacts.Add(new SpellContact(fraction, new SpellEvent(kind, point)));
            }
            return queries & ~SpellEventKind.Ground;
        }

        /// <summary>在本阵位的预定落点画地影，巨相在蓄势时已可看见薄水脊。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            SpellInstance part = Part(world, frame.Seed);
            var point = new Vector3(frame.Aim.x, frame.Aim.y, frame.Position.z);
            PressArt art = UseArt(world, part);
            art.Fit(point, frame.Forward, part.Volume.Half.x, frame.Size);
            art.Fall(0f, false, Mathf.InverseLerp(.04f, LandAt, frame.Progress * GatherAt));
        }

        /// <summary>沿四代真正推进的高度和朝向绘制原水楔。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            SpellInstance part = Part(world, frame.Seed);
            PressArt art = UseArt(world, part);
            art.Fit(frame.Position, frame.Forward, part.Volume.Half.x, frame.Size);
            float progress = Mathf.Clamp01(frame.Progress);
            art.Fall(progress, true, Mathf.InverseLerp(.04f, LandAt, GatherAt + progress * FallTime));
        }

        /// <summary>地面触点留下水花。巨相只在确认推抵后才画脚点水纹。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Arrived)
            {
                world.FindArt<PressArt>(frame.Seed)?.MarkArrival(result.Point);
                return;
            }
            if (result.Kind != SpellEventKind.Ground) return;
            SpellInstance part = Part(world, frame.Seed);
            float late = (part.Recipe.Contact.Stop & SpellEventKind.Ground) != 0
                ? Mathf.Max(0f, world.Clock - part.Step.Start - frame.Age)
                : 0f;
            if (late >= SplashTime) return;

            PressArt art = world.FindArt<PressArt>(frame.Seed) ?? UseArt(world, part);
            art.Fit(result.Point, frame.Forward, part.Volume.Half.x, frame.Size);
            world.KeepArt(frame.Seed, SplashTime - late, age => art.Splash(age + late));
        }

        /// <summary>取得这个施放中属于该画层的阵位。</summary>
        private static SpellInstance Part(WorldSpellBrush world, int seed) =>
            parts.GetValue(world.Cast, static _ => new())[seed];

        /// <summary>同一阵位从预警续用到收势，飞滴种子在每次施放和阵位间分开。</summary>
        private static PressArt UseArt(WorldSpellBrush world, SpellInstance part)
        {
            int seed = part.Step.Index;
            int castSeed = unchecked((int)world.Cast.Id - seed);
            return world.UseArt(seed, root => new PressArt(root, castSeed, part.Recipe.VisualScale > 1f));
        }
    }

    /// <summary>只把四代姿态交给原有的普通水楔或巨相画层。</summary>
    private sealed class PressArt(Transform root, int seed, bool large) : IDisposable
    {
        /// <summary>一个阵位在整个施放期间采用同一种原画法。</summary>
        private readonly WaterPressDrawing normal = large ? null : new(root, default, default, seed, Radius);
        private readonly WaterPressGrandDrawing grand = large ? new(root, default, default, seed, Radius, default) : null;
        private float scale;

        /// <summary>以真实姿态放置画层，地影半径独立于水体的显示倍率。</summary>
        internal void Fit(Vector3 tip, Vector2 forward, float radius, Vector3 size)
        {
            float width = GroundScale(size);
            scale = Mathf.Max(width, size.z);
            normal?.Fit(tip, forward, radius, width, size.z);
            grand?.Fit(tip, forward, radius);
        }

        /// <summary>按两种原画法各自的节拍绘制正在成形的水楔。</summary>
        internal void Fall(float progress, bool formed, float grandProgress)
        {
            normal?.Fall(progress, formed);
            grand?.Fall(grandProgress, scale);
        }

        /// <summary>在实际落点播放原画法的余浪。</summary>
        internal void Splash(float age)
        {
            normal?.Splash(age, SplashTime);
            grand?.Splash(age, SplashTime, scale);
        }

        /// <summary>巨相沿用原式的推抵水纹。</summary>
        internal void MarkArrival(Vector3 foot) => grand?.MarkArrival(foot);

        /// <summary>归还该阵位的地面和空中画层。</summary>
        public void Dispose()
        {
            normal?.Dispose();
            grand?.Dispose();
        }
    }
}
