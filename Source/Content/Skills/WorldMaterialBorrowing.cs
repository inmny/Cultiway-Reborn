using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class WorldMaterialService
{
    /// <summary>借势和落地传热使用同一块近地范围，略收边以免把相邻格的边界也算进来。</summary>
    /// <param name="cell">原版地格坐标。</param>
    internal static AbilityCapsule GroundProbe(Vector2Int cell)
    {
        Vector3 centre = new(cell.x + .5f, cell.y + .5f, 0f);
        return new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.499f, .499f, .25f));
    }

    /// <summary>复用世界空间索引，只核对触及本格的材料。回收中、已耗尽和空心处都不可借。</summary>
    /// <param name="cell">原版地格坐标。</param>
    /// <param name="matter">实际材料编号，燃烧中的材料也可提供火。</param>
    /// <param name="state">需要区分的物态，留空时接受该材料的所有物态。</param>
    /// <param name="minimumDepth">导电所需的最低水深，其他材料只需有实际厚度。</param>
    internal static bool HasGroundMatter(Vector2Int cell, string matter, string state = null, float minimumDepth = 0f)
    {
        if (instance == null || rows.Count == 0) return false;
        instance.RebuildIndex();
        var probe = GroundProbe(cell);
        instance.index.Query(new Bounds(probe.A, probe.HalfExtents * 2f), instance.nearby);
        foreach (int index in instance.nearby)
        {
            var row = instance.indexed[index];
            var body = row.Material;
            if (row.Finished || row.Recovering || body.Volume <= 0 ||
                body.Matter.Id != matter && !(matter == "fire" && body.Burning.Lit) ||
                state != null && body.Matter.State != state) continue;

            // 水层和定形层直接定位格心所在的柱，不遍历整张水网。
            if (body.Flow != null)
            {
                if (instance.CoversGround(row, probe.A, minimumDepth)) return true;
                continue;
            }
            if (minimumDepth > 0f) continue;
            foreach (var shape in body.Shapes)
                if (AbilityPairSweep.Find(probe, probe, shape, shape, out _, out _, out _)) return true;
        }
        return false;
    }

    /// <summary>同格多来源按共同厚度和真实基底判断，不借相邻格的水或悬空层。</summary>
    /// <param name="row">空间索引命中的材料。</param>
    /// <param name="centre">地格中心。</param>
    /// <param name="minimumDepth">需要参与导电时的最低水深。</param>
    private bool CoversGround(WorldMaterialRecord row, Vector3 centre, float minimumDepth)
    {
        var flow = row.Material.Flow;
        int x = Mathf.FloorToInt((centre.x - flow.Origin.x) / flow.Cell);
        int y = Mathf.FloorToInt((centre.y - flow.Origin.y) / flow.Cell);
        int side = flow.Settings.Cells;
        if (x < 0 || y < 0 || x >= side || y >= side) return false;
        int i = y * side + x;
        float depth = flow.Water[i].x, bottom = flow.Ground[i];
        if (row.WorldGrid) depth = waterColumns[WaterKey(row)][i];
        else if (solidColumns.TryGetValue(row.Id, out var solid))
        {
            depth = solid.Height[i];
            bottom = solid.Ground[i];
        }
        return depth >= Mathf.Max(minimumDepth, flow.Cell * AbilityFlow.DryFraction) &&
               bottom <= .25f && bottom + depth >= -.25f;
    }
}
