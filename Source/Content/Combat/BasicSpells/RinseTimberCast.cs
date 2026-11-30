using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片水送到点中的住宅，只结束这座屋子的原版燃烧。</summary>
internal sealed class RinseTimberCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RinseTimber", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#78d4e8")
        {
            DistinctTiles = true,
            Sequential = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = GatherTime,
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, appearance, _) => TargetTile(input.Source, aim) is { } tile
                ? new RinseTimberCast(tile, aim.WorldScope, part.Slot.Primary, appearance) : null,
        },
    };

    /// <summary>供基础法术登记使用的编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.rinse_timber";
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>原版房屋的燃烧编号，以及聚水、飞行和收势的世界秒数。</summary>
    private const string Burning = "burning";
    internal const float GatherTime = .11f, TravelTime = .23f, SettleTime = .30f, EmptyTime = .12f;

    /// <summary>守檐阵位留住一部分水，最多等屋火复燃一秒。</summary>
    private const float GuardTime = 1f;
    private readonly bool keepWater;
    private float rekindleAt = -1f;

    /// <summary>巨相独有的水幕和生长时间。原式保留短水片。</summary>
    private readonly SpellAppearance appearance;
    private RinseTimberCanopy canopy;
    private float FlightTime => canopy == null ? TravelTime : Mathf.Clamp(appearance.Seconds, .80f, 2.5f);
    private float RunoffTime => canopy == null ? SettleTime : 1.15f;

    /// <summary>锁定点中的占地格、原建筑身份及本次世界许可。</summary>
    private readonly Vector2Int cell;
    private readonly Building house;
    private readonly BuildingData houseData;
    private readonly ConstructionWorldScope scope;

    /// <summary>水片的画层、离手点、实际屋身接触和退出时点。</summary>
    private RinseTimberDrawing drawing;
    private Vector3 hand, contact;
    private Vector2 direction;
    private float releasedAt = -1f, resolvedAt = -1f;

    /// <summary>原版燃烧在水片触屋后确实结束。</summary>
    internal bool Extinguished { get; private set; }

    /// <summary>创建时锁定建筑，防止原处换屋后误作用到新建筑。</summary>
    /// <param name="tile">点选的原版建筑占地格。</param>
    /// <param name="scope">本次行动的世界许可。</param>
    /// <param name="keepWater">是否留水守候同一屋子的复燃。</param>
    /// <param name="appearance">水幕的外观大小和生长时间。</param>
    private RinseTimberCast(WorldTile tile, ConstructionWorldScope scope, bool keepWater = false,
        SpellAppearance appearance = default)
    {
        cell = tile.pos;
        house = tile.building;
        houseData = house.data;
        this.scope = scope;
        this.keepWater = keepWater;
        this.appearance = appearance;
    }

    /// <summary>正式受理在支付前核对点选。</summary>
    /// <param name="source">准备施法的原版人物。</param>
    /// <param name="target">实际点中的地图位置及世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TargetTile(source, target) != null;

    /// <summary>在正式施放入口锁定同一拍点中的建筑。</summary>
    /// <param name="input">共用施放入口提供的来源。</param>
    /// <param name="target">已选中的地图位置及世界许可。</param>
    internal static RinseTimberCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        TargetTile(input.Source, target) is { } tile ? new RinseTimberCast(tile, target.WorldScope) : null;

    /// <summary>从建筑占地格取原版住宅，并检查此刻是否符合施放条件。</summary>
    /// <param name="source">准备施法的原版人物。</param>
    /// <param name="target">只接受地图点选。</param>
    private static WorldTile TargetTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanReach(source, tile, tile?.building, target.WorldScope) && ActiveBurn(tile.building) != null
            ? tile : null;
    }

    /// <summary>受理和飞行共用住宅、竣工、距离和世界许可检查。</summary>
    /// <param name="source">从当前位置量距离的施术者。</param>
    /// <param name="tile">当前世界里的原点选格。</param>
    /// <param name="house">受理时要求的建筑。</param>
    /// <param name="scope">本次行动的动态许可。</param>
    internal static bool CanReach(Actor source, WorldTile tile, Building house, ConstructionWorldScope scope) =>
        house?.data != null && tile?.building == house && house.current_tile is { } baseTile &&
        house.asset is { city_building: true, building_type: BuildingType.Building_Civ, type: "type_house", flora: false } &&
        house.isUsable() && house.isNormal() && !house.isUnderConstruction() &&
        ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile) &&
            (baseTile == tile || scope.Allows(AbilityId, baseTile)));

    /// <summary>原版会暂时保留已结束的状态记录，只认仍在燃烧的那一条。</summary>
    /// <param name="house">要读取燃烧状态的原版建筑。</param>
    internal static Status ActiveBurn(Building house) =>
        house.getStatusesDict().TryGetValue(Burning, out Status status) &&
        !status.is_finished && status.getRemainingTime() > 0d ? status : null;

    /// <summary>取原版屋身的落点，在施术者朝屋的一侧聚水。</summary>
    /// <param name="input">正式受理交付的默认朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = ((Vector2)house.current_tile.posV3 - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        drawing = Own(new RinseTimberDrawing(Root, -direction.x, unchecked((int)Id)));
        if (appearance.Target > 1f)
            canopy = Own(new RinseTimberCanopy(Root, direction, unchecked((int)Id), appearance));
        contact = drawing.ReadContact(house);
        AimHand();
        Note("洗梁聚水", hand, 0f, EffectEventKind.Preparing);
    }

    /// <summary>持续复核原屋，抵达后只结算一次，再从该时点画出落水或空收。</summary>
    /// <param name="elapsed">正式受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (resolvedAt >= 0f)
        {
            float after = elapsed - resolvedAt;
            if (Extinguished && keepWater && after >= RunoffTime)
            {
                AdvanceGuard(elapsed, after);
                return;
            }
            if (after >= (Extinguished ? RunoffTime : EmptyTime))
            {
                Note("洗梁收尽", Extinguished ? contact : LastWaterPoint, elapsed, EffectEventKind.Completed);
                Complete();
            }
            else if (Extinguished) Runoff(after / RunoffTime);
            else Withdraw(after / EmptyTime);
            return;
        }

        WorldTile tile = Map.GetTile(cell.x, cell.y);
        Status burn = ReferenceEquals(house.data, houseData) && CanReach(Source, tile, house, scope)
            ? ActiveBurn(house) : null;
        if (burn == null)
        {
            resolvedAt = elapsed;
            Note("洗梁空收", LastWaterPoint, elapsed, EffectEventKind.WorldResult);
            Withdraw(0f);
            return;
        }

        contact = drawing.ReadContact(house);
        if (releasedAt < 0f)
        {
            AimHand();
            DrawFlight(0f, Mathf.Clamp01(elapsed / GatherTime));
            if (elapsed < GatherTime) return;
            releasedAt = elapsed;
            Note("洗梁送水", hand, elapsed, EffectEventKind.Released);
            return;
        }

        float travel = (elapsed - releasedAt) / FlightTime;
        if (travel < 1f)
        {
            DrawFlight(travel, 1f);
            return;
        }

        resolvedAt = elapsed;
        Note("洗梁水片触屋", contact, elapsed, EffectEventKind.Contact);
        Extinguished = Extinguish(house, burn);
        Note(Extinguished ? "洗梁屋火熄灭" : "洗梁空收", contact, elapsed,
            EffectEventKind.WorldResult, Extinguished ? 1f : 0f);
        if (Extinguished)
        {
            Runoff(0f);
            // 水已经落到这座屋子。浅渠接续以实际屋基地点定向，避开贴图上的离地落点。
            WorldTile foundation = house.current_tile;
            ReportResult(SpellResultKind.GroundContact, foundation.posV3, direction, foundation.tile_id, 1f);
        }
        else Withdraw(0f);
    }

    /// <summary>当前主体位置，用于原地空收。</summary>
    private Vector3 LastWaterPoint => canopy?.LastPoint ?? drawing.LastPoint ?? hand;

    /// <summary>同一掌前起点与屋缘终点驱动两种画法。</summary>
    /// <param name="travel">飞行进度。</param>
    /// <param name="gather">聚水进度。</param>
    private void DrawFlight(float travel, float gather)
    {
        if (canopy == null) drawing.Flight(hand, contact, direction, travel, gather);
        else canopy.Flight(hand, contact, travel, gather, FlightTime);
    }

    /// <summary>确认屋火熄灭后，水沿屋缘翻落。</summary>
    /// <param name="age">落水进度。</param>
    private void Runoff(float age)
    {
        if (canopy == null) drawing.Runoff(contact, age);
        else canopy.Runoff(contact, age);
    }

    /// <summary>目标提前失效时让水在当下位置散掉。</summary>
    /// <param name="age">空收进度。</param>
    private void Withdraw(float age)
    {
        if (canopy == null) drawing.Withdraw(age);
        else canopy.Withdraw(age);
    }

    /// <summary>原水片落下后沿屋檐留水，仍可触及原屋时才接住一次复燃。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    /// <param name="after">屋火首次熄灭后经过的世界秒数。</param>
    private void AdvanceGuard(float elapsed, float after)
    {
        if (rekindleAt >= 0f && elapsed - rekindleAt < SettleTime)
        {
            drawing.Runoff(contact, (elapsed - rekindleAt) / SettleTime);
            return;
        }

        WorldTile tile = Map.GetTile(cell.x, cell.y);
        if (rekindleAt >= 0f || after >= RunoffTime + GuardTime ||
            !ReferenceEquals(house.data, houseData) || !CanReach(Source, tile, house, scope))
        {
            Note("洗梁收尽", contact, elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }

        contact = drawing.ReadContact(house);
        Status burn = ActiveBurn(house);
        if (burn == null)
        {
            canopy?.Clear();
            drawing.HoldAtEave(contact, (after - RunoffTime) / GuardTime);
            return;
        }

        rekindleAt = elapsed;
        Note("洗梁余水触屋", contact, elapsed, EffectEventKind.Contact);
        if (Extinguish(house, burn))
        {
            Note("洗梁复燃再灭", contact, elapsed, EffectEventKind.WorldResult, 1f);
            drawing.Runoff(contact, 0f);
        }
        else
        {
            Note("洗梁空收", contact, elapsed, EffectEventKind.WorldResult);
            Complete();
        }
    }

    internal static bool Extinguish(Building house, Status burn)
    {
        house.stopFire();
        return burn.is_finished && ActiveBurn(house) == null;
    }

    /// <summary>从原版人物的掌前挂点取水片的离手位置。</summary>
    private void AimHand() =>
        hand = SpatialActorPose.Hand(Source, direction, Mathf.Clamp(SpatialActorPose.Height(Source) * .27f, .20f, .48f));

    /// <summary>把动作时点、原版建筑编号和真实接触的平面位置及高度交给实录。</summary>
    /// <param name="phase">本次动作或结果的名称。</param>
    /// <param name="point">地图位置及离地高度。</param>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    /// <param name="kind">实录中的事件类型。</param>
    /// <param name="strength">回读确认的灭火数。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, elapsed, direction, houseData.id, kind: kind, strength: strength, height: point.z);
}
