using System;
using System.Collections.Generic;
using Cultiway.Core.EventSystem;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>本次实际改变的地块及受击的建筑。</summary>
internal readonly struct SurfaceScorch(Vector2 cell, int stage, bool road)
{
    /// <summary>受影响格子的中心、当前焦痕和路面材质。</summary>
    internal readonly Vector2 Cell = cell;
    internal readonly int Stage = stage;
    internal readonly bool Road = road;
}

/// <summary>建筑受击时的实际接触、中心和损伤。</summary>
internal readonly struct BuildingStrikeResult(Vector2 contact, Vector2 centre, long id, int lost, float fraction)
{
    /// <summary>参与结算的格子中心和建筑实际位置。</summary>
    internal readonly Vector2 Contact = contact, Centre = centre;
    /// <summary>实际受击的建筑、失去生命值和损伤比例。</summary>
    internal readonly long Id = id;
    internal readonly int Lost = lost;
    internal readonly float Fraction = fraction;
}

/// <summary>已抵达地表的打击。由原版世界执行焦痕和建筑受击，再发回结果。</summary>
internal readonly struct CombatSurfaceStrike(MapBox map, long source, Kingdom kingdom, Vector2 centre, float radius,
    float buildingDamage, float heat, bool broad, int seed, ConstructionWorldScope scope, string operation,
    Action<SurfaceScorch> onScorched, Action<BuildingStrikeResult> onBuilding)
{
    /// <summary>实际来袭的世界、位置、归属和范围。</summary>
    internal readonly MapBox Map = map;
    internal readonly long Source = source;
    internal readonly Kingdom Kingdom = kingdom;
    internal readonly Vector2 Centre = centre;
    internal readonly float Radius = radius, BuildingDamage = buildingDamage, Heat = heat;
    /// <summary>城域招式在圆面内留下疏密不均的痕迹，普通招式只灼到接触格。</summary>
    internal readonly bool Broad = broad;
    internal readonly int Seed = seed;
    internal readonly ConstructionWorldScope Scope = scope;
    internal readonly string Operation = operation;
    /// <summary>仅在原版状态确实发生变化以后通知施放。</summary>
    internal readonly Action<SurfaceScorch> OnScorched = onScorched;
    internal readonly Action<BuildingStrikeResult> OnBuilding = onBuilding;
}

/// <summary>取圆面内的实际材质和建筑，对本次作用确认的地方执行原版结果。</summary>
internal sealed class CombatSurfaceStrikeSystem : GenericEventSystem<CombatSurfaceStrike>
{
    /// <summary>先核对世界和范围，再分别处理站立建筑或裸露地表。</summary>
    protected override void HandleEvent(CombatSurfaceStrike request)
    {
        if (World.world != request.Map || request.Scope?.IsValid() == false) return;
        Vector2 centre = request.Centre;
        float radius = request.Radius;
        Actor source = request.Map.units.get(request.Source);
        var visited = new HashSet<long>();
        for (int y = Mathf.FloorToInt(centre.y - radius); y <= Mathf.FloorToInt(centre.y + radius); y++)
        for (int x = Mathf.FloorToInt(centre.x - radius); x <= Mathf.FloorToInt(centre.x + radius); x++)
        {
            Vector2 cell = new(x + .5f, y + .5f);
            Vector2 offset = cell - centre;
            if (offset.sqrMagnitude > radius * radius) continue;
            WorldTile tile = request.Map.GetTileSimple(x, y);
            if (tile == null || request.Scope?.Allows(request.Operation, tile) == false) continue;

            Building house = tile.building;
            if (house?.isAlive() == true)
            {
                if (SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Collateral) && request.BuildingDamage > 0f && request.Kingdom?.isEnemy(house.kingdom) == true && visited.Add(house.id))
                    DamageBuilding(request, source, house, cell);
                continue;
            }

            if (tile.Type.liquid || tile.Type.lava || tile.Type.block || tile.isTemporaryFrozen()) continue;
            int stage = ScorchStage(in request, offset, x, y);
            if (stage > 0 && CombatScorches.Mark(tile, stage, lightning: true) > 0)
                request.OnScorched(new SurfaceScorch(cell, tile.burned_stages, tile.top_type == TopTileLibrary.road));
        }
    }

    /// <summary>城域的热量集中在落点附近，在圆面内部留下断续的灼点。</summary>
    private static int ScorchStage(in CombatSurfaceStrike request, Vector2 offset, int x, int y)
    {
        if (request.Heat < .18f) return 0;
        if (!request.Broad)
            return x == Mathf.FloorToInt(request.Centre.x) && y == Mathf.FloorToInt(request.Centre.y)
                ? Mathf.Max(1, Mathf.RoundToInt(4f * request.Heat)) : 0;

        float distance = offset.magnitude / request.Radius;
        float angle = (Mathf.Atan2(offset.y, offset.x) + Mathf.PI) * (6f / Mathf.PI);
        int sector = Mathf.FloorToInt(angle);
        float fan = Mathf.Lerp(PixelMotion.Noise(request.Seed, sector % 12), PixelMotion.Noise(request.Seed, (sector + 1) % 12),
            angle - sector);
        float grain = PixelMotion.Noise(request.Seed + 37, x + y * 421);
        float heat = Mathf.Clamp01(.96f - distance * 1.18f + fan * .28f + grain * .16f) * request.Heat;
        return heat < .20f ? 0 : Mathf.Clamp(Mathf.RoundToInt(2f + heat * 6f), 1, 8);
    }

    /// <summary>从原版受击确认实际扣除量，并保留建筑真实位置。</summary>
    private static void DamageBuilding(in CombatSurfaceStrike request, Actor source, Building house, Vector2 cell)
    {
        int before = house.getHealth();
        long id = house.id;
        Vector2 centre = house.current_position;
        house.getHit(request.BuildingDamage, pAttacker: source?.isAlive() == true ? source : null);
        int remaining = house.id == id && house.isAlive() ? house.getHealth() : 0;
        if (remaining < before)
            request.OnBuilding(new BuildingStrikeResult(cell, centre, id, before - remaining, (before - remaining) / (float)before));
    }
}
