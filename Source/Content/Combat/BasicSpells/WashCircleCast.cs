using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选处铺开一次浅潮，水头走到友方脚下时清除普通中毒。</summary>
/// <param name="order">正式点选及本次任务许可。</param>
/// <param name="appearance">水浪高度、细节和长成时间。</param>
/// <param name="radiusScale">阵位真实通水半径的倍率。</param>
/// <param name="breath">主位清毒成功后最多回复的体力点数。</param>
/// <param name="targets">选择整阵单次结算时，共用的已清毒人物记录。</param>
internal sealed class WashCircleCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    float radiusScale = 1f, int breath = 0, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WashCircle", "element_root/water",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#77d9d1")
        {
            Release = 0f,
            Scale = true,
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.StatusCleared],
            Create = (input, aim, part, look, shared) => CanPlaceAt(input.Source, input.Target, aim)
                ? new WashCircleCast(aim, look, part.Slot.Scale,
                    part.Slot.Power > 1f ? Mathf.RoundToInt(4f * part.Slot.Power) : 0, shared)
                : null,
        },
    };

    /// <summary>基础法术和实录共用的编号。</summary>
    internal const string AbilityId = "basic.wash_circle";

    /// <summary>建议灵力费用、点选距离和水面半径，距离以地块计。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 1.2f;

    /// <summary>水头铺到外沿、通过脚点和当地水痕退尽各用的世界秒数。</summary>
    internal const float SpreadTime = .34f, FaceTime = .074f, DrainTime = .26f;

    /// <summary>巨相的水头走过放大的实地，留足卷浪和退水两段时间。</summary>
    private float Spread => Mathf.Lerp(SpreadTime, .89f, radiusScale - 1f);
    private float Face => Mathf.Lerp(FaceTime, .14f, radiusScale - 1f);
    private float Drain => Mathf.Lerp(DrainTime, .52f, radiusScale - 1f);
    private float EffectRadius => Radius * radiusScale;

    /// <summary>水头走过的友方编号，以及确实清毒的脚点、来向和时点。</summary>
    private readonly HashSet<long> touched = new();
    private readonly List<(Vector2 Foot, Vector2 Direction, float Time)> splits = new();

    /// <summary>圆面内不通水的原版地格，每拍随真实地图刷新。</summary>
    private readonly List<Vector2Int> closedCells = new();

    /// <summary>本次出水的固定位置、方向、阵营和原版画层。</summary>
    private Vector2 centre, direction;
    private Kingdom kingdom;
    private WashCircleDrawing drawing;
    private WashCircleGrandDrawing grandDrawing;

    /// <summary>水纹的起伏角度和已过去的世界秒数。</summary>
    private float flowAngle, time;

    /// <summary>供正式登记在支付前核对地面点选，空场也可施放。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">未吸附到格心的点选及任务许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>使用正式入口送来的地面位置建立专属施放。</summary>
    /// <param name="input">正式入口的来源和实际地面位置。</param>
    /// <param name="target">点选及任务许可。</param>
    internal static WashCircleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new WashCircleCast(target) : null;

    /// <summary>点选须落在近处可通水的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">点选的原版地图坐标。</param>
    /// <param name="target">本次点选及任务许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        target.Object == null && CanSpreadAt(source, point, target);

    internal static bool CanSpreadAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && Passes(TileAt(World.world, point), target);

    /// <summary>把第一拍水定在实际点选处，后续水面留在原地。</summary>
    /// <param name="input">入口交来的真实点选与方向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        flowAngle = Mathf.Atan2(direction.y, direction.x) + .6f * PixelMotion.Noise(unchecked((int)Id), 0);
        drawing = Own(new WashCircleDrawing(Root, centre, flowAngle, EffectRadius, Spread, Drain));
        if (appearance.Target > 1f)
            grandDrawing = Own(new WashCircleGrandDrawing(Root, centre, flowAngle, EffectRadius,
                Spread, Drain, appearance, CanFlow));
        Report("返潮起水", centre, 0f, direction, kind: EffectEventKind.Released, strength: EffectRadius);
    }

    /// <summary>随世界时间逐拍铺水、结算经过的脚点并退尽画层。</summary>
    /// <param name="elapsed">从出水到现在的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false || !Passes(TileAt(Map, centre), order))
        {
            Cancel();
            return;
        }

        float previous = time;
        time = elapsed;
        RefreshGround();
        if (ObservesResults) ReportForwardContact(previous);
        if (previous < Spread + Face)
        {
            CombatTargeting.ForEachActor(Source, centre, EffectRadius, CombatTargeting.TargetDisposition.Any,
                actor => Touch(actor, previous));
            if (time >= Spread + Face)
            {
                if (splits.Count == 0)
                    Report("返潮空收", centre, time, direction, kind: EffectEventKind.WorldResult);
                Report("返潮退水", centre, time, direction, kind: EffectEventKind.Recovering);
            }
        }

        if (time >= Spread + Drain)
        {
            Report("返潮退尽", centre, time, direction, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(time, splits, closedCells);
        grandDrawing?.Draw(time, splits);
    }

    /// <summary>接续只取正前方的一处水头，等浅潮实际铺到那里才交出地面接触。</summary>
    /// <param name="previous">上一拍结束时的世界秒数。</param>
    private void ReportForwardContact(float previous)
    {
        const float radial = .9f;
        float arrives = Arrival(radial, Mathf.Atan2(direction.y, direction.x) - flowAngle, Spread);
        if (previous >= arrives || time < arrives) return;

        Vector2 point = centre + direction * (EffectRadius * radial);
        if (!Passes(TileAt(Map, point), order) || !CanFlow(point)) return;
        Report("返潮前沿触地", point, time, direction, kind: EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, point, direction, amount: 1f);
    }

    /// <summary>只在水头通过可达的低脚点时处理一次，真实清除后才留下分流。</summary>
    /// <param name="actor">当前圈内的原版人物。</param>
    /// <param name="previous">上一拍结束时的世界秒数。</param>
    private void Touch(Actor actor, float previous)
    {
        if (touched.Contains(actor.id) || targets?.CanAffect(actor.id) == false ||
            !SkillTargetRelationResolver.IsFriendly(Source, actor, kingdom)) return;

        Vector3 foot = SpatialActorPose.Foot(actor);
        if (!FootReachesWater(actor, foot)) return;
        Vector2 offset = (Vector2)foot - centre;
        float angle = Mathf.Atan2(offset.y, offset.x) - flowAngle;
        if (offset.sqrMagnitude > EffectRadius * EffectRadius) return;
        float arrives = Arrival(offset.magnitude / EffectRadius, angle, Spread);
        if (arrives > time || arrives + Face <= previous || !CanFlow(foot)) return;

        touched.Add(actor.id);
        int removed = ClearPoison(actor);
        if (removed <= 0) return;

        targets?.Mark(actor.id);
        Vector2 flow = offset.sqrMagnitude > .000001f ? offset.normalized : direction;
        splits.Add((foot, flow, time));
        Report("返潮清毒", foot, time, flow, actor.id, kind: EffectEventKind.WorldResult,
            strength: removed, height: foot.z);
        ReportResult(SpellResultKind.StatusCleared, foot, flow, actor.id, removed, height: foot.z);
        if (breath > 0) RestoreBreath(actor, foot, flow);
    }

    /// <summary>仅在清毒确认后补回缺失的体力，并上报实际所得。</summary>
    /// <param name="actor">刚刚从水头经过后解毒的人物。</param>
    /// <param name="foot">实际确认清毒的位置。</param>
    /// <param name="flow">通过脚下的实际水流方向。</param>
    private void RestoreBreath(Actor actor, Vector3 foot, Vector2 flow)
    {
        int before = actor.getStamina();
        int amount = Mathf.Min(breath, actor.getMaxStamina() - before);
        if (amount <= 0) return;
        actor.restoreStamina(amount);
        int gained = actor.getStamina() - before;
        if (gained > 0)
            Report("返潮回气", foot, time, flow, actor.id, kind: EffectEventKind.WorldResult,
                strength: gained, height: foot.z);
    }

    /// <summary>水头向外减速，水舌错时伸展，在实际设定的半径处收住。</summary>
    /// <param name="radial">到点选中心的距离占半径的比例。</param>
    /// <param name="angle">以本次出水方向为基准的角度。</param>
    /// <param name="spread">水头走到外沿所用的世界秒数。</param>
    internal static float Arrival(float radial, float angle, float spread)
    {
        float swell = Mathf.Sin(angle * 3f + radial * 2f) + .45f * Mathf.Cos(angle * 5f - radial * 3f);
        return spread * radial * (.65f + .35f * radial) + .125f * radial * (1f - radial) * swell;
    }

    /// <summary>读出圆面周围的墙、非地面和任务禁区，供脚点与画面共用。</summary>
    internal static bool FootReachesWater(Actor actor, Vector3 foot) =>
        actor.isAlive() && !actor.asset.is_boat && !actor.isInsideSomething() && !actor.isInAir() && !actor.isInMagnet() &&
        Mathf.Max(0f, foot.z) + Mathf.Max(0f, actor.move_jump_offset.y) <= .12f;

    internal static int ClearPoison(Actor actor)
    {
        if (!CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Poison, out _)) return 0;
        int removed = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Poison);
        return CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Poison, out _) ? 0 : removed;
    }

    private void RefreshGround() => ReadClosedGround(Map, centre, EffectRadius, order, closedCells);

    internal static void ReadClosedGround(MapBox map, Vector2 centre, float radius, in ActiveAbilityTarget order,
        List<Vector2Int> closedCells)
    {
        closedCells.Clear();
        int left = Mathf.FloorToInt(centre.x - radius), right = Mathf.FloorToInt(centre.x + radius);
        int bottom = Mathf.FloorToInt(centre.y - radius), top = Mathf.FloorToInt(centre.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
            if (!Passes(map.GetTile(column, row), order))
                closedCells.Add(new Vector2Int(column, row));
    }

    /// <summary>水从选点沿真实地面走，过不了沿途的墙格或正式敌方屏障。</summary>
    /// <param name="point">需要核对的实地像素或人物脚点。</param>
    private bool CanFlow(Vector2 point) => CanFlow(centre, point, closedCells, kingdom, Source.id);

    internal static bool CanFlow(Vector2 centre, Vector2 point, List<Vector2Int> closedCells, Kingdom kingdom, long source)
    {
        Vector2 offset = point - centre;
        if (offset.sqrMagnitude > 0f)
        {
            foreach (Vector2Int cell in closedCells)
            {
                float enter = 0f, leave = 1f;
                if (ClipAxis(centre.x, offset.x, cell.x, ref enter, ref leave) &&
                    ClipAxis(centre.y, offset.y, cell.y, ref enter, ref leave) && leave > 0f)
                    return false;
            }
        }
        return !ConstructedAbilityService.TryClipSweepRay(centre, point, kingdom, source, out _);
    }

    /// <summary>并入这条线段在地格一轴内所占的区间。</summary>
    /// <param name="start">本轴的水面起点。</param>
    /// <param name="offset">本轴到待核对位置的偏移。</param>
    /// <param name="cell">地格在本轴的较小坐标。</param>
    /// <param name="enter">两轴已知的最晚进入比例。</param>
    /// <param name="leave">两轴已知的最早离开比例。</param>
    private static bool ClipAxis(float start, float offset, int cell, ref float enter, ref float leave)
    {
        if (offset == 0f) return start >= cell && start <= cell + 1f;
        float first = (cell - start) / offset, last = (cell + 1f - start) / offset;
        enter = Mathf.Max(enter, Mathf.Min(first, last));
        leave = Mathf.Min(leave, Mathf.Max(first, last));
        return enter <= leave;
    }

    /// <summary>按原版地图坐标取实际地块。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">准确的地面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只让这次浅潮通过连续、开放且许可的实地。</summary>
    /// <param name="tile">水底实际经过的地块。</param>
    /// <param name="target">本次任务许可。</param>
    private static bool Passes(WorldTile tile, in ActiveAbilityTarget target) =>
        tile?.main_type is { ground: true, liquid: false, block: false, wall: false, mountains: false } &&
        tile.Type is { block: false, wall: false, liquid: false } &&
        tile.top_type is not ({ block: true } or { wall: true }) &&
        target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>同世界内中断时记录退场位置，共用宿主回收画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("返潮中断", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
