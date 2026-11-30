using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从施术者身侧送出一枚火星，到达点选格心后尝试一次原版点火。</summary>
/// <param name="order">正式世界点选给出的目标和许可。</param>
/// <param name="carryEmber">首格冒火后，是否再向来向前方的一格送出一枚余星。</param>
/// <param name="appearance">巨相的大小和成形时间。</param>
internal sealed partial class KindleSparkCast(ActiveAbilityTarget order, bool carryEmber = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.KindleSpark", "element_root/fire",
        3f, Range, 0f, target => new KindleSparkCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanIgnite(caster, target),
        Pattern = new("#f3a454")
        {
            DistinctTiles = true, Release = 0f, Scale = true,
            VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, target, part, shape, _) => new KindleSparkCast(target, part.Slot.Scale >= 2f, shape),
        },
    };

    /// <summary>点选编号和最远点选距离，距离以地块为单位。</summary>
    internal const string AbilityId = "basic.kindle_spark";
    internal const float Range = 6f;

    /// <summary>实际点着后，地面高光和余烬最多保留的世界秒数。</summary>
    internal const float IgnitionDuration = .36f;
    /// <summary>首格亮起多久后，才从火苗里跳出余星。</summary>
    private const float EmberDelay = .20f;
    /// <summary>供巨相画法读取本次施放的大小和成形时间。</summary>
    private readonly SpellAppearance giantAppearance = appearance;

    /// <summary>固定的目标格、格心、出发位置和来向，火星离手后沿同一路径飞行。</summary>
    private Vector2Int cell;
    private Vector2 centre, direction;
    private Vector3 start;

    /// <summary>飞到格心所需的时间，以及实际结算时点。负值表示尚未落地。</summary>
    private float flightTime;
    private float landedAt = -1f;
    /// <summary>首格仍有火才能把余星送到相邻格。预留格必须仍在原术射程内。</summary>
    private Vector2Int? firstFire, nextCell;
    /// <summary>余星从首格离开的世界秒数。</summary>
    private float emberReleasedAt;

    /// <summary>火星离手后自行走完，所属世界的变更仍由共用入口处理。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>供点选入口在支付前检查距离、目标材质、已有火和任务许可。</summary>
    /// <param name="caster">准备施放的原版人物。</param>
    /// <param name="target">这次世界点选及其许可。</param>
    internal static bool CanIgnite(Actor caster, in ActiveAbilityTarget target)
    {
        if (caster?.data == null || !caster.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return false;

        Vector2 point = target.Position;
        if (!((point - caster.current_position).sqrMagnitude <= Range * Range)) return false;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanReceiveSpark(tile, target.WorldScope);
    }

    /// <summary>只选可燃地表，避开原版点火时会直接引爆、放烟花或点着建筑的格子。</summary>
    /// <param name="tile">当前实际落点的地块。</param>
    /// <param name="scope">这次世界作用的任务许可。</param>
    internal static bool CanReceiveSpark(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { burnable: true, liquid: false, explodable: false } surface &&
        !surface.IsType("fireworks") && tile.building?.isBurnable() != true &&
        !tile.isOnFire() && scope?.Allows(AbilityId, tile) != false;

    /// <summary>锁定目标格心，从人物身侧送出带高度的火星。</summary>
    /// <param name="input">共用施放入口确认的点选位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        cell = new Vector2Int(Mathf.FloorToInt(input.Target.x), Mathf.FloorToInt(input.Target.y));
        centre = new Vector2(cell.x + .5f, cell.y + .5f);
        Vector3 foot = SpatialActorPose.Foot(Source);
        Vector2 offset = centre - (Vector2)foot;
        direction = offset.normalized;
        if (direction == Vector2.zero) direction = Source.flip ? Vector2.right : Vector2.left;
        start = foot + (Vector3)(direction * .26f);
        start.z += Mathf.Clamp(SpatialActorPose.Height(Source) * .56f, .25f, .85f);
        flightTime = .20f + .024f * Mathf.Min(Range, offset.magnitude);
        if (Giant) flightTime += .45f;
        if (carryEmber)
        {
            Vector2Int step = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
                ? new Vector2Int(direction.x >= 0f ? 1 : -1, 0)
                : new Vector2Int(0, direction.y >= 0f ? 1 : -1);
            if ((centre + (Vector2)step - (Vector2)foot).sqrMagnitude <= Range * Range)
                nextCell = cell + step;
        }

        air = Own(new PixelWorldCanvas(Root, "引火 · 火星", RenderSortingLayerNames.EffectsTop_5, 1,
            FlightCanvasSize, FlightCanvasSize, Density));
        DrawFlight(0f);
        Report("引火出星", start, 0f, direction, kind: EffectEventKind.Released, height: start.z);
    }

    /// <summary>推进飞行、落地结算和已点着地块的短暂高光。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (landedAt < 0f)
        {
            float flightAge = elapsed - emberReleasedAt;
            if (order.WorldScope?.IsValid() == false)
            {
                Vector3 point = FlightAt(Mathf.Clamp01(flightAge / flightTime));
                Report("引火中断", point, elapsed, direction, kind: EffectEventKind.Interrupted, height: point.z);
                Cancel();
                return;
            }
            if (flightAge < flightTime)
            {
                DrawFlight(flightAge / flightTime);
                return;
            }

            landedAt = elapsed;
            Report("引火触地", centre, elapsed, direction, kind: EffectEventKind.Contact);
            WorldTile tile = Map.GetTile(cell.x, cell.y);
            if ((firstFire is { } origin && Map.GetTile(origin.x, origin.y)?.isOnFire() != true) ||
                !CanReceiveSpark(tile, order.WorldScope) || !tile.startFire(pForce: false) || !tile.isOnFire())
            {
                Report("引火未点着", centre, elapsed, direction, strength: 0f);
                Finish(elapsed);
                return;
            }

            Report("引火地块点着", centre, elapsed, direction, kind: EffectEventKind.WorldResult, strength: 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, amount: 1f);
            if (firstFire.HasValue)
                Report("引火余星点着", centre, elapsed, direction, kind: EffectEventKind.WorldResult, strength: 1f);
            ground ??= Own(new PixelWorldCanvas(Root, "引火 · 贴地亮斑", RenderSortingLayerNames.Objects_4, -95,
                GroundCanvasSize, GroundCanvasSize, Density));
            ground.Place(centre, false);
            air.Place(centre, false);
        }

        float age = elapsed - landedAt;
        if (Map.GetTile(cell.x, cell.y)?.isOnFire() != true) Finish(elapsed);
        else if (nextCell is { } following && age >= EmberDelay)
        {
            nextCell = null;
            if (order.WorldScope?.IsValid() != false &&
                CanReceiveSpark(Map.GetTile(following.x, following.y), order.WorldScope))
                ReleaseEmber(following, elapsed);
            else if (age >= GlowDuration) Finish(elapsed);
            else DrawIgnition(age);
        }
        else if (age >= GlowDuration) Finish(elapsed);
        else DrawIgnition(age);
    }

    /// <summary>从真实燃烧的格心发出余星，沿用原来火星的运动和落地检查。</summary>
    /// <param name="following">余星尝试点着的相邻格。</param>
    /// <param name="elapsed">本次离开首格的世界秒数。</param>
    private void ReleaseEmber(Vector2Int following, float elapsed)
    {
        firstFire = cell;
        start = new Vector3(centre.x, centre.y, .38f);
        direction = (Vector2)(following - cell);
        centre += direction;
        cell = following;
        emberReleasedAt = elapsed;
        flightTime = .18f;
        landedAt = -1f;
        ground.Clear();
        ground.Publish();
        DrawFlight(0f);
        Report("引火余星跳出", start, elapsed, direction, kind: EffectEventKind.Released, height: start.z);
    }

    /// <summary>用同一条轨迹取得火星和尾屑的地面位置及离地高度。</summary>
    /// <param name="progress">从离手到落地的进度。</param>
    private Vector3 FlightAt(float progress)
    {
        float travel = progress * (.62f + .38f * progress);
        Vector3 point = Vector3.LerpUnclamped(start, centre, travel);
        point.z = start.z * (1f - progress) + (Giant ? 11f : 2.5f) * progress * (1f - progress);
        return point;
    }

    /// <summary>记录结束，归还画层，地块的火继续交给原版更新。</summary>
    /// <param name="elapsed">从出手到结束的世界秒数。</param>
    private void Finish(float elapsed)
    {
        Report("引火结束", centre, elapsed, direction, kind: EffectEventKind.Completed);
        Complete();
    }
}
