using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DuneFanCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>砂展的四代配方、贴地触点和独立土伤。</summary>
internal static class DuneFanV4
{
    /// <summary>砂扇降到这个高度才会接触地面。</summary>
    private const float GroundHeight = .05f;

    /// <summary>默认从脚下短蓄推砂，扇面展开到头时结算一次。</summary>
    internal static SpellRecipe Recipe { get; } = new(new FanShape())
    {
        Origin = AtFeet,
        Trajectory = SpellTrajectories.Still,
        Windup = Windup,
        Duration = Travel,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(CollectContacts, SpellOperations.Touch), SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground | SpellEventKind.Obstacle | SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(ApplyEarthDamage, SpellOperations.Damage(BaseDamage, Cultiway.Core.ElementComposition.Static.Earth)), SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>从施放来源的地面位置起砂，同时保留各份的阵位偏移。</summary>
    /// <param name="aim">施放来源与瞄点。</param>
    /// <param name="slot">该份砂扇排到的阵位。</param>
    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) => (Vector2)(aim.Source + (slot - aim.Target));

    /// <summary>砂扇保持原来的角度，按地面两轴中较大的倍率缩放。</summary>
    /// <param name="frame">本份砂扇的位置与尺寸。</param>
    private static float FanScale(in SpellFrame frame) => Mathf.Max(frame.Size.x, frame.Size.y);

    /// <summary>按四代施放许可读取实际挡格。</summary>
    /// <param name="world">本次施放的地图权限。</param>
    /// <param name="frame">本份砂扇的位置与尺寸。</param>
    private static DuneFanFootprint ReadFootprint(WorldSpellCast world, in SpellFrame frame) =>
        new(World.world, frame.Position, FanScale(frame), tile => world.Allows(new Vector2(tile.x, tile.y)));

    /// <summary>用最后一帧的扇面找中央落点、挡点和接地敌人，每个敌人只发一次触点。</summary>
    /// <param name="effect">这份砂扇展开到头时的事件。</param>
    private static void CollectContacts(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellFrame frame = effect.Part.Frame;
        Vector2 origin = frame.Position;
        if (frame.Position.z > GroundHeight || !world.Allows(origin)) return;
        if (!OpenGroundAt(origin))
        {
            effect.Emit(new SpellEvent(SpellEventKind.Obstacle, origin));
            return;
        }

        DuneFanFootprint footprint = ReadFootprint(world, frame);
        float reach = footprint.Reach(frame.Forward);
        bool blocked = !float.IsPositiveInfinity(reach);
        Vector2 front = origin + frame.Forward * (blocked ? reach : Range * FanScale(frame));
        float scale = FanScale(frame);
        var sector = new SpellGroundFootprint(SpellGroundFootprint.Sector(origin, Range * scale, frame.Forward,
            HalfAngle * 2f).Volume, origin, InnerRange * scale, HalfAngle * 2f);
        var ground = GroundCoverageV4.Resolve(world, sector, effect.Part.Step.FollowPermission, GroundCoverageV4.Surface.Ground,
            point => footprint.Reach((point - origin).normalized) > (point - origin).magnitude);
        if (blocked)
        {
            effect.Emit(new SpellEvent(SpellEventKind.Obstacle, front));
            WorldInfluence.Contact(effect, ground);
        }
        else effect.Emit(new SpellEvent(SpellEventKind.Ground, front, ground: ground));

        Actor caster = world.Caster;
        var enemies = new CombatTargeting.CastEnemies(caster.id, world.Order.AttackKingdom ?? caster.kingdom,
            effect.Part.Step.TargetId);
        var seen = new HashSet<long>();
        foreach (var (target, point, _, stopped) in footprint.Contacts(frame.Forward, enemies))
            if (seen.Add(target) && (stopped || WorldSpellEffects.IncludesGround(ground, point)))
                effect.Emit(new SpellEvent(stopped ? SpellEventKind.Obstacle : SpellEventKind.Actor, point, target, ground: stopped ? null : ground));
    }

    /// <summary>按真实脚点请求土伤，收到标准结算后才报告扣血或护盾吸收。</summary>
    /// <param name="effect">已确认的人物接触。</param>
    private static void ApplyEarthDamage(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        if (!world.Allows(contact.Point)) return;
        var damage = CombatDamageEffects.PrepareDamage(world.Caster, BaseDamage * world.EffectScale,
            ElementComposition.Static.Earth, damageOrigin: world.OriginFor(effect.Part));
        if (!(damage.Damage > 0f)) return;

        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f,
            result => confirmed(WorldSpellEffects.DamageResult(contact, effect.Part.Frame.Forward, result, contact.Point))));
    }

    /// <summary>沿四代的轨迹更新原砂扇画法，结算后让余砂在最后的位置散尽。</summary>
    private sealed class FanShape : SpellShape, IWorldSpellPlacement
    {
        /// <summary>直接施放沿用原术的接地要求，替换后的阵位各自核对起点。</summary>
        /// <param name="cast">本次施放及施术者。</param>
        /// <param name="step">此份砂扇的阵位。</param>
        /// <param name="volume">砂扇起手时的轮廓。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            (step.IsFollowUp || CanStart(cast.Caster)) &&
            (step.Origin.z > GroundHeight || OpenGroundAt(step.Origin));

        /// <summary>为四代提供随砂脊展开的地面轮廓。</summary>
        /// <param name="frame">本份砂扇当前的位置、尺寸和进度。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float front = DuneFanDrawing.FrontAt(frame.Progress) * FanScale(frame);
            float width = front * Mathf.Sin(HalfAngle * Mathf.Deg2Rad);
            return new SpellVolume(frame.Position + (Vector3)(frame.Forward * (front * .5f)),
                new Vector3(width, front * .5f, GroundHeight * frame.Size.z), frame.Forward, false);
        }

        /// <summary>用原画法推进砂脊，位置和朝向随四代当前帧更新。</summary>
        /// <param name="frame">本帧砂扇的姿态和进度。</param>
        /// <param name="brush">管理本次施放画面的画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) GetArt(world, frame).Draw(frame.Progress, 0f);
        }

        /// <summary>在实际到达位置刷新挡格，再播放原来的余砂。</summary>
        /// <param name="frame">砂扇结束时的姿态。</param>
        /// <param name="result">四代确认的到期事件。</param>
        /// <param name="brush">管理本次施放画面的画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind != SpellEventKind.Expired) return;
            DuneFanDrawing art = GetArt(world, frame, refreshEdges: true);
            world.KeepArt(frame.Seed, Scatter, age => art.Draw(1f, age / Scatter));
        }

        /// <summary>同一阵位复用原画布，移动、转向或落地时重读各向边界。</summary>
        /// <param name="world">管理画布和世界许可的画笔。</param>
        /// <param name="frame">此时的砂扇姿态。</param>
        /// <param name="refreshEdges">是否在砂扇铺开时强制重读挡格。</param>
        private static DuneFanDrawing GetArt(WorldSpellBrush world, in SpellFrame frame, bool refreshEdges = false)
        {
            int seed = frame.Seed;
            DuneFanDrawing art = world.UseArt(seed,
                root => new DuneFanDrawing(root, unchecked((int)world.Cast.Id - seed)));
            if (art.Fit(frame.Position, frame.Forward, FanScale(frame), frame.Position.z) || refreshEdges)
                art.ReadEdge(frame.Position.z <= GroundHeight
                    ? ReadFootprint(world.Cast, frame).Reach
                    : static _ => float.PositiveInfinity);
            return art;
        }
    }
}
