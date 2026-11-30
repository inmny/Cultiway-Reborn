using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一团沉露压向点选的干地，只在真正触地时尝试削弱最近的一名接地敌人。</summary>
/// <param name="order">正式入口收到的点选和地图许可。</param>
/// <param name="targets">整阵只削弱同一敌人一次时，共用的已作用人物记录。</param>
/// <param name="appearance">露团形体的外观倍率和增长时间。</param>
/// <param name="radiusScale">真正用于脚点判定的半径倍率。</param>
internal sealed partial class HeavyDewCast(ActiveAbilityTarget order, SpellPatternTargets targets = null,
    SpellAppearance appearance = default, float radiusScale = 1f) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HeavyDew", "element_root/water",
        Cost, Range, Radius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#82bbdc")
        {
            Release = ReleaseAt,
            Effect = LandAt,
            GroundContact = true,
            Once = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, look, shared) => new HeavyDewCast(aim, shared, look, part.Slot.Scale),
        },
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.heavy_dew";

    /// <summary>灵力费用、点选距离、脚点判定半径和削弱的基础秒数。</summary>
    internal const float Cost = 4f, Range = 3.8f, Radius = .75f, WeakenTime = 2.2f;

    /// <summary>本次真实削弱判定使用的半径，按地格计。</summary>
    private float EffectRadius => Radius * radiusScale;

    /// <summary>普通水叶和巨相水叶分别所需的收势时间。</summary>
    private float GroundTailTime => appearance.Target > 1f ? 1.02f : GroundTail;

    /// <summary>沿用原版攻击伤害倍率，使削弱时的普攻伤害降低两成。</summary>
    internal const float DamageMultiplierDelta = -.2f;

    /// <summary>水团成形、触地及两种散开的时长，按世界秒计。</summary>
    internal const float ReleaseAt = .12f, LandAt = .49f, GroundTail = .36f, BlockedTail = .21f;

    /// <summary>起飞投影、计划落点和本次来向。</summary>
    private Vector2 origin, aim, direction;

    /// <summary>已固定的选敌条件和来源境界。</summary>
    private CombatTargeting.CastEnemies enemies;
    private float sourcePower;

    /// <summary>上拍露团底部、真实挡点和实际接地敌人的脚点。</summary>
    private Vector3 previous, touch;
    private Vector2? touchedFoot, weakenedFoot;

    /// <summary>当前时点、真实结束飞行的时点和是否触地。</summary>
    private float time, stoppedAt = -1f;
    private bool landed;

    /// <summary>随本次动作一同回收的原版画层。</summary>
    private HeavyDewDrawing drawing;

    /// <summary>离手的水团自行走完这一段和最后的水花。</summary>
    protected override bool SurvivesSource => time >= ReleaseAt;

    /// <summary>受理前只认近处的干地点选，允许点空地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">要检查的点选和地图许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>按正式入口交付的实际点选创建水团。</summary>
    /// <param name="input">正式施放的来源和落点。</param>
    /// <param name="target">正式入口收到的点选和地图许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new HeavyDewCast(target) : null;

    /// <summary>复核实际坐标、手够到的距离和当前地面。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">要落下露团的位置。</param>
    /// <param name="target">正式入口提供的许可。</param>
    internal static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        World.world is { } map && source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && AllowsGround(map, point, target);

    /// <summary>锁定原版点选和来向，整身继续由原版绘制。</summary>
    /// <param name="input">正式入口交付的来源、坐标和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        Vector2 offset = aim - Source.current_position;
        direction = offset.sqrMagnitude > 0f ? offset.normalized : input.Right ? Vector2.right : Vector2.left;
        origin = Source.current_position + direction * Mathf.Min(.34f, offset.magnitude);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        sourcePower = Source.GetExtend().GetPowerLevel();
        previous = BottomAt(0f);
        drawing = Own(new HeavyDewDrawing(Root, aim, direction, (int)Id, EffectRadius, appearance, offset.magnitude));
        Report("沉露预备", aim, 0f, direction, kind: EffectEventKind.Preparing, strength: EffectRadius);
    }

    /// <summary>先用上拍位置查真实挡面，再检查触地。接触以后只播放一次余势并回收。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float lastTime = time;
        time = elapsed;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }
            if (time < ReleaseAt)
            {
                drawing.Flight(origin, Lift(previous), 0f, Mathf.InverseLerp(0f, ReleaseAt, time), time);
                return;
            }
            if (lastTime < ReleaseAt)
                Report("沉露离手", previous, time, direction, kind: EffectEventKind.Released, height: Lift(previous));

            float fall = Mathf.InverseLerp(ReleaseAt, LandAt, time);
            Vector3 next = BottomAt(fall);
            if (TryBlock(previous, next, out touch, out WorldTile obstacle))
            {
                stoppedAt = time;
                Report(IsWall(obstacle) ? "沉露墙挡" :
                    IsStructure(obstacle?.building) ? "沉露屋挡" : "沉露界挡", touch, time, direction,
                    kind: EffectEventKind.Clash, height: Lift(touch));
            }
            else if (time < LandAt)
            {
                previous = next;
                drawing.Flight(next, Lift(next), fall, 1f, time);
                return;
            }
            else if (AllowsGround(Map, aim, order))
            {
                Land();
            }
            else
            {
                Cancel();
                return;
            }
        }

        float age = time - stoppedAt;
        if (age >= (landed ? GroundTailTime : BlockedTail))
        {
            Report("沉露散尽", touch, time, direction, kind: EffectEventKind.Completed, height: Lift(touch));
            Complete();
        }
        else if (landed) drawing.Land(age, touchedFoot, weakenedFoot, stoppedAt);
        else drawing.Block(touch, Lift(touch), age, BlockedTail, stoppedAt);
    }

    /// <summary>圈内优先削弱最近的合格敌人。整阵限一次时，已成功削弱的人让出后续水滴。</summary>
    private void Land()
    {
        stoppedAt = time;
        landed = true;
        touch = new Vector3(aim.x, aim.y, GroundAt(aim));
        Report("沉露触地", aim, time, direction, kind: EffectEventKind.Contact, strength: EffectRadius);

        Actor nearest = null;
        float best = float.PositiveInfinity;
        foreach (Actor actor in CombatTargeting.EnemiesAround(aim, EffectRadius, enemies))
        {
            if (targets?.CanAffect(actor.id) == false ||
                !WallSparkContact.IsGrounded(Map, actor) || actor.position_height > 0f || actor.move_jump_offset.y > 0f ||
                actor.isAffectedByLiquid() || !AllowsGround(Map, actor.current_position, order)) continue;
            float distance = (actor.current_position - aim).sqrMagnitude;
            if (distance > best || distance == best && actor.id >= nearest.id) continue;
            nearest = actor;
            best = distance;
        }

        if (nearest == null)
        {
            Report("沉露空落", aim, time, direction, kind: EffectEventKind.WorldResult, strength: 0f);
            ReportResult(SpellResultKind.GroundContact, aim, direction);
            return;
        }

        touchedFoot = SpatialActorPose.Foot(nearest);
        var status = CombatStatusEffects.ApplyContactStatus(nearest, StatusEffects.Weaken, WeakenTime,
            SourceAlive ? Source : null, sourcePower, ConstructionStatusApplication.Refresh,
            new BaseStats { [S.multiplier_damage] = DamageMultiplierDelta });
        if (!status.IsNull) targets?.Mark(nearest.id);
        float remaining = status.IsNull ? 0f : CombatStatusEffects.GetStatusRemaining(nearest, StatusEffects.Weaken);
        Report(status.IsNull ? "沉露削弱未附着" : "沉露削弱", touchedFoot.Value, time, direction, nearest.id,
            kind: EffectEventKind.WorldResult, strength: remaining);
        if (remaining > 0f)
        {
            weakenedFoot = touchedFoot;
            if (appearance.Target > 1f)
                Report("沉露湿花", weakenedFoot.Value, time, direction, nearest.id, kind: EffectEventKind.Active);
        }
        // 仍从真实落点接续，只有实际附着的削弱才给出正的确认时长。
        ReportResult(SpellResultKind.GroundContact, aim, direction, nearest.id, remaining);
    }

    /// <summary>水团水平靠近点选，后半程下落加快，最后一拍底部恰到地面。</summary>
    /// <param name="progress">离手到接地的进度。</param>
    private Vector3 BottomAt(float progress)
    {
        Vector2 point = Vector2.Lerp(origin, aim, progress);
        return new Vector3(point.x, point.y, GroundAt(point) + .94f * (1f - progress * progress));
    }

    /// <summary>确认地面仍然干燥、畅通并允许本次作用。</summary>
    /// <param name="map">本次世界。</param>
    /// <param name="point">要核对的真实地面位置。</param>
    /// <param name="target">本次地图许可。</param>
    internal static bool AllowsGround(MapBox map, Vector2 point, in ActiveAbilityTarget target) =>
        WallSparkContact.TileAt(map, point) is { Type: { ground: true, liquid: false, lava: false } } tile &&
        !IsWall(tile) && !IsStructure(tile.building) && target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>接触前中断时留下最近实际位置，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && stoppedAt < 0f && Map == World.world)
            Report("沉露中断", previous, time, direction, kind: EffectEventKind.Interrupted, height: Lift(previous));
    }
}
