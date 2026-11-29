using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Lightning;

/// <summary>沿四邻的真实浅水逐圈传播，接地时重新读取水道。</summary>
internal sealed class LightningWater
{
    internal const float Delay = .16f, Interval = .045f;
    internal const int Steps = 7;
    private static readonly Vector2Int[] Neighbours =
        [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly MapBox map;
    private readonly ConstructionWorldScope scope;
    private readonly int steps;
    private readonly Vector2Int seed;
    private readonly HashSet<Vector2Int> planned = new(), passed = new();
    private List<Vector2Int> front = new(), following = new();
    private int step;

    /// <summary>预先显示的格子及每次推进后已实际带电的格子。</summary>
    internal readonly List<(Vector2Int Cell, int Step)> Preview = new(), Visible = new();
    internal int Reach => steps;
    internal int VisibleStep => step - 1;
    internal bool Advancing { get; private set; }
    internal bool Done => step > steps || Advancing && front.Count == 0;
    internal float NextAge => Delay + step * Interval;

    internal LightningWater(MapBox map, Vector2 centre, ConstructionWorldScope scope, int steps = Steps)
    {
        this.map = map;
        this.scope = scope;
        this.steps = steps;
        seed = CellOf(centre);
        ReadRoute();
    }

    /// <summary>先读当下水道的连通关系，每圈抵达时再检查格子。</summary>
    private void ReadRoute()
    {
        planned.Clear();
        Preview.Clear();
        if (!Permitted(seed)) return;
        planned.Add(seed);
        Preview.Add((seed, 0));
        for (int i = 0; i < Preview.Count; i++)
        {
            var part = Preview[i];
            if (part.Step >= steps) break;
            foreach (Vector2Int offset in Neighbours)
            {
                Vector2Int next = part.Cell + offset;
                if (Permitted(next) && planned.Add(next)) Preview.Add((next, part.Step + 1));
            }
        }
    }

    /// <summary>开始时重新确认最先接地的一格，此后每一步都检查水路是否连通。</summary>
    internal void Start()
    {
        ReadRoute();
        if (Preview.Count == 0) return;
        front.Add(seed);
        passed.Add(seed);
        Advancing = true;
    }

    /// <summary>推进一圈，并返回这一拍真正带电的格子。</summary>
    /// <param name="reached">调用方用于本拍选人的格子列表。</param>
    internal void Advance(HashSet<Vector2Int> reached)
    {
        following.Clear();
        foreach (Vector2Int cell in front)
        {
            if (!Permitted(cell)) continue;
            Visible.Add((cell, step));
            reached.Add(cell);
            if (step >= steps) continue;
            foreach (Vector2Int offset in Neighbours)
            {
                Vector2Int next = cell + offset;
                if (planned.Contains(next) && Permitted(next) && passed.Add(next)) following.Add(next);
            }
        }
        (front, following) = (following, front);
        step++;
    }

    private bool Permitted(Vector2Int cell)
    {
        WorldTile tile = map.GetTileSimple(cell.x, cell.y);
        return (IsShallow(tile) || tile?.Type is { ground: true, block: false, lava: false } &&
                   tile.top_type?.wall != true && !tile.isTemporaryFrozen() && WorldMaterialService.HasGroundSpellWater(cell)) &&
               scope?.Allows("lightning.conduct", tile) != false;
    }

    internal static Vector2Int CellOf(Vector2 point) => new(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    internal static bool IsShallow(WorldTile tile) => tile != null && tile.Type.liquid && !tile.isTemporaryFrozen() &&
        (tile.main_type == TileLibrary.shallow_waters || tile.main_type == TileLibrary.pit_shallow_waters);
}
