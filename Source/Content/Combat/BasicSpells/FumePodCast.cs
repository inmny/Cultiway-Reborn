using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处干地放下一枚蛰雾壳，等首名敌人踏入后只施加一次已有的中毒。</summary>
/// <param name="order">正式地面点选、来源倍率与地图许可。</param>
/// <param name="radiusScale">触脚圈的实际半径倍率。</param>
/// <param name="appearance">巨相硬壳和翻雾的生长曲线。</param>
/// <param name="targets">选择阵中一人只触发一次时，保留已经踩开过壳的人物。</param>
internal sealed class FumePodCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FumePod", "skill_modifiers/poison",
        Cost, Range, Radius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#b18bc4")
        {
            Release = 0f,
            Power = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, look, shared) => CanPlaceAt(input.Source, input.Target, aim)
                ? new FumePodCast(aim, part.Slot.Scale, look, shared) : null,
        },
    };

    /// <summary>基础法术登记与实录使用的编号。</summary>
    internal const string AbilityId = "basic.fume_pod";

    /// <summary>灵力消耗、放置距离和脚点触发半径，距离以地块计。</summary>
    internal const float Cost = 4f, Range = 3.5f, Radius = .52f;

    /// <summary>等待、空收及开壳画面的世界秒数。</summary>
    internal const float WaitFor = 1f, FoldFor = .12f, PuffFor = .34f;

    /// <summary>已有中毒的时长及每秒毒量，沿用基础毒术的单份中毒。</summary>
    internal const float PoisonFor = 2.5f, PoisonPerSecond = 2f;

    /// <summary>预先跟踪一小片邻地的接地脚点，保留上一拍用于确定踏入顺序。</summary>
    private float TriggerRadius => Radius * radiusScale;
    private float WatchRadius => TriggerRadius + 2f;
    private float PuffDuration => appearance.NeedsScaleDrawing ? 1.6f : PuffFor;
    private Dictionary<long, Vector3> previousFeet = new(), currentFeet = new();

    /// <summary>实际落点、翻雾朝向及敌我规则。</summary>
    private Vector2 centre, direction;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>本次画层、实际触脚点和施放时固定的来源境界。</summary>
    private FumePodDrawing drawing;
    private Vector3 contact;
    private float sourcePower;

    /// <summary>上一拍时点和实际开壳时点，开壳前后只有一段会查敌人。</summary>
    private float time, openedAt = -1f;

    /// <summary>开壳后只剩画面，可在来源离场后自行散尽。</summary>
    protected override bool SurvivesSource => openedAt >= 0f;

    /// <summary>正式入口在支付前检查是否点中了近处干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地面点选与地图许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => CanPlaceAt(source, target.Position, target);

    /// <summary>从正式能力入口创建本次施放并再次核对实际落点。</summary>
    /// <param name="input">实际施术者、落点和阵营。</param>
    /// <param name="target">正式点选及地图许可。</param>
    internal static FumePodCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new FumePodCast(target) : null;

    /// <summary>支付前和实际创建时使用同一套距离与地表检查。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">准确的落点。</param>
    /// <param name="target">点地要求及本次地图许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && DryGround(World.world, point, target);

    /// <summary>只认可露出的干地，包括作用发生前重新核对后的实际地块。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="point">落点或脚点的平面位置。</param>
    /// <param name="target">本次地图许可。</param>
    internal static bool DryGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
            tile.top_type is not { wall: true } and not { liquid: true } && tile.building?.isAlive() != true &&
            target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>让壳落在精确点选位置，并记下落地时已经站在附近的人。</summary>
    /// <param name="input">正式受理时的落点、施术者和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - (Vector2)SpatialActorPose.Foot(Source)).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        sourcePower = Source.GetExtend().GetPowerLevel();
        drawing = Own(new FumePodDrawing(Root, centre, unchecked((int)Id), TriggerRadius, appearance));
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, WatchRadius, enemies))
            if (Grounded(actor)) previousFeet[actor.id] = SpatialActorPose.Foot(actor);
        drawing.Shell(0f, 0f);
        Report("蛰雾落壳", centre, 0f, direction, kind: EffectEventKind.Released, strength: TriggerRadius);
    }

    /// <summary>依次处理地块变化、真实踏入和超时。壳开后只等画面散尽。</summary>
    /// <param name="elapsed">从壳落地算起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (openedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !DryGround(Map, centre, order))
            {
                Report("蛰雾受覆空收", centre, elapsed, direction, kind: EffectEventKind.Recovering);
                Finish(elapsed, centre);
                return;
            }

            if (time < WaitFor)
            {
                FindEntrant(elapsed);
                if (openedAt < 0f && elapsed >= WaitFor)
                    Report("蛰雾超时空收", centre, WaitFor, direction, kind: EffectEventKind.Recovering);
            }
        }

        time = elapsed;
        if (openedAt >= 0f)
        {
            if (time - openedAt >= PuffDuration) Finish(time, contact);
            else drawing.Open(contact, direction, (time - openedAt) / PuffDuration, time);
        }
        else if (time >= WaitFor + FoldFor) Finish(time, centre);
        else if (time >= WaitFor || appearance.NeedsScaleDrawing)
            drawing.Shell(Mathf.Clamp01((time - WaitFor) / FoldFor), time);
    }

    /// <summary>比较同一拍内各实际脚点的入圈时刻，同刻用人物编号决定先后。</summary>
    /// <param name="elapsed">本拍的世界时点，用于排除等待结束后的踏入。</param>
    private void FindEntrant(float elapsed)
    {
        Actor first = null;
        Vector3 firstFoot = default;
        float earliest = 1f;
        currentFeet.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, WatchRadius, enemies))
        {
            if (!Grounded(actor)) continue;
            Vector3 foot = SpatialActorPose.Foot(actor);
            currentFeet[actor.id] = foot;
            if (targets?.CanAffect(actor.id) == false) continue;
            float fraction = 1f;
            if (previousFeet.TryGetValue(actor.id, out Vector3 last))
            {
                if (!TryEnter(last, foot, out fraction)) continue;
                foot = Vector3.Lerp(last, foot, fraction);
            }
            else if (((Vector2)foot - centre).sqrMagnitude > TriggerRadius * TriggerRadius) continue;

            if (Mathf.Lerp(time, elapsed, fraction) >= WaitFor || !DryGround(Map, foot, order) ||
                fraction > earliest || fraction == earliest && first != null && actor.id >= first.id) continue;
            earliest = fraction;
            first = actor;
            firstFoot = foot;
        }

        (previousFeet, currentFeet) = (currentFeet, previousFeet);
        if (first != null) Open(first, firstFoot, Mathf.Lerp(time, elapsed, earliest));
    }

    /// <summary>用两拍接地脚点的连线找入圈处，落壳前已在圈内的站位需先离开。</summary>
    /// <param name="before">上一拍的实际脚点。</param>
    /// <param name="after">本拍的实际脚点。</param>
    /// <param name="fraction">入圈占这段移动的时间比例。</param>
    private bool TryEnter(Vector2 before, Vector2 after, out float fraction)
    {
        fraction = 0f;
        Vector2 offset = before - centre, step = after - before;
        float gap = offset.sqrMagnitude - TriggerRadius * TriggerRadius;
        float toward = -Vector2.Dot(offset, step);
        if (gap <= 0f || toward <= 0f) return false;
        float crossing = toward * toward - step.sqrMagnitude * gap;
        if (crossing <= 0f) return false;
        fraction = gap / (toward + Mathf.Sqrt(crossing));
        return fraction <= 1f;
    }

    /// <summary>只采集实际立在地上的脚点，跳跃、飞行、船和游泳都不能开壳。</summary>
    /// <param name="actor">敌我规则已经筛过的候选人物。</param>
    private bool Grounded(Actor actor) => !actor.asset.is_boat && !actor.isInAir() && !actor.isFlying() &&
        actor.position_height <= .001f && !actor.isAffectedByLiquid() && DryGround(Map, actor.current_position, order);

    /// <summary>先锁住开壳结果，再只给眼前这一名踩入者施加现有的毒。</summary>
    /// <param name="actor">实际最先踏入者。</param>
    /// <param name="foot">真实入圈处的接地脚点。</param>
    /// <param name="at">两拍之间计算出的实际触发时刻。</param>
    private void Open(Actor actor, Vector3 foot, float at)
    {
        openedAt = at;
        contact = foot;
        targets?.Mark(actor.id);
        Vector2 outward = ((Vector2)foot - centre).normalized;
        if (outward != Vector2.zero) direction = outward;
        Report("蛰雾触脚开壳", foot, at, direction, actor.id, kind: EffectEventKind.Contact, height: foot.z);
        ReportResult(SpellResultKind.GroundContact, foot, direction, actor.id, height: foot.z);
        if (!actor.hasTrait(S_Trait.poison_immune) &&
            !CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Poison, out _))
        {
            var poison = CombatStatusEffects.ApplyConfirmedStatus(actor, StatusEffects.Poison, PoisonFor, Source, sourcePower);
            if (!poison.IsNull)
            {
                ref var tick = ref poison.GetComponent<StatusTickState>();
                tick.Value = PoisonPerSecond * order.RuntimeData.ResolveEffectScale();
                tick.Element = ElementComposition.Static.Poison;
                Report("蛰雾中毒", foot, at, direction, actor.id, kind: EffectEventKind.WorldResult,
                    strength: poison.GetComponent<AliveTimeLimit>().value, height: foot.z);
                return;
            }
        }
        Report("蛰雾未新增中毒", foot, at, direction, actor.id, kind: EffectEventKind.WorldResult, height: foot.z);
    }

    /// <summary>记录结束并交回共用施放占用和画层。</summary>
    /// <param name="at">实际观察到画面退出的时点。</param>
    /// <param name="point">最后出现画面的地点。</param>
    private void Finish(float at, Vector2 point)
    {
        Report("蛰雾收尽", point, at, direction, kind: EffectEventKind.Completed);
        Complete();
    }
}
