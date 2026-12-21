namespace Cultiway.Core.Pathfinding;

/// <summary>由人物能力和本次授权生成，供搜索、共享路径与临近落脚时复查。</summary>
internal readonly struct PathAccess
{
    private readonly bool boat, fly, blocks, lava, strict, water, immune;

    internal PathAccess(PathTraversalProfile profile, bool walkOnBlocks, bool walkOnLava,
        bool preferWater, bool hardTerrain)
    {
        boat = profile.IsBoat;
        fly = profile.IsFlying;
        strict = hardTerrain;
        blocks = !strict && (walkOnBlocks || profile.IgnoresBlocks || fly);
        immune = profile.IsFireImmune;
        lava = walkOnLava || immune || fly;
        water = preferWater || profile.IsWaterCreature || fly;
    }

    /// <summary>有风险但可走的地形留给代价搜索。起点不参与检查，允许离开险地。</summary>
    internal bool Allows(PathTileSnapshot tile, bool safe = false)
    {
        if (!tile.Exists || !tile.HasType) return false;
        if ((tile.Flags & PathTileFlags.AirOnly) != 0) return fly;
        if (tile.Block && (!blocks || safe && !fly)) return false;
        if (boat) return (tile.Flags & PathTileFlags.Navigable) != 0 && !tile.Lava && !tile.Block;
        if (tile.Lava && !lava) return false;
        if (!safe && !strict) return true;
        return (!tile.IsOnFire || immune) && !tile.DamageUnits && (!tile.Liquid || water);
    }

    /// <summary>相邻格之间斜行要求两侧都能通过。</summary>
    internal bool AllowsStep(PathNavigationGrid grid, int from, int to, bool safe = false)
    {
        if (!grid.TryGetTile(to, out var end) || !Allows(end, safe)) return false;
        int x = grid.XOf(from), y = grid.YOf(from);
        int dx = grid.XOf(to) - x, dy = grid.YOf(to) - y;
        if (dx < -1 || dx > 1 || dy < -1 || dy > 1 || dx == 0 && dy == 0) return false;
        return dx == 0 || dy == 0 || grid.TryGetTile(from + dx, out var a) && Allows(a, safe) &&
            grid.TryGetTile(to - dx, out var b) && Allows(b, safe);
    }
}
