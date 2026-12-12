using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FirePillarCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>炎柱按四代阵位起焰，抵达轨迹的峰值点时喷发一次。</summary>
internal static class FirePillarV4
{
    /// <summary>每份柱身只在起焰完成时采集圈内脚点，之后留下独立余烬。</summary>
    internal static SpellRecipe Recipe { get; } = new(new PillarShape())
    {
        Origin = GroundSlot,
        Trajectory = SpellTrajectories.Still,
        Windup = WarningTime,
        Duration = RiseTime,
        PublicDecorations = [SpellV4Decorations.Fire],
        ContactEvents =
        [
            new(SpellEventKind.Expired, CollectContacts, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, ApplyFire, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>炎柱默认从本份阵位的地面起焰。</summary>
    /// <param name="aim">整次施放的来源和瞄点。</param>
    /// <param name="slot">四代给这一份炎柱排出的阵位。</param>
    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => new(slot.x, slot.y, 0f);

    /// <summary>用两个地面方向中的较大倍率保留炎柱的圆形作用区。</summary>
    /// <param name="size">本份炎柱此刻的三个方向倍率。</param>
    private static float GroundScale(Vector3 size) => Mathf.Max(size.x, size.y);

    /// <summary>在起焰结束的实际位置采集圈内脚点，事件可交给不同的命中效果。</summary>
    /// <param name="effect">四代确认的起焰终点和触点入口。</param>
    private static void CollectContacts(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector3 centre = effect.Result.Point;
        if (!world.Allows(centre, effect.Part.Step.FollowPermission)) return;

        if (world.Local != null)
        {
            WorldSpellEffects.ContactGroundCircle(effect, effect.Part.Volume.Half.z * 2f, relativeHeight: true);
            return;
        }
        Actor caster = world.Caster;
        var enemies = new CombatTargeting.CastEnemies(caster.id,
            world.Order.AttackKingdom ?? caster.kingdom, effect.Part.Step.TargetId);
        SpellVolume volume = effect.Part.Volume;
        float radius = volume.Half.x;
        if (effect.Part.Step.Shape is GroundBurstV4.Placed burst && !burst.Fits(centre, radius)) return;
        var ground = WorldSpellEffects.ConfirmGround(effect, SpellGroundFootprint.Circle(centre, radius, effect.Part.Frame.Forward));
        float top = volume.Centre.z + volume.Half.z;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies)
                     .Distinct().OrderBy(actor => actor.id))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (foot.z < centre.z || foot.z > top || !world.Allows(foot, effect.Part.Step.FollowPermission)) continue;
            if (!WorldSpellEffects.IncludesGround(ground, foot)) continue;
            effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, ground: ground, recipientFoot: foot));
        }
    }

    /// <summary>以原炎柱的火伤检查拦截，等护盾及抗性结算后再回报真实结果。</summary>
    /// <param name="effect">已经在作用圈内确认的人物触点。</param>
    private static void ApplyFire(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        if (!world.Allows(contact.Point, effect.Part.Step.FollowPermission)) return;
        if (world.Local != null)
        {
            WorldSpellEffects.ApplyDamage(effect, FirePillarEffects.Damage, Core.ElementComposition.Static.Fire);
            return;
        }
        var ground = contact.Ground;

        Actor caster = world.Caster;
        var damage = FirePillarEffects.PrepareDamage(caster, world.EffectScale, world.OriginFor(effect.Part));
        if (!(damage.Damage > 0f)) return;
        if (FirePillarEffects.TryBlock(effect.Part.Frame.Position, contact.Point, world.Order.AttackKingdom ?? caster.kingdom,
                caster.id, damage.Damage, out Vector3 point))
        {
            effect.Emit(new SpellEvent(SpellEventKind.Blocked, point, contact.Target));
            return;
        }

        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f,
            result => confirmed(result.HealthLost > 0
                ? new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, result.HealthLost, ground: ground)
                : result.ShieldAbsorbed > 0f
                    ? new SpellEvent(SpellEventKind.Blocked, contact.Point, contact.Target, result.ShieldAbsorbed)
                    : default)));
    }

    /// <summary>把四代的位置和阶段交给独立的原炎柱画法。</summary>
    private sealed class PillarShape : SpellShape, IWorldSpellGroundBurst
    {
        /// <summary>给阵位检查和装饰提供地火范围与柱身高度。</summary>
        /// <param name="frame">本份炎柱当前的位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius * GroundScale(frame.Size);
            float halfHeight = PeakHeight * frame.Size.z * .5f;
            return new SpellVolume(frame.Position + Vector3.forward * halfHeight,
                new Vector3(radius, radius, halfHeight), frame.Forward, true);
        }

        /// <summary>在本份阵位画原来的地火预警圈。</summary>
        /// <param name="frame">阵位和预警进度。</param>
        /// <param name="brush">管理本份画层的四代画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Prepare(PaintPoint(frame.Position), GroundScale(frame.Size), frame.Progress);
        }

        /// <summary>让起焰位置和抬升进度跟随四代轨迹。</summary>
        /// <param name="frame">轨迹已经到达的位置与阶段。</param>
        /// <param name="brush">管理本份画层的四代画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Draw(World.world.camera, PaintPoint(frame.Position), GroundScale(frame.Size),
                    frame.Size.z, WarningTime + frame.Age, Mathf.Clamp01(frame.Progress), frame.Age);
        }

        /// <summary>喷发后把原来的断焰和余烬留在轨迹的真实终点。</summary>
        /// <param name="frame">峰值时的尺寸和阶段。</param>
        /// <param name="result">四代确认的轨迹终点。</param>
        /// <param name="brush">管理本份画层退场的四代画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Expired || brush is not WorldSpellBrush world ||
                world.Cast?.Allows(result.Point) == false) return;

            FirePillarDrawing art = Art(world, frame);
            Camera camera = World.world.camera;
            Vector2 point = PaintPoint(result.Point);
            float scale = GroundScale(frame.Size), height = frame.Size.z, releaseAge = frame.Age;
            world.KeepArt(frame.Seed, FinishAfter, age => art.Draw(camera, point, scale, height,
                WarningTime + releaseAge + age, 1f, releaseAge + age, age));
        }

        /// <summary>离地阵位采用四代画笔现有的高度投影。</summary>
        /// <param name="point">包含离地高度的实际柱脚。</param>
        private static Vector2 PaintPoint(Vector3 point) => (Vector2)point + Vector2.up * (point.z * .83f);

        /// <summary>同一份炎柱从预警到余烬共用画稿和火屑种子。</summary>
        /// <param name="world">四代画笔。</param>
        /// <param name="frame">这一份炎柱的阵位编号和实际尺寸。</param>
        private static FirePillarDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int seed = frame.Seed, castSeed = unchecked(world.Seed - seed);
            bool enlarged = GroundScale(frame.ContactSize) > 1.10f;
            return world.UseArt(seed, root => new FirePillarDrawing(root, castSeed, new SpellAppearance(1f, 0f),
                actualSize: enlarged));
        }
    }
}
