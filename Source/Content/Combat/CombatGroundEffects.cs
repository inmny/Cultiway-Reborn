using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.EventSystem;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>同一次施放对同一地块和建筑只提交一次真实结果。</summary>
internal sealed class CombustionHistory
{
    internal readonly HashSet<Vector2Int> Tiles = new();
    internal readonly HashSet<long> Buildings = new();
}

/// <summary>已经确定范围的点火请求，只在主线程结算时读取实际地块。</summary>
internal readonly struct CombatIgnition(
    long source, Kingdom kingdom, Vector2 centre, CombatFootprint shape, float radius, float buildingDamage,
    ConstructionWorldScope scope, CombustionHistory history, Action<Vector2, long> onBuilding, Action<int> onIgnited)
{
    internal readonly long Source = source;
    internal readonly Kingdom Kingdom = kingdom;
    internal readonly Vector2 Centre = centre;
    internal readonly CombatFootprint Shape = shape;
    internal readonly float Radius = radius, BuildingDamage = buildingDamage;
    internal readonly ConstructionWorldScope Scope = scope;
    internal readonly CombustionHistory History = history;
    internal readonly Action<Vector2, long> OnBuilding = onBuilding;
    internal readonly Action<int> OnIgnited = onIgnited;
}

/// <summary>统一授权、原版点火、建筑损伤与焦痕存续。</summary>
internal sealed class CombatIgnitionSystem : GenericEventSystem<CombatIgnition>
{
    protected override void HandleEvent(CombatIgnition request)
    {
        if (request.Scope?.IsValid() == false) return;
        Vector2 centre = request.Centre;
        float radius = request.Radius;
        Actor source = World.world.units.get(request.Source);
        int count = 0;
        for (int y = Mathf.FloorToInt(centre.y - radius); y <= Mathf.FloorToInt(centre.y + radius); y++)
        for (int x = Mathf.FloorToInt(centre.x - radius); x <= Mathf.FloorToInt(centre.x + radius); x++)
        {
            Vector2 cell = new(x + .5f, y + .5f);
            if (request.Shape.DistanceSquared(cell - centre) > radius * radius) continue;
            WorldTile tile = World.world.GetTileSimple(x, y);
            if (tile == null || tile.Type.liquid || tile.Type.lava || tile.Type.block ||
                request.Scope?.Allows("fireball.ignite", tile) == false || request.History.Tiles.Contains(tile.pos)) continue;
            Building house = tile.building;
            bool inhabited = house?.isAlive() == true;
            if (inhabited && (!house.isBurnable() || request.Kingdom?.isEnemy(house.kingdom) != true)) continue;
            if (!tile.Type.burnable && !(inhabited && house.isBurnable())) continue;
            request.History.Tiles.Add(tile.pos);
            if (!SkillV4.WorldInfluence.NativeFire ||
                inhabited && !SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Collateral))
            {
                if (!inhabited && SkillV4.WorldInfluence.Ignite(tile, World.world.getCurWorldTime())) count++;
                else if (!inhabited) CombatScorches.Mark(tile);
                continue;
            }
            if (tile.isOnFire() || !tile.startFire(true)) continue;
            CombatScorches.Mark(tile);
            count++;
            if (inhabited && request.BuildingDamage > 0f && request.History.Buildings.Add(house.id))
            {
                long id = house.id;
                house.getHit(request.BuildingDamage, pAttackType: AttackType.Fire, pAttacker: source?.isAlive() == true ? source : null);
                request.OnBuilding?.Invoke(cell, id);
            }
        }
        if (count > 0) request.OnIgnited?.Invoke(count);
    }
}

/// <summary>有限时间内的地面牵引，结束后共用受力系统归还控制。</summary>
internal readonly struct CombatGroundPull(
    long source, Kingdom kingdom, long namedTarget, Vector2 centre, float radius, float speed,
    float duration, float? level, Func<bool> stillActive, Action<long, Vector2> onStarted, Func<bool> confirmPayment,
    Func<Actor, bool> allows = null)
{
    internal readonly long Source = source, NamedTarget = namedTarget;
    internal readonly Kingdom Kingdom = kingdom;
    internal readonly Vector2 Centre = centre;
    internal readonly float Radius = radius, Speed = speed, Duration = duration;
    internal readonly float? Level = level;
    internal readonly Func<bool> StillActive = stillActive;
    internal readonly Func<bool> ConfirmPayment = confirmPayment;
    /// <summary>施力范围进一步受阵面或场地约束时在起步前复查。</summary>
    internal readonly Func<Actor, bool> Allows = allows;
    internal readonly Action<long, Vector2> OnStarted = onStarted;
}

/// <summary>所有位置改变都经共同受力规则推进，沿路检查墙体、地面和屏障。</summary>
internal sealed class CombatGroundPullSystem : GenericEventSystem<CombatGroundPull>
{
    protected override void HandleEvent(CombatGroundPull request)
    {
        if (!request.StillActive()) return;
        Actor source = request.Source == 0 ? null : World.world.units.get(request.Source);
        if (request.Source != 0 ? source?.isAlive() != true : request.Kingdom == null) return;
        var enemies = new CombatTargeting.CastEnemies(request.Source, request.Kingdom, source == null ? 0 : request.NamedTarget);
        bool started = false;
        foreach (Actor actor in CombatTargeting.EnemiesAround(request.Centre, request.Radius, enemies))
        {
            if (request.Allows?.Invoke(actor) == false || actor.isFlying() || actor.position_height > .0001f || !actor.asset.can_be_moved_by_powers || actor.isImmovable())
                continue;
            Vector2 given = actor.current_position;
            Vector2 inward = request.Centre - given;
            float distance = inward.magnitude;
            if (distance <= .72f) continue;
            float response = actor.GetExtend().ForceResponseScale(source, request.Level);
            float speed = Mathf.Min((distance - .72f) / request.Duration,
                request.Speed * response * Mathf.Clamp01(1.25f - distance / 7.5f));
            if (speed <= .0001f) continue;
            if (!started && !request.ConfirmPayment()) return;
            started = true;
            ConstructedActorImpulse.BeginDirected(actor, inward * (speed / distance),
                request.Duration, CombatTerrain.BodyTerrain);
            ActionSimulation.NotifyActorChanged(actor);
            request.OnStarted?.Invoke(actor.id, given);
        }
        if (started) GroundWeaponService.ApplyAirflow(request.Centre, Mathf.Min(5f, request.Radius), -6f, 4);
    }
}
