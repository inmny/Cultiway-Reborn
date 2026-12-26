using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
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
            new(SpellEventKind.Ground, CollectFoot, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, PushFoot, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Arrived | SpellEventKind.Blocked | SpellEventKind.Interrupted) { Meaning = new("Push") },
        ],
    };

    /// <summary>原式从各自的地面阵位正上方出手。</summary>
    private static Vector3 AboveSlot(in CastAim aim, Vector3 slot) =>
        new(slot.x, slot.y, 33f / (16f * .83f));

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
        if (effect.World is WorldSpellCast { Local: not null })
        {
            WorldSpellEffects.ContactNearestFoot(effect, effect.Part.Volume.Reach, effect.Part.Frame.Forward, null);
            return;
        }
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
        var target = new SpellOperations.Recipient(cast, effect.Result.Target);
        Vector2 centre = effect.Part.Frame.Position;
        if (!target.Alive || !cast.Allows(centre) || Vector2.Distance(target.Foot, centre) > effect.Part.Volume.Half.x) return;
        var scope = cast.Order.WorldScope;
        if (target.Body == null)
        {
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.Order.AttackKingdom ?? cast.Caster.kingdom);
            if (!enemies.Matches(target.Person) || !CanPush(target.Person) ||
                !CanTouch(target.Person, World.world, centre, target.Foot, scope, cast.WorldAbility)) return;
        }
        float requested = PushDistance * target.Response * cast.EffectScale;
        if (requested < StopGap) return;
        Vector2 axis = effect.Part.Frame.Forward;
        float distance = target.Body != null ? requested :
            AvailableDistance(target.Person, World.world, target.Foot, axis, requested, scope, cast.WorldAbility);
        SpellOperations.Slide(effect, target, axis, distance, SlideTime, StopGap, SplashTime, requireDistance: requested);
    }

    /// <summary>让水楔尖端、实际触地范围和画法读取四代当前的阵位姿态。</summary>
    private sealed class PressShape : SpellShape, ISpellShadowArt, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, IInkBody
    {
        /// <summary>每份阵位在排阵和出手时都要有能承接水楔的地块。</summary>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            AllowsGround(World.world, step.Aim, cast.Order.WorldScope, cast.WorldAbility);

        /// <summary>沿用排好的上空起点。保留发射规则，使器口重定位时仍从阵位正上方落下。</summary>
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) { }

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

        /// <summary>从真实半径画出落点。形成和下落共用同一条旋流，尖端就是碰撞位置。</summary>
        private void DrawFall(in SpellFrame frame, ISpellBrush brush, float formed)
        {
            if (brush is not WorldSpellBrush world) return;
            var volume = Measure(frame);
            float radius = volume.Half.x;
            var skin = SpellSkin.For(SpellV4Decorations.Water);
            int seed = world.Seed + frame.Seed;
            var foot = (Vector2)frame.Aim;
            world.Paint(InkPatterns.Footprint, new(foot, Vector2.right * radius, Vector2.up * radius * .64f,
                frame.Age, formed, radius, seed), skin.Color);
            if (formed <= .02f) return;
            var down = Vector2.down * (volume.Half.z * WorldSpellBrush.HeightProjection * formed);
            var centre = InkPose.Project(frame.Position) - down;
            world.Paint(InkPatterns.Helix, new(centre, down, Vector2.right * (radius * formed),
                frame.Age, 1, frame.DetailScale, seed), skin.Color);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawFall(frame, brush, frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) => DrawFall(frame, brush, 1);

        /// <summary>触地溅水，推抵成功才在真实脚点起纹。快进时扣去已经过去的余势。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Ground or SpellEventKind.Arrived)) return;
            bool ground = result.Kind == SpellEventKind.Ground;
            var skin = SpellSkin.For(SpellV4Decorations.Water);
            float radius = Measure(frame).Half.x;
            world.After(ground ? skin.Scatter : InkPatterns.Pulse,
                new(InkPose.Project(result.Point), frame.Forward, frame.Side, 0, 0, radius, world.Seed + frame.Seed),
                skin.Color, ground ? SplashTime : .14f, radius + 1f, world.FeedbackAge);
        }
    }
}
