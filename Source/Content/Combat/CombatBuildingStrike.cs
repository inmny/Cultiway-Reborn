using System;
using System.Collections.Generic;
using Cultiway.Core.EventSystem;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>按真实接地范围伤及敌对建筑，并把已发生的变化交回招式。</summary>
internal readonly struct CombatBuildingStrike(MapBox map, long source, Kingdom kingdom, Vector2 centre, float radius,
    float damage, ConstructionWorldScope scope, string operation, Action<Vector2, long, int> confirmed)
{
    internal readonly MapBox Map = map;
    internal readonly long Source = source;
    internal readonly Kingdom Kingdom = kingdom;
    internal readonly Vector2 Centre = centre;
    internal readonly float Radius = radius, Damage = damage;
    internal readonly ConstructionWorldScope Scope = scope;
    internal readonly string Operation = operation;
    internal readonly Action<Vector2, long, int> Confirmed = confirmed;
}

/// <summary>主线程应用原版建筑受击，只报告实际失去的生命。</summary>
internal sealed class CombatBuildingStrikeSystem : GenericEventSystem<CombatBuildingStrike>
{
    protected override void HandleEvent(CombatBuildingStrike request)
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
            if ((cell - centre).sqrMagnitude > radius * radius) continue;
            WorldTile tile = request.Map.GetTileSimple(x, y);
            Building house = tile?.building;
            if (house?.isAlive() != true || request.Kingdom?.isEnemy(house.kingdom) != true ||
                request.Scope?.Allows(request.Operation, tile) == false || !visited.Add(house.id)) continue;

            int before = house.getHealth();
            long id = house.id;
            house.getHit(request.Damage, pAttacker: source?.isAlive() == true ? source : null);
            int remaining = house.id == id && house.isAlive() ? house.getHealth() : 0;
            if (remaining < before) request.Confirmed(cell, id, before - remaining);
        }
    }
}
