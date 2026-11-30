using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选处压下一圈水，浪头沿地面向外走一遍。</summary>
/// <param name="order">正式受理的点选、伤害倍率和地块许可。</param>
/// <param name="appearance">浪身的离地厚度与增长时间。</param>
/// <param name="radiusScale">本阵位的真实浪头外沿倍率。</param>
/// <param name="targets">整阵只伤同一人物一次时的共用记录。</param>
internal sealed class ShoreRingCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    float radiusScale = 1f, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ShoreRing", "element_root/water",
        Cost, Range, Radius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#6edbdf")
        {
            Release = PressAt, Power = true, Scale = true, Once = true, VisualScale = true, VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (input, target, part, look, sharedTargets) => CanPlaceAt(input.Source, input.Target, target)
                ? new ShoreRingCast(target, look, part.Slot.Scale, sharedTargets) : null,
        },
    };

    /// <summary>供基础法术登记及实录使用的编号。</summary>
    internal const string AbilityId = "basic.shore_ring";

    /// <summary>灵力费用、最远点选距离、浪头外沿与中心干地半径。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 2.75f, DryRadius = .55f;

    /// <summary>实际浪头外沿，预警、地形与受击共用。</summary>
    private float Reach => Radius * radiusScale;

    /// <summary>巨潮压落后再拉长推浪和退水。脚点接触仍以同一拍的水沿为准。</summary>
    private float Tempo => appearance.Target > 3f ? 2.25f : 1f;

    /// <summary>压落时间保持固定，只折算压落后的时间。</summary>
    /// <param name="beat">当前处于普通环潮的哪一拍。</param>
    private float WorldTime(float beat) => beat <= PressAt ? beat : PressAt + (beat - PressAt) * Tempo;

    /// <summary>水环压到地面时的外沿，以及压水、外翻和收水所需的世界秒数。</summary>
    internal const float PressRadius = .94f, PressAt = .17f, Travel = .48f, Drain = .26f;

    /// <summary>交给普通受击规则处理的基础水伤。</summary>
    internal const float BaseDamage = 10f;

    /// <summary>浪头到最远处的时点，也是最后可以触敌的一拍。</summary>
    internal const float EndOfTravel = PressAt + Travel;

    /// <summary>同一次施放内已经触足并提交受击的人物。</summary>
    private readonly HashSet<long> touched = new();

    /// <summary>前后两拍的脚点和接地状态，交换后复用原来的表。</summary>
    private Dictionary<long, (Vector3 Point, bool Grounded)> feet = new(), nextFeet = new();

    /// <summary>实际触足或抵墙后才产生的短水花。</summary>
    private readonly List<(Vector2 Point, Vector2 Axis, float Time, bool Wall)> splashes = new();

    /// <summary>点选、敌我关系、伤害和同一套实地边界与画布。</summary>
    private Vector2 centre, aim;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private ShoreRingGround ground;
    private ShoreRingDrawing drawing;

    /// <summary>本次时间、未回报的伤害数及是否已经退出。</summary>
    private float time;
    private int pending;
    private bool closed;

    /// <summary>受理前检查近处可以落水的地面，允许点选空地。</summary>
    /// <param name="source">正在施法的人物。</param>
    /// <param name="target">实际点选和地块许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>从共用施放入口取得真实世界坐标。</summary>
    /// <param name="input">来源、位置和敌我关系。</param>
    /// <param name="target">点选、伤害倍率和地块许可。</param>
    internal static ShoreRingCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new ShoreRingCast(target) : null;

    /// <summary>核对地面点选、距离和任务许可。</summary>
    /// <param name="source">正在施法的人物。</param>
    /// <param name="point">用于作画和结算的实际中心。</param>
    /// <param name="target">本次任务许可及是否点了人物。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && ShoreRingGround.Allows(World.world, point, target);

    /// <summary>压到地面后，已有的水浪和水花可自行收尽。</summary>
    protected override bool SurvivesSource => time >= PressAt;

    /// <summary>锁定点选，记录用于下一拍比较的脚点。</summary>
    /// <param name="input">实际施术者、点选和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        aim = (centre - Source.current_position).normalized;
        if (aim == Vector2.zero) aim = input.Right ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
        ground = new ShoreRingGround(Map, centre, order, Reach);
        drawing = Own(new ShoreRingDrawing(Root, centre, unchecked((int)Id), Reach, appearance));
        drawing.ReadGround(ground);
        ReadFeet(0f);
        Report("环潮起势", centre, 0f, aim, kind: EffectEventKind.Preparing, strength: Reach);
    }

    /// <summary>水环落地时复查挡格，逐拍扫过脚点，最后只画退水。</summary>
    /// <param name="elapsed">正式受理以来的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        float beat = elapsed <= PressAt ? elapsed : PressAt + (elapsed - PressAt) / Tempo;
        if (beat <= time) return;
        if (order.WorldScope?.IsValid() == false || time < PressAt && !ShoreRingGround.Allows(Map, centre, order))
        {
            Cancel();
            return;
        }

        float previous = time;
        time = beat;
        if (previous < PressAt && time >= PressAt)
        {
            if (ground.Read(Map, order)) drawing.ReadGround(ground);
            Report("环潮压落", centre, PressAt, aim, kind: EffectEventKind.Released, strength: PressRadius);
        }

        if (previous < EndOfTravel)
        {
            ReadFeet(previous);
            if (time >= PressAt) ReportWalls(previous);
            if (time >= EndOfTravel)
                Report("环潮收浪", centre, WorldTime(EndOfTravel), aim, kind: EffectEventKind.Recovering, strength: Reach);
        }

        if (time >= EndOfTravel + Drain && pending == 0)
        {
            Report("环潮退尽", centre, WorldTime(time), aim, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(time, elapsed, splashes);
    }

    /// <summary>采集浪头附近的真实脚点，留一格给跨过范围边沿的人物。</summary>
    /// <param name="previous">上一拍结束的世界秒数。</param>
    private void ReadFeet(float previous)
    {
        nextFeet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Reach + 1f, enemies))
        {
            if (touched.Contains(actor.id) || targets?.CanAffect(actor.id) == false) continue;
            Vector3 foot = SpatialActorPose.Foot(actor);
            bool grounded = HasFooting(actor, foot);
            nextFeet[actor.id] = (foot, grounded);
            if (!grounded || time < PressAt) continue;
            if (!feet.TryGetValue(actor.id, out var last)) last = (foot, grounded);
            if (last.Grounded) SweepFoot(actor.id, last.Point, foot, previous);
        }
        (feet, nextFeet) = (nextFeet, feet);
    }

    /// <summary>先核对压落的窄圈，再求移动浪头和移动脚点第一次相遇的位置。</summary>
    /// <param name="actor">脚点所属的人物编号。</param>
    /// <param name="before">上一拍实际脚点。</param>
    /// <param name="after">这一拍实际脚点。</param>
    /// <param name="previous">上一拍的世界秒数。</param>
    private void SweepFoot(long actor, Vector3 before, Vector3 after, float previous)
    {
        if (TrySweepFoot(centre, Reach, before, after, previous, time, out Vector3 foot, out float at))
            Touch(actor, foot, at, Reach);
    }

    internal static bool HasFooting(Actor actor, Vector3 foot) =>
        foot.z <= .05f && actor.move_jump_offset.y <= .05f && !actor.isInAir() && !actor.asset.is_boat;

    internal static bool TrySweepFoot(Vector2 centre, float reach, Vector3 before, Vector3 after, float previous,
        float time, out Vector3 point, out float at)
    {
        point = default;
        at = 0f;
        if (time <= previous) return false;
        float firstAt = Mathf.Max(previous, PressAt);
        float lastAt = Mathf.Min(time, EndOfTravel);
        Vector3 first = Vector3.Lerp(before, after, (firstAt - previous) / (time - previous));
        Vector3 last = Vector3.Lerp(before, after, (lastAt - previous) / (time - previous));
        float firstRadius = Front(firstAt, reach);
        if (((Vector2)first - centre).sqrMagnitude <= firstRadius * firstRadius)
        {
            point = first;
            at = firstAt;
            return previous < PressAt;
        }
        if (firstAt >= lastAt) return false;

        var waveStart = new AbilityCapsule(0, centre, centre, firstRadius, null);
        var waveEnd = new AbilityCapsule(0, centre, centre, Front(lastAt, reach), null);
        var footStart = new AbilityCapsule(0, (Vector2)first, (Vector2)first, 0f, null);
        var footEnd = new AbilityCapsule(0, (Vector2)last, (Vector2)last, 0f, null);
        if (!AbilityPairSweep.Find(waveStart, waveEnd, footStart, footEnd, out float fraction, out _, out _))
            return false;
        point = Vector3.Lerp(first, last, fraction);
        at = Mathf.Lerp(firstAt, lastAt, fraction);
        return true;
    }

    /// <summary>只在可达脚点提交一次水伤，接触水花与伤害回报分别取真实结果。</summary>
    /// <param name="actor">已经发生接触的人物编号。</param>
    /// <param name="foot">扫到的地面脚点。</param>
    /// <param name="at">这次实际接触的时点。</param>
    /// <param name="reach">这一拍允许的最远半径。</param>
    private bool Touch(long actor, Vector3 foot, float at, float reach)
    {
        if (((Vector2)foot - centre).sqrMagnitude > reach * reach || !ground.Reaches(foot) ||
            !ShoreRingGround.Allows(Map, foot, order)) return false;
        Vector2 axis = ((Vector2)foot - centre).normalized;
        if (!CombatDamageEffects.QueueContact(damage, actor, foot, 1f, result =>
        {
            pending--;
            if (closed || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, foot, axis, actor, result.HealthLost, height: foot.z);
            var kind = result.HealthLost > 0 ? EffectEventKind.Damage :
                result.ShieldAbsorbed > 0f ? EffectEventKind.Clash : EffectEventKind.WorldResult;
            Report("环潮结算", foot, WorldTime(at), axis, actor, result.HealthLost, result.ShieldAbsorbed, kind, height: foot.z);
        })) return false;

        touched.Add(actor);
        targets?.Mark(actor);
        pending++;
        splashes.Add((foot, axis, time, false));
        Report("环潮触足", foot, WorldTime(at), axis, actor, kind: EffectEventKind.Contact, height: foot.z);
        return true;
    }

    /// <summary>只在浪头首次够到可见铁墙正面时记录收住的方向。</summary>
    /// <param name="previous">上一拍的世界秒数。</param>
    private void ReportWalls(float previous)
    {
        foreach (Vector2 point in ground.IronFaces)
        {
            Vector2 offset = point - centre;
            float at = Arrival(offset.magnitude, Reach);
            if (at <= previous || at > time) continue;
            Vector2 axis = offset.normalized;
            splashes.Add((point - axis * .08f, axis, time, true));
            Report("环潮撞墙", point, WorldTime(at), axis, kind: EffectEventKind.Clash);
        }
    }

    /// <summary>取得实际向外行进的浪头半径。</summary>
    /// <param name="elapsed">正式受理以来的世界秒数。</param>
    /// <param name="elapsed">已经经过的世界秒数。</param>
    /// <param name="reach">该阵位的浪头外沿。</param>
    internal static float Front(float elapsed, float reach) =>
        Mathf.Lerp(PressRadius, reach, (elapsed - PressAt) / Travel);

    /// <summary>取得浪头第一次到某个地面半径的时点。</summary>
    /// <param name="distance">从干点中心量起的地面距离。</param>
    /// <param name="distance">从干眼量起的距离。</param>
    /// <param name="reach">该阵位的浪头外沿。</param>
    internal static float Arrival(float distance, float reach) =>
        PressAt + Travel * Mathf.InverseLerp(PressRadius, reach, distance);

    /// <summary>回收临时水层。换世界后旧的受击回报不再绘制或报告。</summary>
    protected override void OnCancel()
    {
        closed = true;
        if (!Finished && Map == World.world)
            Report("环潮中断", centre, WorldTime(time), aim, kind: EffectEventKind.Interrupted);
    }
}
