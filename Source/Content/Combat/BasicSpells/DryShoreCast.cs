using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从锁定的沙岸送热入水，接触时只翻起点选的一格裸沙。</summary>
/// <param name="order">点选位置与本次世界许可。</param>
/// <param name="tile">受理时锁定的原版浅水格。</param>
/// <param name="shore">两片热根共用的原版四邻沙岸。</param>
/// <param name="appearance">巨相的可见尺度和生长时间。</param>
internal sealed class DryShoreCast(ActiveAbilityTarget order, WorldTile tile, WorldTile shore,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DryShore", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#edab68")
        {
            DistinctTiles = true,
            Sequential = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, look, _) =>
                TryFindShore(input.Source, target, out WorldTile water, out WorldTile sand, part.Slot.Primary)
                    ? new DryShoreCast(target, water, sand, look)
                    : null,
        },
    };

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.dry_shore";

    /// <summary>点选距离与实际灵力消耗。</summary>
    internal const float Range = 3.5f, Cost = 4f;

    /// <summary>蓄热、行进、水汽散去和空收的世界秒数。</summary>
    internal const float GatherTime = .17f, TravelTime = .33f, SteamTime = .64f;
    private const float EmptyTime = .13f;

    /// <summary>原版整身的朝向、入水方向，以及干湿交界和实际触点。</summary>
    private Vector2 facing, inward, edge, contact;

    /// <summary>热气离手的起点、最后画出的位置与来向。</summary>
    private Vector3 origin, visibleFront;
    private Vector2 visibleAlong;

    /// <summary>离手、最近推进和结算的时点。</summary>
    private float releasedAt = -1f, elapsedTime, resolvedAt = -1f;

    /// <summary>本次的贴地热根和离地水汽。</summary>
    private DryShoreDrawing drawing;

    /// <summary>大场面另有贴岸的热梳和折叠水汽层。</summary>
    private DryShoreGrandDrawing grand;

    /// <summary>原版升地成功后回读的格号、坐标和地表前后状态。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>用于实录核对的一次原版地块变化。</summary>
    /// <param name="cell">调用原版升地后回读的同一格。</param>
    /// <param name="before">碰水时的实际地表。</param>
    internal readonly struct TileReceipt(WorldTile cell, string before)
    {
        /// <summary>原版格号与坐标。</summary>
        public readonly int TileId = cell.tile_id;
        public readonly Vector2Int Cell = cell.pos;

        /// <summary>调用原版升地入口前后的实际地表。</summary>
        public readonly string Before = before;
        public readonly string After = cell.Type.id;
    }

    /// <summary>在支付前检查点选格、距离、许可和四邻沙岸。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次地面点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        TryFindShore(source, target, out _, out _);

    /// <summary>从正式入口锁定实际浅水格与沙岸。</summary>
    /// <param name="input">原版人物与本次施放输入。</param>
    /// <param name="target">点击的原版格与世界许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        TryFindShore(input.Source, target, out WorldTile water, out WorldTile sand)
            ? new DryShoreCast(target, water, sand)
            : null;

    /// <summary>在四邻里选离施术者最近的裸沙，以其边缘确定入水来向。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次地面点选。</param>
    /// <param name="water">合法时返回点选的浅水格。</param>
    /// <param name="sand">合法时返回锁定的干沙邻格。</param>
    /// <param name="fromBehind">主阵位只能从朝向施术者的邻格借岸。</param>
    internal static bool TryFindShore(Actor source, in ActiveAbilityTarget target, out WorldTile water, out WorldTile sand,
        bool fromBehind = false)
    {
        water = null;
        sand = null;
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || target.Object != null ||
            !WithinRange(source, target.Position)) return false;

        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        water = map.GetTile(cell.x, cell.y);
        if (!CanDry(map, water, target)) return false;

        if (fromBehind)
        {
            Vector2 towardSource = source.current_position - (Vector2)water.posV3;
            sand = Mathf.Abs(towardSource.x) >= Mathf.Abs(towardSource.y)
                ? map.GetTile(water.x + (towardSource.x < 0f ? -1 : 1), water.y)
                : map.GetTile(water.x, water.y + (towardSource.y < 0f ? -1 : 1));
            return IsBareSand(sand);
        }

        float nearest = float.PositiveInfinity;
        foreach (WorldTile neighbour in water.neighbours)
        {
            if (!IsBareSand(neighbour)) continue;
            float distance = ((Vector2)neighbour.posV3 - source.current_position).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            sand = neighbour;
        }
        return sand != null;
    }

    /// <summary>点选距离按人物当前脚位量到点击位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">原版点选位置。</param>
    private static bool WithinRange(Actor source, Vector2 point) =>
        (point - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>只认无覆盖、未冻、无建筑的原版裸沙。</summary>
    /// <param name="cell">检查的原版邻格。</param>
    internal static bool IsBareSand(WorldTile cell) =>
        cell != null && cell.main_type == TileLibrary.sand && cell.Type == TileLibrary.sand &&
        cell.top_type == null && cell.building == null && !cell.isFrozen() && !cell.isOnFire();

    /// <summary>查原版浅水和许可，再查原版即时单位位置。格子的单位名单原版每隔几帧才刷新。</summary>
    /// <param name="map">当前游戏世界。</param>
    /// <param name="water">实际要改变的唯一格。</param>
    /// <param name="target">本次世界许可。</param>
    private static bool CanDry(MapBox map, WorldTile water, in ActiveAbilityTarget target)
    {
        if (!GeneralSettings.EnableSkillSystems || water == null || water.main_type != TileLibrary.shallow_waters ||
            water.Type != TileLibrary.shallow_waters || water.top_type != null ||
            water.Type.increase_to != TileLibrary.sand || water.building != null || water.isFrozen() ||
            !MapAction.checkTileDamageGaiaCovenant(water, true) ||
            target.WorldScope?.IsValid() == false || target.WorldScope?.Allows(AbilityId, water) == false)
            return false;

        foreach (Actor unit in map.units.getSimpleList())
        {
            if (unit.isAlive() && (unit.current_tile == water || Vector2Int.FloorToInt(unit.current_position) == water.pos))
                return false;
        }
        return true;
    }

    /// <summary>固定干湿交界的地图坐标，在人物前方开始聚热。</summary>
    /// <param name="input">正式施放的输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        inward = (Vector2)(tile.pos - shore.pos);
        edge = (Vector2)tile.posV3 - inward * .5f;
        contact = edge + inward * .11f;
        Aim();
        visibleFront = origin;
        drawing = Own(new DryShoreDrawing(Root));
        if (appearance.Target > 1f) grand = Own(new DryShoreGrandDrawing(Root));
        Note("烘滩聚热", origin, 0f, EffectEventKind.Preparing);
    }

    /// <summary>先复查水面和沙岸，再送热气入水。结算后只推进水汽或空收。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        elapsedTime = elapsed;
        if (resolvedAt < 0f)
        {
            if (!WithinRange(Source, order.Position) || !IsBareSand(shore) || !CanDry(Map, tile, order))
            {
                Empty(elapsed);
            }
            else if (releasedAt < 0f)
            {
                Aim();
                visibleFront = origin;
                drawing.Gather(origin, facing, Mathf.Clamp01(elapsed / GatherTime));
                grand?.Heat(origin, facing, Look(elapsed), Mathf.Clamp01(elapsed / GatherTime), 0f);
                if (elapsed >= GatherTime)
                {
                    releasedAt = elapsed;
                    Note("烘滩送热", origin, elapsed, EffectEventKind.Released);
                }
                return;
            }
            else
            {
                float travel = Mathf.Clamp01((elapsed - releasedAt) / TravelTime);
                if (travel < 1f)
                {
                    Fly(travel);
                    return;
                }
                Dry(elapsed);
            }
        }

        float age = elapsed - resolvedAt;
        float steamTime = grand == null ? SteamTime : DryShoreGrandDrawing.SteamTime;
        if (age >= (Receipt.HasValue ? steamTime : EmptyTime))
        {
            Note("烘滩收尽", visibleFront, elapsed, EffectEventKind.Completed);
            Complete();
        }
        else if (Receipt.HasValue)
        {
            drawing.Steam(edge, inward, age);
            grand?.Steam(contact, inward, Look(elapsed), age);
        }
        else
        {
            drawing.Empty(visibleFront, visibleAlong, Mathf.Clamp01(age / EmptyTime));
            grand?.Heat(visibleFront, visibleAlong, Look(elapsed), 1f - Mathf.Clamp01(age / EmptyTime), 1f);
        }
    }

    /// <summary>按实际施放时间取画法尺度，地表结算仍只读锁定格。</summary>
    /// <param name="elapsed">正式受理后经过的世界秒数。</param>
    private float Look(float elapsed) => appearance.At(elapsed, appearance.Seconds);

    /// <summary>蓄热跟随整身，固定在人物身前的低位。</summary>
    private void Aim()
    {
        Vector2 foot = Source.current_position;
        facing = (edge - foot).normalized;
        if (facing == Vector2.zero) facing = inward;
        visibleAlong = facing;
        Vector2 palm = foot + facing * .25f;
        origin = new Vector3(palm.x, palm.y, .43f + Mathf.Max(0f, Source.position_height));
    }

    /// <summary>热气压低并转到锁定的岸边方向，前端到达水面前一直留在行进阶段。</summary>
    /// <param name="travel">从离手到触水的经过比例。</param>
    private void Fly(float travel)
    {
        Vector2 lead = edge - inward * .65f;
        Vector2 start = Vector2.Lerp(origin, lead, travel);
        Vector2 end = Vector2.Lerp(lead, contact, travel);
        Vector2 point = Vector2.Lerp(start, end, travel);
        visibleAlong = (end - start).normalized;
        if (visibleAlong == Vector2.zero) visibleAlong = inward;
        visibleFront = new Vector3(point.x, point.y, origin.z * (1f - travel) * (1f - travel));
        drawing.Flight(visibleFront, visibleAlong, travel);
        grand?.Heat(visibleFront, visibleAlong, Look(elapsedTime), 1f, travel);
    }

    /// <summary>让原版升地只走一次。在原格读到裸沙后才放出接触水汽。</summary>
    /// <param name="elapsed">真正接触水面的世界秒数。</param>
    private void Dry(float elapsed)
    {
        visibleFront = contact;
        Note("烘滩热根触水", visibleFront, elapsed, EffectEventKind.Contact);
        string before = tile.Type.id;
        MapAction.increaseTile(tile, true, "nothing");
        if (!IsBareSand(tile))
        {
            Empty(elapsed);
            return;
        }
        Receipt = new TileReceipt(tile, before);
        resolvedAt = elapsed;
        Note("烘滩浅水成沙", visibleFront, elapsed, EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, (Vector2)tile.pos + Actor.sprite_offset, inward, tile.tile_id, 1f);
    }

    /// <summary>在热气最后可见处收住空势。</summary>
    /// <param name="elapsed">发现失效时经过的世界秒数。</param>
    private void Empty(float elapsed)
    {
        resolvedAt = elapsed;
        Note("烘滩空收", visibleFront, elapsed, EffectEventKind.Recovering);
    }

    /// <summary>用原版整身收肩送热，原版脚位和地影继续照常绘制。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && resolvedAt < 0f && PaintSending(actor, renderer, facing, elapsedTime, releasedAt);
    }

    internal static bool PaintSending(Actor actor, SpriteRenderer renderer, Vector2 facing, float elapsed,
        float released = GatherTime)
    {
        if (elapsed < 0f || renderer.sprite == null) return false;
        float gather = Mathf.Clamp01(elapsed / GatherTime);
        float send = released < 0f ? 0f : Mathf.Clamp01((elapsed - released) / .23f);
        float lean = released < 0f || elapsed < released
            ? -.09f * Mathf.Sin(gather * Mathf.PI * .5f)
            : -.09f * (1f - send) + .22f * Mathf.Sin(send * Mathf.PI);
        if (send >= 1f) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, facing * lean,
            renderer.sprite.bounds.size.y * scale * .65f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip);
        return true;
    }

    /// <summary>交付事件时一起记录原版格号和实际高度。</summary>
    /// <param name="phase">事件名称。</param>
    /// <param name="point">事件发生的真实坐标。</param>
    /// <param name="elapsed">事件的施放时点。</param>
    /// <param name="kind">事件的类别。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind) =>
        Report(phase, point, elapsed, kind is EffectEventKind.Contact or EffectEventKind.WorldResult ? inward : facing,
            tile.tile_id, kind: kind, height: point.z);
}
