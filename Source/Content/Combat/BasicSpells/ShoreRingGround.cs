using System.Collections.Generic;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>水环压落时，各方向只走到第一个真实挡格。</summary>
internal sealed class ShoreRingGround
{
    /// <summary>点选中心及范围内的挡格。水压落后沿这一版边界外翻。</summary>
    private readonly Vector2 centre;
    /// <summary>这道潮的真实外沿。</summary>
    private readonly float radius;
    private readonly List<(Vector2Int Cell, bool Iron)> cells = new();

    /// <summary>能被浪头触及的铁墙正面，挡住的后排不会再出水花。</summary>
    internal readonly List<Vector2> IronFaces = new();

    /// <summary>把水浪的实际挡格换成以潮眼为心的矩形。</summary>
    internal void AddBlockerBounds(List<Vector2> result)
    {
        foreach (var block in cells)
        {
            Vector2 lower = (Vector2)block.Cell - centre;
            result.Add(lower);
            result.Add(lower + Vector2.one);
        }
    }

    /// <summary>为点选处的水环读取原版地图。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="centre">实际点选中心。</param>
    /// <param name="order">本次允许走过的地块。</param>
    /// <param name="radius">实际可以走到的最远距离。</param>
    internal ShoreRingGround(MapBox map, Vector2 centre, in ActiveAbilityTarget order, float radius)
    {
        this.centre = centre;
        this.radius = radius;
        Read(map, order);
    }

    /// <summary>刷新范围内的挡格，只有变化时才重建各铁墙的触点。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="order">本次允许走过的地块。</param>
    internal bool Read(MapBox map, in ActiveAbilityTarget order)
    {
        var next = new List<(Vector2Int, bool)>();
        for (int row = Mathf.FloorToInt(centre.y - radius); row <= Mathf.FloorToInt(centre.y + radius); row++)
        for (int column = Mathf.FloorToInt(centre.x - radius); column <= Mathf.FloorToInt(centre.x + radius); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (!Allows(tile, order))
                next.Add((new Vector2Int(column, row), tile?.top_type == TopTileLibrary.wall_iron));
        }

        bool changed = next.Count != cells.Count;
        for (int index = 0; !changed && index < next.Count; index++)
            changed = next[index] != cells[index];
        if (!changed) return false;

        cells.Clear();
        cells.AddRange(next);
        IronFaces.Clear();
        foreach (var block in cells)
        {
            if (!block.Iron) continue;
            Vector2 point = new(Mathf.Clamp(centre.x, block.Cell.x, block.Cell.x + 1f),
                Mathf.Clamp(centre.y, block.Cell.y, block.Cell.y + 1f));
            Vector2 offset = point - centre;
            float distance = offset.magnitude;
            if (distance > ShoreRingCast.DryRadius && distance <= radius &&
                distance <= Limit(offset / distance) + .001f)
                IronFaces.Add(point);
        }
        return true;
    }

    /// <summary>按目标实际方向检查干点、外沿与第一处实地遮挡。</summary>
    /// <param name="point">像素、水花或真实脚点的地面位置。</param>
    internal bool Reaches(Vector2 point)
    {
        Vector2 offset = point - centre;
        float distance = offset.magnitude;
        return distance >= ShoreRingCast.DryRadius && distance <= radius &&
               distance < Limit(offset / distance);
    }

    /// <summary>复用射线与地格求交，读沿指定方向的第一个挡点。</summary>
    /// <param name="axis">从点选中心出发的地面单位向量。</param>
    internal float Limit(Vector2 axis)
    {
        float first = float.PositiveInfinity;
        var ray = new AbilityCapsule(0, centre, centre + axis * radius, 0f, null);
        foreach (var block in cells)
        {
            Vector3 middle = new(block.Cell.x + .5f, block.Cell.y + .5f, 0f);
            var box = new AbilityCapsule(0, middle, middle, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.RayEntry(ray, box, out float reach, out _, out _))
                first = Mathf.Min(first, reach);
        }
        return first;
    }

    /// <summary>点选和脚点都从原版地图读取开放的实地。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="point">实际地面位置。</param>
    /// <param name="order">本次地块许可。</param>
    internal static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget order) =>
        Allows(map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), order);

    /// <summary>铁墙、封闭地块和地图外挡水。许可只用于约束本次施放。</summary>
    /// <param name="tile">点选或水路经过的地块。</param>
    /// <param name="order">本次地块许可。</param>
    private static bool Allows(WorldTile tile, in ActiveAbilityTarget order) =>
        tile?.main_type is { ground: true, liquid: false, block: false, wall: false, mountains: false } &&
        tile.Type is { ground: true, liquid: false, block: false, wall: false } &&
        tile.top_type is not ({ block: true } or { wall: true }) &&
        order.WorldScope?.Allows(ShoreRingCast.AbilityId, tile) != false;
}
