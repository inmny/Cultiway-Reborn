using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一颗短铆钉打进点中的原版铁墙，只恢复这一格的耐久。</summary>
internal sealed class CopperRivetCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CopperRivet", "element_root/iron",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d6a079")
        {
            DistinctTiles = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = GatherTime,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, appearance, _) => Create(input, target, part.Slot.Power, appearance,
                part.Slot.Primary || part.Slot.Index is 0 or 1),
        },
    };

    /// <summary>供基础法术登记使用的编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.copper_rivet";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>原版格的满耐久，以及一锤最多补回的耐久。</summary>
    internal const int FullHealth = 10, MaxRepair = 3;

    /// <summary>聚成铆钉、飞行、散屑和空收各自经过的世界秒数。</summary>
    internal const float GatherTime = .14f, FlightTime = .30f, SettleTime = .34f, EmptyTime = .15f;

    /// <summary>原格对象、编号、底材和点选位置。原版同坐标换材时会沿用格子对象。</summary>
    private readonly WorldTile original;
    private readonly int tileId;
    private readonly TileType ground;
    private readonly Vector2 aim;
    private readonly ConstructionWorldScope scope;

    /// <summary>只有配置了巨相的阵位使用高拱飞行与层叠铜帽。</summary>
    private readonly SpellAppearance appearance;
    private readonly bool grand;
    private readonly bool drawsYoke;
    private float TravelTime => grand ? .78f : FlightTime;
    private float RecoveryTime => grand ? .80f : SettleTime;

    /// <summary>限制到画布能完整容纳的大小，也用于计算高拱高度。</summary>
    private const float LargestShape = 10f;

    /// <summary>当前一锤还能补的耐久，以及第二锤保留的份额。</summary>
    private int repairLimit, reserve;

    /// <summary>铆钉画层、离手和接触位置，以及墙面向外和铆钉前进的方向。</summary>
    private CopperRivetDrawing drawing;
    private Vector3 hand, contact, tip;
    private Vector2 outward, direction, screenAxis;

    /// <summary>离手和结算时点，以及回读确认的修复量。</summary>
    private float releasedAt = -1f, resolvedAt = -1f;
    private int repaired;

    /// <summary>创建时锁定原格，并保留本次点选和世界许可。</summary>
    /// <param name="tile">受理时实际点中的铁墙。</param>
    /// <param name="target">世界坐标及本次行动许可。</param>
    /// <param name="budget">各锤合计可补的耐久。</param>
    /// <param name="appearance">阵位实际采用的形体和增长时间。</param>
    /// <param name="drawsYoke">是否为一拍负责展开主铜梁的阵位。</param>
    private CopperRivetCast(WorldTile tile, in ActiveAbilityTarget target, int budget, SpellAppearance appearance,
        bool drawsYoke)
    {
        original = tile;
        tileId = tile.tile_id;
        ground = tile.main_type;
        aim = target.Position;
        scope = target.WorldScope;
        this.appearance = new SpellAppearance(Mathf.Min(appearance.Target, LargestShape), appearance.Seconds);
        grand = appearance.Target > 1f;
        this.drawsYoke = grand && drawsYoke;
        repairLimit = Mathf.Min(MaxRepair, budget);
        reserve = budget - repairLimit;
    }

    /// <summary>在扣灵力前拒绝满耐久、其他材质和太远的格。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选的地图位置。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TargetTile(source, target) != null;

    internal static bool CanPickWall(Actor source, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        IsIronWall(World.world?.GetTile(Mathf.FloorToInt(target.Position.x), Mathf.FloorToInt(target.Position.y)),
            target.WorldScope) && ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>从正式施放入口锁定同一格。</summary>
    /// <param name="input">施放来源。</param>
    /// <param name="target">实际点选的地图位置。</param>
    internal static CopperRivetCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f);

    /// <summary>从同一个墙格建立一份工序，追加的灵力只供第二锤使用。</summary>
    /// <param name="input">施放来源。</param>
    /// <param name="target">实际点选的地图位置。</param>
    /// <param name="power">由阵位费用对应的修复倍率。</param>
    /// <param name="appearance">阵位实际采用的形体和增长时间。</param>
    /// <param name="drawsYoke">是否为一拍负责展开主铜梁的阵位。</param>
    private static CopperRivetCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float power,
        SpellAppearance appearance = default, bool drawsYoke = false) =>
        TargetTile(input.Source, target) is { } tile
            ? new CopperRivetCast(tile, target, Mathf.RoundToInt(MaxRepair * power), appearance, drawsYoke)
            : null;

    /// <summary>只解析点中的格，不在附近寻找可修的墙。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选的地图位置。</param>
    private static WorldTile TargetTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanRepair(source, tile, point, target.WorldScope) ? tile : null;
    }

    /// <summary>用当前耐久、实际原版材质、距离和世界许可核对这格。</summary>
    /// <param name="source">用当前位置量距离的人物。</param>
    /// <param name="tile">从地图读回的格。</param>
    /// <param name="point">原点选位置。</param>
    /// <param name="scope">本次行动的世界许可。</param>
    private static bool CanRepair(Actor source, WorldTile tile, Vector2 point, ConstructionWorldScope scope) =>
        tile is { health: >= 0 and < FullHealth } && IsIronWall(tile, scope) &&
        (point - source.current_position).sqrMagnitude <= Range * Range;

    private static bool IsIronWall(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && ReferenceEquals(tile.top_type, TopTileLibrary.wall_iron) &&
        ReferenceEquals(tile.Type, TopTileLibrary.wall_iron) &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>按来向选原版墙格靠近人物的一边，把钉尖落在边缘内侧。</summary>
    /// <param name="input">受理时的默认朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 center = (Vector2)original.pos + Vector2.one * .5f;
        var face = Face(center, aim, Source.current_position, input.Right ? Vector2.right : Vector2.left);
        contact = face.Point;
        direction = face.Direction;
        outward = face.Outward;
        drawing = Own(new CopperRivetDrawing(Root, unchecked((int)Id), grand, drawsYoke));
        AimHand();
        Note("补铆聚钉", tip, 0f, EffectEventKind.Preparing);
    }

    internal static (Vector2 Point, Vector2 Outward, Vector2 Direction) Face(Vector2 centre, Vector2 aim,
        Vector2 source, Vector2 forward)
    {
        Vector2 approach = source - centre;
        if (approach == Vector2.zero) approach = -forward;
        Vector2 outward = Mathf.Abs(approach.x) >= Mathf.Abs(approach.y)
            ? new Vector2(Mathf.Sign(approach.x), 0f) : new Vector2(0f, Mathf.Sign(approach.y));
        Vector2 tangent = new(-outward.y, outward.x);
        Vector2 face = centre + outward * .32f + tangent * Mathf.Clamp(Vector2.Dot(aim - centre, tangent), -.22f, .22f);
        return (face, outward, -approach.normalized);
    }

    /// <summary>聚钉后沿固定行程送出。每帧读回原格，命中只写入一次耐久，再画实际结果。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (resolvedAt >= 0f)
        {
            float after = elapsed - resolvedAt;
            if (after >= (repaired > 0 ? RecoveryTime : EmptyTime))
            {
                if (reserve > 0 && CurrentWall() != null)
                {
                    repairLimit = reserve;
                    reserve = 0;
                    repaired = 0;
                    resolvedAt = -1f;
                    releasedAt = elapsed;
                    AimHand();
                    DrawFlight(elapsed, 1f, 0f);
                    Note("补铆复锤出手", tip, elapsed, EffectEventKind.Released);
                    return;
                }
                Note("补铆收尽", tip, elapsed, EffectEventKind.Completed);
                Complete();
            }
            else if (repaired > 0) DrawSeat(after);
            else DrawWithdraw(after / EmptyTime);
            return;
        }

        WorldTile tile = CurrentWall();
        if (tile == null)
        {
            reserve = 0;
            resolvedAt = elapsed;
            Note("补铆空收", tip, elapsed, EffectEventKind.WorldResult);
            DrawWithdraw(0f);
            return;
        }

        if (releasedAt < 0f)
        {
            AimHand();
            DrawFlight(elapsed, Mathf.Clamp01(elapsed / GatherTime), 0f);
            if (elapsed < GatherTime) return;
            releasedAt = elapsed;
            Note("补铆出手", tip, elapsed, EffectEventKind.Released);
            return;
        }

        float travel = (elapsed - releasedAt) / TravelTime;
        if (travel < 1f)
        {
            tip = FlightPoint(travel);
            SetAxis(FlightPoint(travel + .025f) - tip);
            DrawFlight(elapsed, 1f, travel);
            return;
        }

        resolvedAt = elapsed;
        tip = contact;
        SetAxis(contact - FlightPoint(.97f));
        int before = tile.health;
        Note("补铆触铁墙", contact, elapsed, EffectEventKind.Contact, before);
        tile.health = Mathf.Min(FullHealth, before + repairLimit);
        repaired = tile.health - before;
        if (tile.health == FullHealth) reserve = 0;
        Note("补铆修复", contact, elapsed, EffectEventKind.WorldResult, repaired);
        if (repaired > 0)
            ReportResult(SpellResultKind.GroundContact, contact, direction, tileId, repaired);
        DrawSeat(0f);
    }

    /// <summary>统一用真实尖端与触点提交飞行图形。</summary>
    /// <param name="elapsed">这一阵位起手后的秒数。</param>
    /// <param name="gather">聚钉比例。</param>
    /// <param name="travel">飞行比例。</param>
    private void DrawFlight(float elapsed, float gather, float travel)
    {
        if (grand)
            drawing.GrandFlight(tip, contact, outward, screenAxis, appearance.At(elapsed, appearance.Seconds), gather, travel);
        else
            drawing.Flight(tip, screenAxis, gather, travel);
    }

    /// <summary>成功的墙格将铆帽压进实际触点，再回收铜翼。</summary>
    /// <param name="after">本锤确认修复后经过的秒数。</param>
    private void DrawSeat(float after)
    {
        if (grand)
            drawing.GrandSeat(contact, outward, screenAxis, appearance.At(resolvedAt, appearance.Seconds), after / RecoveryTime);
        else
            drawing.Seat(contact, outward, screenAxis, after);
    }

    /// <summary>未能修复时仅收起仍悬空的铆钉。</summary>
    /// <param name="progress">空收比例。</param>
    private void DrawWithdraw(float progress)
    {
        if (grand)
            drawing.GrandWithdraw(tip, screenAxis, appearance.At(resolvedAt, appearance.Seconds), progress);
        else
            drawing.Withdraw(tip, screenAxis, progress);
    }

    /// <summary>读回本次锁定的墙格，重新检查耐久、距离、材质和许可。</summary>
    private WorldTile CurrentWall()
    {
        WorldTile tile = Map.GetTile(original.x, original.y);
        return ReferenceEquals(tile, original) && tile.tile_id == tileId && ReferenceEquals(tile.main_type, ground) &&
            CanRepair(Source, tile, aim, scope) ? tile : null;
    }

    /// <summary>从人物的原版掌前挂点取离手位置，人物动作由原版照常推进。</summary>
    private void AimHand()
    {
        tip = hand = SpatialActorPose.Hand(Source, direction, .32f);
        SetAxis(FlightPoint(.025f) - hand);
    }

    /// <summary>短铆钉先抬起，随后加速落到原版画出来的墙面。</summary>
    /// <param name="travel">离手后的飞行比例。</param>
    private Vector3 FlightPoint(float travel)
    {
        float time = Mathf.Clamp01(travel);
        Vector3 point = Vector3.Lerp(hand, contact, time * (.58f + .42f * time));
        float lift = grand ? .32f + .58f * (appearance.Target - 1f) : .32f;
        point.z += Mathf.Sin(time * Mathf.PI) * lift;
        return point;
    }

    /// <summary>根据实际移动在屏幕上的投影定铆钉朝向。</summary>
    /// <param name="step">地图与高度上的下一小段行程。</param>
    private void SetAxis(Vector3 step)
    {
        Vector2 projected = new(step.x, -(step.y + step.z));
        if (projected.sqrMagnitude > .000001f) screenAxis = projected.normalized;
        else if (screenAxis == Vector2.zero) screenAxis = new(-outward.x, outward.y);
    }

    /// <summary>用同一格编号记录出手、真实触点与结算，供实录逐帧核对。</summary>
    /// <param name="phase">本次动作或结果。</param>
    /// <param name="point">地图位置和离地高度。</param>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    /// <param name="kind">动作或结果的事件类型。</param>
    /// <param name="strength">接触前的耐久或回读后的修复量。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, elapsed, direction, tileId, kind: kind, strength: strength, height: point.z);
}
