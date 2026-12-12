using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>固定沫汐的水源和直线，用原版地格截出过岸与停浪的位置。</summary>
/// <param name="map">出手时的原版地图。</param>
/// <param name="scope">本次施放的地块许可。</param>
/// <param name="source">取水的实际位置。</param>
/// <param name="aim">玩家点选的岸上位置。</param>
internal sealed class FoamTidePath(MapBox map, ConstructionWorldScope scope, Vector2 source, Vector2 aim,
    Core.SubWorlds.Runtime.SubWorldCombat local = null)
{
    /// <summary>取水距离上限、入岸后最远推进量和接地高度上限，均按地格计。</summary>
    private const float SourceReach = 1.25f, FootLimit = .045f;
    internal const float ShoreReach = .84f;

    /// <summary>从实际水源量起的方向、横向及最远距离。</summary>
    internal readonly Vector2 Origin = source, Forward = (aim - source).normalized;
    internal readonly float Reach = Mathf.Min(Vector2.Distance(source, aim), FoamTideCast.Range);

    /// <summary>影响浪头的原版地表类别。</summary>
    internal enum Surface { Shallow, Dry, Deep, Wall, Boundary }

    /// <summary>实际挡面在本段的比例、表面点、回退方向及类型。</summary>
    /// <param name="at">接触占本段的比例。</param>
    /// <param name="point">表面上的实际接触点。</param>
    /// <param name="away">表面朝外的方向。</param>
    /// <param name="surface">阻挡的地表类别。</param>
    internal readonly struct Stop(float at, Vector2 point, Vector2 away, Surface surface)
    {
        /// <summary>接触占本段的比例。</summary>
        internal readonly float At = at;
        /// <summary>表面上的实际接触点和朝外方向。</summary>
        internal readonly Vector2 Point = point, Away = away;
        /// <summary>阻挡的地表类别。</summary>
        internal readonly Surface Surface = surface;
    }

    /// <summary>在施术者附近找最近的原版浅水内点，给成形的浪身留出水面。</summary>
    /// <param name="map">当前原版地图。</param>
    /// <param name="foot">施术者脚下的平面点。</param>
    /// <param name="aim">用来确定浪头来向的近岸干地。</param>
    /// <param name="scope">可选的地块许可。</param>
    internal static FoamTidePath Find(MapBox map, Vector2 foot, Vector2 aim, ConstructionWorldScope scope)
    {
        if (Read(map.GetTile(Mathf.FloorToInt(aim.x), Mathf.FloorToInt(aim.y)), scope) != Surface.Dry)
            return null;

        float nearest = SourceReach * SourceReach;
        Vector2 origin = default;
        bool found = false;
        Vector2 reach = Vector2.one * SourceReach;
        foreach (Vector2Int cell in Cells(foot - reach, foot + reach))
        {
            if (Read(map.GetTile(cell.x, cell.y), scope) != Surface.Shallow) continue;
            Vector2 point = new(Mathf.Clamp(foot.x, cell.x + .27f, cell.x + .73f),
                Mathf.Clamp(foot.y, cell.y + .27f, cell.y + .73f));
            float distance = (point - foot).sqrMagnitude;
            if (distance > nearest || found && distance == nearest) continue;
            found = true;
            nearest = distance;
            origin = point;
        }

        return found ? new FoamTidePath(map, scope, origin, aim) : null;
    }

    /// <summary>横向垂直于固定的来向。</summary>
    internal Vector2 Side => new(-Forward.y, Forward.x);

    /// <summary>从空岗、墙和液体中区分可接触的干岸与可用的原版浅水。</summary>
    /// <param name="tile">原版地格。</param>
    /// <param name="scope">可选的地块许可。</param>
    private static Surface Read(WorldTile tile, ConstructionWorldScope scope)
    {
        if (tile == null || scope?.Allows(FoamTideCast.AbilityId, tile) == false) return Surface.Boundary;
        if (tile.Type is { wall: true } or { block: true } or { mountains: true } ||
            tile.top_type is { wall: true } or { block: true }) return Surface.Wall;
        if (tile.Type.liquid)
            return tile.main_type == TileLibrary.shallow_waters && !tile.Type.lava ? Surface.Shallow : Surface.Deep;
        return tile.Type is { ground: true, lava: false } ? Surface.Dry : Surface.Boundary;
    }

    /// <summary>沿固定来向读取浪头最前缘。</summary>
    /// <param name="distance">离出水点的平面距离。</param>
    internal Vector2 At(float distance) => Origin + Forward * distance;

    /// <summary>绘制时也只在浅水或干岸上铺低处的水色。</summary>
    /// <param name="point">画面对应的实际脚下地面点。</param>
    /// <param name="inWater">浪头此时是否还没过岸。</param>
    internal bool CanDraw(Vector2 point, bool inWater)
    {
        if (local != null) return local.Wet(Vector2Int.FloorToInt(point)) == inWater;
        Surface surface = Read(map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), scope);
        return surface == Surface.Shallow || !inWater && surface == Surface.Dry;
    }

    private Surface AtCell(Vector2Int cell)
    {
        if (local == null) return Read(map.GetTile(cell.x, cell.y), scope);
        if (local.Wall(cell)) return Surface.Wall;
        return local.Wet(cell) ? Surface.Shallow : Surface.Dry;
    }

    /// <summary>入岸前找第一段干地，入岸后找离开这段干地的位置。只擦过格角时仍保持原阶段。</summary>
    /// <param name="from">本段前缘起点的距离。</param>
    /// <param name="to">本段前缘末点的距离。</param>
    /// <param name="leaving">是否已经上岸。</param>
    internal float FirstChange(float from, float to, bool leaving)
    {
        Vector2 start = At(from), end = At(to);
        float nearest = float.PositiveInfinity;
        foreach (Vector2Int cell in Cells(start, end))
        {
            bool dry = AtCell(cell) == Surface.Dry;
            if (dry == leaving || !CellWindow(start, end, cell, out float enter, out float exit) ||
                (exit - enter) * (to - from) <= .00001f || enter >= nearest) continue;
            nearest = enter;
        }
        return nearest;
    }

    /// <summary>以实际浪头的宽度找先碰到的墙、深水、边界或已经立起的挡面。</summary>
    /// <param name="from">本段起点的距离。</param>
    /// <param name="to">本段末点的距离。</param>
    /// <param name="onShore">浪头是否已压到岸上。</param>
    /// <param name="kingdom">用于查敌方挡面的施术阵营。</param>
    /// <param name="actor">施术者编号。</param>
    internal Stop FirstBlock(float from, float to, bool onShore, Kingdom kingdom, long actor)
    {
        AbilityCapsule first = Crest(from, onShore), last = Crest(to, onShore);
        Bounds bounds = AbilityContactIndex.Swept(first, last);
        Stop nearest = new(float.PositiveInfinity, default, default, Surface.Boundary);
        foreach (Vector2Int cell in Cells((Vector2)bounds.min - Vector2.one * .0001f, bounds.max))
        {
            Surface surface = AtCell(cell);
            if (surface is Surface.Shallow or Surface.Dry) continue;

            Vector3 centre = new(cell.x + .5f, cell.y + .5f, 0f);
            var box = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.FindWithin(first, last, box, box, 0f, 1f, nearest.At, out float at,
                    out _, out _)) continue;

            AbilityBoxContact.Distance(first, last, box, box, at, out Vector3 crest, out Vector3 point);
            Vector2 away = ((Vector2)(crest - point)).normalized;
            nearest = new Stop(at, point, away == Vector2.zero ? -Forward : away, surface);
        }

        if (local == null && ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, actor,
                out float barrierAt, out Vector3 barrierPoint) && barrierAt < nearest.At)
        {
            AbilityCapsule crest = first.At(last, barrierAt);
            AbilityPairSweep.Closest(crest.A, crest.B, barrierPoint, barrierPoint, out Vector3 axis, out _);
            Vector2 away = ((Vector2)(axis - barrierPoint)).normalized;
            return new Stop(barrierAt, barrierPoint, away == Vector2.zero ? -Forward : away, Surface.Wall);
        }
        return nearest;
    }

    /// <summary>取本段里最早在干地、接地且真正碰上压扁浪头的足点。</summary>
    /// <param name="oldFoot">上一拍取得的脚点与高度。</param>
    /// <param name="newFoot">当前拍取得的脚点与高度。</param>
    /// <param name="from">浪沿本段起点的距离。</param>
    /// <param name="to">浪沿本段末点的距离。</param>
    /// <param name="limit">仍可接受的最晚时点。</param>
    /// <param name="at">实际触点在本段的比例。</param>
    internal bool TryFoot(Vector3 oldFoot, Vector3 newFoot, float from, float to, float limit, out float at)
    {
        at = float.PositiveInfinity;
        AbilityCapsule first = Crest(from, true), last = Crest(to, true);
        Bounds swept = AbilityContactIndex.Swept(first, last);
        var start = new AbilityCapsule(0, oldFoot, oldFoot, 0f, null);
        var end = new AbilityCapsule(0, newFoot, newFoot, 0f, null);
        if (!swept.Intersects(AbilityContactIndex.Swept(start, end))) return false;

        foreach (Vector2Int cell in Cells(oldFoot, newFoot))
        {
            if (AtCell(cell) != Surface.Dry ||
                !CellWindow(oldFoot, newFoot, cell, out float enter, out float leave)) continue;
            leave = Mathf.Min(leave, limit, at);
            if (!Clip(oldFoot.z, newFoot.z - oldFoot.z, 0f, FootLimit, ref enter, ref leave)) continue;

            if (!AbilityPairSweep.Find(first.At(last, enter), first.At(last, leave),
                    start.At(end, enter), start.At(end, leave), out float touch, out _, out _)) continue;
            at = Mathf.Lerp(enter, leave, touch);
        }
        return at <= limit;
    }

    /// <summary>水上较厚，上岸后压薄并沿岸摊开，最前端始终是实际前缘。</summary>
    /// <param name="distance">当前浪头前缘的行程。</param>
    /// <param name="onShore">是否已经触岸。</param>
    private AbilityCapsule Crest(float distance, bool onShore)
    {
        float radius = onShore ? .12f : .18f;
        float span = onShore ? .43f : .29f;
        Vector2 centre = At(distance - radius), wings = Side * span;
        return new AbilityCapsule(0, centre - wings, centre + wings, radius, null);
    }

    /// <summary>枚举包住线段或浪头的原版地格。</summary>
    /// <param name="first">外接区域的一个角。</param>
    /// <param name="last">外接区域的另一个角。</param>
    private static IEnumerable<Vector2Int> Cells(Vector2 first, Vector2 last)
    {
        int right = Mathf.FloorToInt(Mathf.Max(first.x, last.x)), top = Mathf.FloorToInt(Mathf.Max(first.y, last.y));
        for (int row = Mathf.FloorToInt(Mathf.Min(first.y, last.y)); row <= top; row++)
        for (int column = Mathf.FloorToInt(Mathf.Min(first.x, last.x)); column <= right; column++)
            yield return new Vector2Int(column, row);
    }

    /// <summary>求线段在一个地格内经过的时间区间。</summary>
    /// <param name="start">线段起点。</param>
    /// <param name="end">线段终点。</param>
    /// <param name="cell">要检查的原版地格坐标。</param>
    /// <param name="enter">进入比例。</param>
    /// <param name="leave">离开比例。</param>
    private static bool CellWindow(Vector2 start, Vector2 end, Vector2Int cell, out float enter, out float leave)
    {
        enter = 0f;
        leave = 1f;
        return Clip(start.x, end.x - start.x, cell.x, cell.x + 1, ref enter, ref leave) &&
            Clip(start.y, end.y - start.y, cell.y, cell.y + 1, ref enter, ref leave);
    }

    /// <summary>把已有时段裁进匀速变化量的上下限。</summary>
    /// <param name="start">初值。</param>
    /// <param name="delta">整段变化量。</param>
    /// <param name="low">允许的下限。</param>
    /// <param name="high">允许的上限。</param>
    /// <param name="enter">已有的最早时点。</param>
    /// <param name="leave">已有的最晚时点。</param>
    private static bool Clip(float start, float delta, float low, float high, ref float enter, ref float leave)
    {
        if (enter > leave) return false;
        if (delta == 0f) return start >= low && start < high;
        float first = (low - start) / delta, last = (high - start) / delta;
        enter = Mathf.Max(enter, Mathf.Min(first, last));
        leave = Mathf.Min(leave, Mathf.Max(first, last));
        return enter <= leave;
    }
}
