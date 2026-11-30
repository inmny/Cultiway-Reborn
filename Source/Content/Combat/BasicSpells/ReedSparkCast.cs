using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从手边低送一簇火籽，只点着选中格里的一株原版植被。</summary>
/// <param name="order">本次点选和世界作用许可。</param>
/// <param name="appearance">火籽与确认点火后的巨相画法。</param>
internal sealed class ReedSparkCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReedSpark", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#ffc067")
        {
            Release = 0f, DistinctTiles = true, Results = [SpellResultKind.GroundContact],
            VisualScale = true, VisualGrowth = true,
            Create = (_, aim, _, look, _) => new ReedSparkCast(aim, look),
        },
    };

    /// <summary>登记编号、灵力费用和最大点选距离。</summary>
    internal const string AbilityId = "basic.reed_spark";
    internal const float Cost = 3f, Range = 5f;

    /// <summary>原版植被着火时挂上的状态编号。</summary>
    internal const string Burning = "burning";

    /// <summary>活植被点着后，火穗生长再逐枝收束的时长。</summary>
    private const float BloomTime = 1.85f;

    /// <summary>固定的点选格、格心、植被编号和出手朝向。</summary>
    private Vector2Int cell;
    private Vector2 landing, direction;
    private long plantId;

    /// <summary>手边出发点和上次实际经过的位置，纵深存离地高度。</summary>
    private Vector3 launch, previous;

    /// <summary>火籽到达格心所需的世界秒数。</summary>
    private float flightTime;

    /// <summary>只在飞行中使用的像素画层。</summary>
    private ReedSparkDrawing drawing;

    /// <summary>巨相专用画层和已确认点火的时刻。</summary>
    private ReedSparkGrandDrawing grand;
    private float litAt = -1f;

    /// <summary>火籽一旦离手，就可以独立飞完这一段。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>供登记入口在支付前检查实际植被、距离、燃烧状态和路径。</summary>
    /// <param name="caster">原版施术人物。</param>
    /// <param name="target">地图点选和本次世界许可。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target)
    {
        if (caster?.data == null || !caster.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false || World.world is not { } map) return false;

        Vector2 point = target.Position;
        if (!((point - caster.current_position).sqrMagnitude <= Range * Range)) return false;
        Vector2Int selected = Vector2Int.FloorToInt(point);
        WorldTile tile = map.GetTile(selected.x, selected.y);
        if (IgnitablePlant(tile, target.WorldScope) == null) return false;

        Vector2 centre = tile.posV3;
        Vector3 hand = HandAt(caster, centre);
        return ((centre - caster.current_position).sqrMagnitude <= Range * Range) &&
               FirstWall(map, hand, centre, out _) == null;
    }

    /// <summary>正式入口在落定支付前还能拒绝已经失效的点选。</summary>
    /// <param name="input">共同施放入口给出的实际人物和位置。</param>
    /// <param name="target">点选地块和本次世界许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new ReedSparkCast(target) : null;

    /// <summary>锁定点选格和当时的植被，立即从手边送出低位火籽。</summary>
    /// <param name="input">正式施放入口给出的实际人物和位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        cell = Vector2Int.FloorToInt(order.Position);
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        landing = tile.posV3;
        plantId = tile.building.id;
        launch = previous = HandAt(Source, landing);
        direction = (landing - (Vector2)launch).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        flightTime = .18f + .036f * Vector2.Distance(Source.current_position, landing);
        if (appearance.Target > 1f) grand = Own(new ReedSparkGrandDrawing(Root));
        else drawing = Own(new ReedSparkDrawing(Root));
        DrawFlight(0f, launch);
        Report("芦火出籽", launch, 0f, direction, kind: EffectEventKind.Released, height: launch.z);
    }

    /// <summary>沿已走过的短段查挡墙，首次触地时只尝试点着原来选中的植被。</summary>
    /// <param name="elapsed">出手后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false)
        {
            Report("芦火中断", previous, elapsed, direction, kind: EffectEventKind.Interrupted, height: previous.z);
            Cancel();
            return;
        }

        if (litAt >= 0f)
        {
            DrawBloom(elapsed);
            return;
        }

        Vector3 current = FlightAt(Mathf.Clamp01(elapsed / flightTime));
        WorldTile wall = FirstWall(Map, previous, current, out float fraction);
        if (wall != null)
        {
            Vector3 hit = Vector3.Lerp(previous, current, fraction);
            Report("芦火挡住空收", hit, elapsed, direction, target: wall.tile_id,
                kind: EffectEventKind.Interrupted, height: hit.z);
            Cancel();
            return;
        }

        if (elapsed < flightTime)
        {
            previous = current;
            DrawFlight(elapsed / flightTime, current);
            return;
        }

        Report("芦火触地", landing, elapsed, direction, target: plantId, kind: EffectEventKind.Contact);
        Building plant = IgnitablePlant(Map.GetTile(cell.x, cell.y), order.WorldScope);
        bool lit = false;
        if (plant != null && plant.id == plantId)
        {
            ActionLibrary.addBurningEffectOnTarget(SourceAlive ? Source : null, plant);
            lit = plant.hasStatus(Burning);
        }

        Report(lit ? "芦火植被点着" : "芦火触地空收", landing, elapsed, direction, target: plantId,
            kind: EffectEventKind.WorldResult, strength: lit ? 1f : 0f);
        if (lit) ReportResult(SpellResultKind.GroundContact, landing, direction, plantId, amount: 1f);
        if (lit && grand != null)
        {
            litAt = elapsed;
            DrawBloom(elapsed);
            return;
        }
        Complete();
    }

    /// <summary>围绕实际点燃的格心描绘火穗，植被熄火或消失时立即退场。</summary>
    /// <param name="elapsed">出手后经过的世界秒数。</param>
    private void DrawBloom(float elapsed)
    {
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        float age = elapsed - litAt;
        if (age >= BloomTime || tile?.building is not { } plant || plant.id != plantId ||
            !plant.isAlive() || !plant.hasStatus(Burning) || order.WorldScope?.Allows(AbilityId, tile) == false)
        {
            Report("芦火巨穗收束", landing, elapsed, direction, target: plantId, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (age == 0f)
            Report("芦火巨穗起枝", landing, elapsed, direction, target: plantId, kind: EffectEventKind.Active);
        grand.Bloom(landing, direction, age / BloomTime,
            appearance.At(elapsed, appearance.Seconds));
    }

    /// <summary>只接受实际占据此格、能燃烧且没有挂上燃烧状态的活植被。</summary>
    /// <param name="tile">当前实际落点格。</param>
    /// <param name="scope">本次世界作用许可。</param>
    internal static Building IgnitablePlant(WorldTile tile, ConstructionWorldScope scope)
    {
        if (tile?.building is not { asset: { is_vegetation: true, city_building: false } } plant ||
            IsWall(tile) || !plant.isAlive() || !plant.isBurnable() || plant.hasStatus(Burning) ||
            scope?.Allows(AbilityId, tile) == false) return null;
        return plant;
    }

    /// <summary>按实际人物尺寸得到出手位置，限制平地上火籽的离地高度。</summary>
    /// <param name="caster">实际施术人物。</param>
    /// <param name="centre">目标格的原版中心。</param>
    internal static Vector3 HandAt(Actor caster, Vector2 centre)
    {
        Vector2 offset = centre - caster.current_position;
        Vector2 aim = offset.normalized;
        if (aim == Vector2.zero) aim = caster.flip ? Vector2.right : Vector2.left;
        Vector3 hand = SpatialActorPose.Hand(caster, aim, Mathf.Min(.26f, .12f + offset.magnitude * .25f));
        hand.z = caster.position_height + Mathf.Clamp(hand.z - caster.position_height, .32f, .62f);
        return hand;
    }

    /// <summary>依据原版挡面属性识别铁墙等封闭格。</summary>
    /// <param name="tile">地图上取得的原版格。</param>
    private static bool IsWall(WorldTile tile) =>
        tile.Type.block || tile.Type.wall || tile.top_type is { wall: true } or { block: true };

    /// <summary>找贴地路线撞到的第一面墙，包含擦到的格边和格角。</summary>
    /// <param name="map">这次施放所属的世界。</param>
    /// <param name="from">本段实际起点。</param>
    /// <param name="to">本段预计终点。</param>
    /// <param name="fraction">从本段起点到挡面所占的比例。</param>
    internal static WorldTile FirstWall(MapBox map, Vector2 from, Vector2 to, out float fraction)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        var ray = new Ray(from, delta);
        Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
        WorldTile first = null;
        float nearest = length;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile == null || !IsWall(tile)) continue;

            var bounds = new Bounds(new Vector3(column + .5f, row + .5f), Vector3.one);
            float distance = 0f;
            if (!bounds.Contains(from) && !bounds.IntersectRay(ray, out distance) || distance > nearest) continue;
            first = tile;
            nearest = distance;
        }

        fraction = length > 0f ? nearest / length : 0f;
        return first;
    }

    /// <summary>火籽沿直线低飞，略向上拱后压到格心。</summary>
    /// <param name="progress">从出手到触地的进度。</param>
    private Vector3 FlightAt(float progress)
    {
        Vector3 point = Vector3.Lerp(launch, landing, progress);
        point.z += .48f * progress * (1f - progress);
        return point;
    }

    /// <summary>将火籽和前一拍的位置交给画层，尾屑跟着实际来路走。</summary>
    /// <param name="progress">从出手到触地的进度。</param>
    /// <param name="point">火籽当前真实位置。</param>
    private void DrawFlight(float progress, Vector3 point)
    {
        if (grand != null)
        {
            grand.Fly(point, direction, progress, appearance.At(progress * flightTime, appearance.Seconds));
            return;
        }
        Vector3 before = FlightAt(Mathf.Max(0f, progress - .045f));
        Vector3 after = FlightAt(Mathf.Min(1f, progress + .045f));
        Vector3 wake = FlightAt(Mathf.Max(0f, progress - .11f));
        drawing.Fly(point, after - before, wake, progress, direction);
    }
}
