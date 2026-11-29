using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class WorldMaterialService
{
    private readonly HashSet<Vector2Int> groundSpellWater = new();

    /// <summary>城区法术读取已经确认的整格浅水，不把干隙或局部水滴接成水渠。</summary>
    internal static bool HasGroundSpellWater(Vector2Int cell) => instance.groundSpellWater.Contains(cell);

    /// <summary>从已确认的水柱取得原版地图上的完整水格。绘制与伤害可以安全读取同一份结果。</summary>
    private void RefreshGroundSpellWater()
    {
        groundSpellWater.Clear();
        if (rows.Count == 0) return;
        foreach (ConductingWater water in ConductingWater(Array.Empty<AbilityCapsule>(), 0f))
        {
            if (water.Depth < .045f || water.Bottom > .25f) continue;
            Rect footprint = water.Footprint(WorldCell);
            int right = Mathf.FloorToInt(footprint.xMax + .0001f);
            int top = Mathf.FloorToInt(footprint.yMax + .0001f);
            for (int y = Mathf.CeilToInt(footprint.yMin - .0001f); y < top; y++)
            for (int x = Mathf.CeilToInt(footprint.xMin - .0001f); x < right; x++)
                groundSpellWater.Add(new Vector2Int(x, y));
        }
    }

    /// <summary>以真实水量铺下定形浅水，接触余火只蒸散其中少量。原版地块仍可在退水后直接使用。</summary>
    internal static bool PlaceSpellWater(MapBox map, Vector2Int origin, IReadOnlyList<Vector2Int> wet, int side,
        long source, double time, long cast, string ability, out int quenched)
    {
        quenched = 0;
        if (wet.Count == 0 || rows.Count + reservedRows >= MaximumRecords ||
            cells + reservedCells + side * side > MaximumCells) return false;
        var settings = new CompiledFlow(new ConstructionFlow
        {
            Cells = side, Size = side, Gravity = 0, Evaporation = .02f, OpenBoundary = false
        }, ability);
        var flow = new AbilityFlow(settings) { Cell = 1f, Origin = origin, Started = true };
        flow.RefreshGround(ConstructedAbilityService.GroundProvider?.Invoke(new Rect(origin, Vector2.one * side)), true);
        foreach (Vector2Int cell in wet)
        {
            int index = (cell.y - origin.y) * side + cell.x - origin.x;
            flow.Water[index].x = .19f;
            if (!CombatGroundHazards.Quench(map, cell)) continue;
            quenched++;
            const float evaporated = .045f;
            flow.Water[index].x -= evaporated;
            flow.Evaporated += evaporated;
            ConstructedAbilityService.AddSteam(new Vector3(cell.x + .5f, cell.y + .5f, flow.Ground[index]),
                evaporated, time);
        }
        flow.RefreshTotals();
        var material = new AbilityMaterial(FormResources.Load("water_flow"), AbilityMatters.Resolve("water", "liquid", ability),
            Matrix4x4.Translate(flow.Centre), null, null, Array.Empty<AbilityCapsule>(), null, null,
            flow.Volume, 0d, flow, followMatter: true);
        long id = Accept(material, source, source, new MaterialFunding(Array.Empty<MaterialFundingEntry>()), 14f, time);
        instance.RefreshGroundSpellWater();
        PublishAccepted(id, cast, ability);
        return true;
    }

    /// <summary>局部转换已经存在的水层，保留原来源、体积与寿命。</summary>
    internal static bool ChangeSpellWater(long source, IReadOnlyList<AbilityCapsule> cells,
        bool freeze, double time, long cast, string ability)
    {
        string before = freeze ? "liquid" : "solid";
        string after = freeze ? "solid" : "liquid";
        var rule = new CompiledWorldMatter(new ConstructionWorldMatter
            { FromMatter = "water", FromState = before, MaximumVolume = 12f }, ability);
        var result = ConvertMatter(source, cells, AbilityMatters.Resolve("water", after, ability), rule, time, cast, ability);
        if (result is not { Volume: > 0d }) return false;
        instance.RefreshGroundSpellWater();
        return true;
    }
}
