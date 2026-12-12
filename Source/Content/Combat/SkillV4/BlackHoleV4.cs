using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>地面裂成持续吸卷的黑洞。外圈牵引，靠近暗核才受伤。</summary>
internal static class BlackHoleV4
{
    /// <summary>黑洞的稳定编号。</summary>
    internal const string Id = "v4.black_hole";

    /// <summary>牵引外圈和伤害内圈的半径，单位为格。</summary>
    private const float Radius = 4.2f, CoreRadius = 1.1f;

    /// <summary>预警、活动、两次脉冲间隔和重叠保护窗口，单位为世界秒。</summary>
    private const float Windup = .52f, Duration = 3.72f, PulseInterval = .50f, OverlapWindow = .43f;

    /// <summary>内圈单次脉冲的基础伤害。</summary>
    private const float CoreDamage = 8f;

    /// <summary>重叠黑洞共用人物自己的生效间隔，人物对象换人后随数据一起释放。</summary>
    private static readonly ConditionalWeakTable<ActorData, PulseHistory> history = new();

    /// <summary>技能栏的点选入口与预览范围。</summary>
    internal static BasicSpellDefinition Definition { get; } = new(Id, "Cultiway.SkillV4.BlackHole",
        "element_root/entropy", 14f, 13f, Radius,
        (input, aim) => WorldSpellCast.Create(Id, Recipe, input.Source, aim), ActiveAbilityTargetMode.Point)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Role = BasicSpellRole.Control,
        AimRule = static (_, order) => GroundCoverageV4.OpenGround(GroundCoverageV4.At(order.Position)),
        AlsoCheckDefaultAim = true,
        AiWeight = static (_, _) => 0,
    };

    /// <summary>共用时钟决定真正的脉冲，中心变成无效地面时提前收束。</summary>
    internal static SpellRecipe Recipe { get; } = new(new VortexShape())
    {
        Origin = OnGround,
        Windup = Windup,
        Duration = Duration,
        PulseInterval = PulseInterval,
        PublicDecorations = [SpellV4Decorations.Space],
        Contact = new(SpellEventKind.Obstacle, SpellEventKind.Obstacle),
        ContactEvents =
        [
            new(SpellEventKind.Released | SpellEventKind.Pulse, SpellOperations.Bind(Pulse, context => { SpellOperations.Pull(context); SpellOperations.Touch(context); }),
                emits: SpellEventKind.Ground | SpellEventKind.Actor | SpellEventKind.Pulled | SpellEventKind.Obstacle,
                cooldown: .01f),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(StrikeCore, SpellOperations.Damage(CoreDamage, new Cultiway.Core.ElementComposition(entropy: 1f))), emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>将点选阵位放平在原版地面。</summary>
    /// <param name="aim">原始瞄准资料。</param>
    /// <param name="slot">本份施放的落点。</param>
    private static Vector3 OnGround(in CastAim aim, Vector3 slot) => (Vector2)slot;

    /// <summary>检查暗核所在的地块仍开放，且仍在任务许可内。</summary>
    /// <param name="cast">实际施放。</param>
    /// <param name="point">暗核中心。</param>
    private static bool CentreIsOpen(WorldSpellCast cast, Vector2 point) =>
        cast.Allows(point) && GroundCoverageV4.OpenGround(GroundCoverageV4.At(point));

    /// <summary>按这一拍的实际位置采集敌人，再逐个拉近，最后从拉动后的脚点确认是否触到内圈。</summary>
    /// <param name="effect">本次地面脉冲。</param>
    private static void Pulse(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        MapBox map = World.world;
        Vector3 centre = effect.Result.Point;
        if (effect.Part.Frame.Age >= effect.Part.Duration || !CentreIsOpen(cast, centre)) return;

        float radius = effect.Part.Volume.Half.x;
        float core = radius * (CoreRadius / Radius);
        double now = map.getCurWorldTime();
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        Actor[] targets = CombatTargeting.EnemiesAround(centre, radius, enemies).ToArray();
        effect.Emit(new SpellEvent(SpellEventKind.Ground, centre, amount: radius));

        // 绊流会逐格检查短拉的路线。让它沿路使用黑洞自己的地块许可。
        ConstructionWorldScope scope = cast.Order.WorldScope;
        var pullScope = scope == null ? null :
            new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(cast.WorldAbility, tile));
        foreach (Actor target in targets)
        {
            if (target.data == null || target.isFlying()) continue;
            Vector3 foot = SpatialActorPose.Foot(target);
            if (foot.z > .01f || !GroundCoverageV4.Clear(cast, centre, foot)) continue;

            PulseHistory timing = history.GetOrCreateValue(target.data);
            Vector2 inward = (Vector2)(centre - foot);
            if (inward.sqrMagnitude > core * core && Ready(now, timing.PulledAt) &&
                UndertowCast.TryPull(map, pullScope, cast.Caster, target, centre, out var pull))
            {
                timing.PulledAt = now;
                if (pull.Distance >= UndertowCast.MinPull)
                    effect.Emit(new SpellEvent(SpellEventKind.Pulled, pull.Stop, target.id, pull.Distance,
                        pull.Direction, from: (Vector3)pull.Start));
                if (pull.Blocked)
                    effect.Emit(new SpellEvent(SpellEventKind.Obstacle, pull.Stop, target.id,
                        direction: pull.Direction, subject: SpellSubject.Actor));
                foot = SpatialActorPose.Foot(target);
                inward = (Vector2)(centre - foot);
            }

            if (inward.sqrMagnitude <= core * core)
                effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, target.id,
                    direction: inward.normalized));
        }
    }

    /// <summary>进入下一步结算时重查脚点和敌我关系，再把真实伤害交给正式战斗入口。</summary>
    /// <param name="effect">上一拍确认的内圈接触。</param>
    private static void StrikeCore(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        Vector3 centre = effect.Part.Frame.Position;
        Actor target = World.world.units.get(effect.Result.Target);
        if (effect.Part.Ended || !CentreIsOpen(cast, centre) || target?.data == null || target.isFlying()) return;
        var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
        if (!enemies.Matches(target)) return;

        Vector3 foot = SpatialActorPose.Foot(target);
        float core = effect.Part.Volume.Half.x * (CoreRadius / Radius);
        if (foot.z > .01f || ((Vector2)(foot - centre)).sqrMagnitude > core * core ||
            !GroundCoverageV4.Clear(cast, centre, foot) || !cast.Allows(effect.Result.Point)) return;

        PulseHistory timing = history.GetOrCreateValue(target.data);
        double now = World.world.getCurWorldTime();
        if (!Ready(now, timing.StruckAt)) return;
        timing.StruckAt = now;
        WorldSpellEffects.ApplyDamage(effect, CoreDamage, new ElementComposition(entropy: 1f));
    }

    /// <summary>按世界时钟限制重叠生效。时钟重置后允许新一拍。</summary>
    /// <param name="now">当前世界时间。</param>
    /// <param name="before">该人物最近一次受到此类黑洞作用的时点。</param>
    private static bool Ready(double now, double before) => now < before || now - before >= OverlapWindow;

    /// <summary>同一人物的牵引与内圈伤害各有自己的保护间隔。</summary>
    private sealed class PulseHistory
    {
        /// <summary>最近被黑洞尝试移动和提交内圈伤害的时点。</summary>
        internal double PulledAt = double.NegativeInfinity, StruckAt = double.NegativeInfinity;
    }

    /// <summary>提供真实作用轮廓，并把世界结果交给本招的画法。</summary>
    private sealed class VortexShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts
    {
        /// <summary>外圈就是最大牵引范围。</summary>
        /// <param name="frame">本份黑洞此时的位置和大小。</param>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>只接受许可范围内平坦可用的地面中心。</summary>
        /// <param name="cast">实际施放。</param>
        /// <param name="step">待检查的阵位。</param>
        /// <param name="volume">该阵位的作用范围。</param>
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CentreIsOpen(cast, volume.Centre);

        /// <summary>活动中发现暗核的地面被堵住或失效时，当场结束这片黑洞。</summary>
        /// <param name="cast">实际施放。</param>
        /// <param name="part">正在推进的阵位。</param>
        /// <param name="next">这一拍的真实位置。</param>
        /// <param name="contacts">要交给四代处理的地面阻挡。</param>
        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (!CentreIsOpen(cast, next.Position))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, next.Position)));
            return SpellEventKind.None;
        }

        /// <summary>起手先画出完整的范围，随后从边缘折向中心。</summary>
        /// <param name="frame">预警时点与落点。</param>
        /// <param name="brush">本次施放的像素画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && CentreIsOpen(world.Cast, frame.Position))
                Paint(world, frame, true);
        }

        /// <summary>在活动期持续画出旋涡和实际接触的余光。</summary>
        /// <param name="frame">黑洞正在运转的时点与位置。</param>
        /// <param name="brush">本次施放的像素画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Paint(world, frame, false);
        }

        /// <summary>记下已经发生的脉冲、真实脚点位移、扣血和阻挡。</summary>
        /// <param name="frame">本份黑洞的当前位置和时间。</param>
        /// <param name="result">已确认的游戏结果。</param>
        /// <param name="brush">本次施放的像素画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Expired)
            {
                BlackHoleDrawing art = Art(world, frame.Seed);
                Vector3 centre = frame.Position;
                float core = CoreRadius * WorldSpellEffects.GroundScale(frame.ContactSize);
                world.KeepArt(frame.Seed, BlackHoleDrawing.TailTime, age => art.Collapse(world, centre, core, age));
            }
            else if (result.Kind == SpellEventKind.Ground ||
                     result.Target != 0 && result.Kind is SpellEventKind.Pulled or SpellEventKind.Damage or
                         SpellEventKind.Blocked or SpellEventKind.Obstacle)
                Art(world, frame.Seed).Record(result, world.Clock);
        }

        /// <summary>使用与真判定同大的外圈和内圈。</summary>
        /// <param name="world">本次施放的画笔。</param>
        /// <param name="frame">位置、真实尺寸和画面时点。</param>
        /// <param name="preparing">是否仍可在黑洞展开前躲开。</param>
        private static void Paint(WorldSpellBrush world, in SpellFrame frame, bool preparing)
        {
            float scale = WorldSpellEffects.GroundScale(frame.ContactSize);
            Art(world, frame.Seed).Draw(world, frame, Radius * scale, CoreRadius * scale, preparing);
        }

        /// <summary>同一阵位的图层从预警沿用到正常退场。</summary>
        /// <param name="world">本次施放的画笔。</param>
        /// <param name="index">该份黑洞的阵位编号。</param>
        private static BlackHoleDrawing Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, _ => new BlackHoleDrawing(unchecked((int)world.Cast.Id + index)));
    }
}
