using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.Skills;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Fireball;

/// <summary>接触和地面改变从本次实际运动状态确认。</summary>
internal sealed partial class FireballCast
{
    private static readonly List<FireballCast> Orbits = new();
    /// <summary>原版普通弹丸只在附近有真实活动的环火时才做额外查询。</summary>
    internal static bool HasOrbits => Orbits.Count > 0;
    private int nextSeed;

    /// <summary>火核离手时冻结实际伤害及归属。</summary>
    private Orb MakeOrb(Vector3 start, Vector2 forward, FireballPath path, float radius, float blast, float damage)
    {
        if (forward.sqrMagnitude < .25f) forward = direction;
        float speed = path == FireballPath.Pierce ? 18f : 12f;
        GetHitEvent hit = CombatDamageEffects.PrepareDamage(SourceAlive ? Source : null,
            damage * order.Power, ElementComposition.Static.Fire, attackerPowerLevel: order.Level);
        return new Orb
        {
            Start = start, Point = start, Previous = start, Direction = forward, Velocity = forward * speed,
            Duration = (spec.Self ? 12f : spec.Range) / speed, Size = radius, Radius = blast, Damage = damage,
            Path = path, Energy = 1f, Seed = ++nextSeed + (int)(Id * 17), Payload = hit,
            Owner = casterId, Kingdom = kingdom, Target = namedTarget,
            BlastWidth = order.Has(FireballResearch.NarrowBlast) &&
                path is FireballPath.Straight or FireballPath.Arc or FireballPath.Charged ? .62f : 1f,
            Passes = path == FireballPath.Pierce ? 2 : 0
        };
    }

    /// <summary>本步查找最近碰撞，尊重真实高度、拦截和联动。</summary>
    private bool AdvanceOrb(Orb orb, float delta)
    {
        orb.Previous = orb.Point;
        orb.Age = Mathf.Min(orb.Duration, orb.Age + delta);
        float progress = Mathf.Clamp01(orb.Age / orb.Duration);
        Vector3 next;
        if (orb.Goal is Vector2 aim)
        {
            Vector2 xy = Vector2.Lerp(orb.Start, aim, progress);
            float altitude = (1f - progress) * orb.Start.z + Mathf.Sin(progress * Mathf.PI) * orb.Lift;
            next = new Vector3(xy.x, xy.y, altitude);
            orb.Velocity = (next - orb.Point) / delta;
        }
        else next = orb.Point + orb.Velocity * delta;

        float nearest = 1f;
        Actor actorHit = null;
        WorldTile ground = null;
        var previous = Ball(orb.Previous, orb.Size);
        var current = Ball(next, orb.Size);
        float search = Vector2.Distance(orb.Previous, next) * .5f + orb.Size + 2.5f;
        foreach (Actor actor in Nearby((orb.Previous + next) * .5f, search))
        {
            if (orb.Touched.Contains(actor.id) || !Enemy(actor, orb.Owner, orb.Kingdom, orb.Target)) continue;
            float height = SpatialActorPose.Height(actor);
            Vector2 xy = actor.current_position;
            var shape = ActorHitBoundary.Create(new Vector3(xy.x, xy.y, actor.position_height), height, Vector3.zero);
            if (!AbilityPairSweep.Find(previous, current, shape, shape, out float at, out _, out _) || at > nearest)
                continue;
            if (actorHit == null || at < nearest || actor.id < actorHit.id)
            {
                actorHit = actor;
                nearest = at;
            }
        }

        // 地块按实际扫过的路径找最早碰触；头顶高度由真实离地状态判断。
        int segments = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(orb.Point, next) * 6f));
        for (int i = 1; i <= segments; i++)
        {
            float at = (float)i / segments;
            if (at > nearest) break;
            Vector3 sampling = Vector3.Lerp(orb.Point, next, at);
            WorldTile tile = Tile(sampling);
            if (tile == null)
            {
                Fade(orb.Point, orb.Direction, orb.Size, "离开地图");
                return true;
            }
            bool wall = tile.Type.block || tile.top_type?.wall == true;
            bool water = tile.Type.liquid && sampling.z <= .13f;
            bool planted = orb.Goal.HasValue && progress >= 1f && i == segments;
            if (!water && !planted && !(wall && sampling.z - orb.Size * .4f <= 1.35f) &&
                !(tile.building?.isAlive() == true && tile.building.isBurnable() &&
                  sampling.z - orb.Size * .4f <= 1.18f && orb.Path != FireballPath.Sun)) continue;
            ground = tile;
            actorHit = null;
            nearest = at;
            break;
        }

        Vector3 point = Vector3.Lerp(orb.Point, next, nearest);
        if (ConstructedAbilityService.InterceptFireOrb(orb.Previous, point, orb.Size, orb.Kingdom, orb.Owner,
                orb.Damage * orb.Energy, orb.Reflections < 2, out var barrier, out Vector3 orbitHit))
        {
            if (barrier == null)
            {
                Fade(orbitHit, orb.Direction, orb.Size, "环火拦截", BurstKind.Shield);
                return true;
            }
            if (barrier.Owner != null)
            {
                Vector3 velocity = Vector3.Reflect(orb.Velocity, barrier.Normal);
                orb.Reflections++;
                orb.Owner = barrier.Owner.id;
                orb.Target = casterId;
                orb.Kingdom = barrier.Owner.kingdom;
                orb.Payload.BindAttacker(barrier.Owner);
                orb.Direction = ((Vector2)velocity).normalized;
                orb.Velocity = velocity;
                orb.Duration = Mathf.Max(orb.Duration, orb.Age + .33f);
                orb.Goal = null;
                orb.Point = barrier.Centre + barrier.Normal * .055f;
                Fade(barrier.Point, orb.Direction, orb.Size, "火球反射", BurstKind.Shield);
                return false;
            }
            Fade(barrier.Point, orb.Direction, orb.Size, "屏障截火", BurstKind.Shield);
            return true;
        }

        orb.Point = point;
        if (actorHit != null)
        {
            orb.Touched.Add(actorHit.id);
            DamageSettlement damage = Touch(orb, actorHit, point, orb.Energy);
            if (orb.Passes > 0 && orb.Path == FireballPath.Pierce && damage.HealthLost > 0 &&
                SpatialActorPose.Height(actorHit) <= 2.6f)
            {
                orb.Passes--;
                orb.Energy *= .67f;
                orb.Size *= .79f;
                Fade(point, orb.Direction, orb.Size, "火芯穿过", BurstKind.Glance);
                return false;
            }
            Explode(orb, point, "人物接触");
            return true;
        }
        if (ground != null)
        {
            if (ground.Type.liquid) Fade(point, orb.Direction, orb.Size, "水面熄灭", BurstKind.Water);
            else Explode(orb, point, "实地触火");
            return true;
        }
        if (progress < 1f) return false;
        Fade(point, orb.Direction, orb.Size, "火球掠空");
        return true;
    }

    /// <summary>人物受击沿用原版减伤、阵营、护体和死亡。</summary>
    private DamageSettlement Touch(Orb orb, Actor unit, Vector3 point, float force)
    {
        GetHitEvent hit = orb.Payload;
        hit.Damage *= Mathf.Max(0f, force);
        hit.TargetID = unit.id;
        hit.ContactPoint = point;
        var result = GetHitEventSystem.Resolve(hit);
        Report("实际受击", point, time, orb.Direction, unit.data?.id ?? hit.TargetID, result.HealthLost,
            result.ShieldAbsorbed, EffectEventKind.Damage);
        return result;
    }

    /// <summary>爆心只开始一次，各个实际爆区独立去重。</summary>
    private void Explode(Orb orb, Vector3 point, string phase)
    {
        float hot = spec.Hot;
        if (point.z > 1.6f && orb.Path is not FireballPath.Sun) hot = 0f;
        var burst = new Burst(orb, point, time, BurstKind.Fire, orb.Radius, hot);
        bursts.Add(burst);
        Report(phase, point, time, orb.Direction, kind: EffectEventKind.Contact);
    }

    private void Fade(Vector3 point, Vector2 forward, float radius, string phase, BurstKind kind = BurstKind.Ash)
    {
        var orb = new Orb { Direction = forward, Seed = ++nextSeed };
        bursts.Add(new Burst(orb, point, time, kind, Mathf.Max(.32f, radius), 0f));
        Report(phase, point, time, forward, kind: kind == BurstKind.Shield ? EffectEventKind.Clash : EffectEventKind.Marker);
    }

    /// <summary>扩张前沿是本步的真实伤害边界，热区之后按各目标自己的间隔灼伤。</summary>
    private bool AdvanceBurst(Burst burst)
    {
        float age = time - burst.At;
        if (burst.Kind != BurstKind.Fire) return age >= .38f;
        if (age > .53f + burst.Hot) return true;
        Orb orb = burst.Orb;
        if (burst.Front < burst.Radius)
        {
            float front = Mathf.Min(burst.Radius, burst.Radius * Mathf.Max(.13f, age / .10f));
            foreach (Actor unit in Nearby(burst.Point, front))
            {
                if (!Enemy(unit, orb.Owner, orb.Kingdom, orb.Target) ||
                    Mathf.Abs(unit.position_height + .28f - burst.Point.z) > 1.4f ||
                    burst.Footprint.DistanceSquared(unit.current_position - (Vector2)burst.Point) > front * front ||
                    !orb.Touched.Add(unit.id)) continue;
                float relative = Mathf.Sqrt(burst.Footprint.DistanceSquared(unit.current_position - (Vector2)burst.Point)) /
                    burst.Radius;
                Touch(orb, unit, new Vector3(unit.current_position.x, unit.current_position.y, burst.Point.z),
                    orb.Energy * Mathf.Lerp(.82f, .46f, relative));
            }
            if (spec.Burns && burst.Hot > 0f) BurnLand(burst, front);
            burst.Front = front;
        }
        if (burst.Hot > 0f && age >= burst.NextHeat && age < burst.Hot)
        {
            burst.NextHeat = age + .46f;
            float radius = burst.Radius * .86f;
            foreach (Actor unit in Nearby(burst.Point, radius))
            {
                if (!Enemy(unit, orb.Owner, orb.Kingdom, orb.Target) || unit.position_height > .25f ||
                    Tile(unit.current_position)?.Type.liquid != false ||
                    burst.Footprint.DistanceSquared(unit.current_position - (Vector2)burst.Point) > radius * radius) continue;
                Touch(orb, unit, unit.current_position, .13f);
            }
        }
        return false;
    }

    /// <summary>只改动真正落在落点区域、适合燃烧并获本次作用授权的地块。</summary>
    private void BurnLand(Burst burst, float front)
    {
        Vector2 centre = burst.Point;
        float extent = front * .86f;
        int count = 0;
        for (int y = Mathf.FloorToInt(centre.y - extent); y <= Mathf.FloorToInt(centre.y + extent); y++)
        for (int x = Mathf.FloorToInt(centre.x - extent); x <= Mathf.FloorToInt(centre.x + extent); x++)
        {
            Vector2 cell = new(x + .5f, y + .5f);
            if (burst.Footprint.DistanceSquared(cell - centre) > extent * extent) continue;
            WorldTile tile = Map.GetTileSimple(x, y);
            if (tile == null || tile.Type.liquid || tile.Type.lava || tile.Type.block ||
                order.Scope?.Allows("fireball.ignite", tile) == false || changed.Contains(tile)) continue;
            Building house = tile.building;
            if (house?.isAlive() == true &&
                (!house.isBurnable() || burst.Orb.Kingdom?.isEnemy(house.kingdom) != true)) continue;
            if (!tile.Type.burnable && house?.isBurnable() != true) continue;
            changed.Add(tile);
            if (!tile.startFire(true)) continue;
            FireballScorches.Mark(tile);
            if (house?.isAlive() == true && spec.Broad && burnedHouses.Add(house.id))
            {
                long houseId = house.id;
                house.getHit(burst.Orb.Damage * .30f, pAttackType: AttackType.Fire, pAttacker: SourceAlive ? Source : null);
                Report("建筑受火", cell, time, burst.Direction, houseId, kind: EffectEventKind.WorldResult);
            }
            count++;
        }
        if (count > 0) Report("地块起火", centre, time, burst.Direction, kind: EffectEventKind.WorldResult, strength: count);
    }

    private IEnumerable<Actor> Nearby(Vector2 location, float extent)
    {
        WorldTile tile = Tile(location);
        return tile == null ? System.Array.Empty<Actor>() : Finder.getUnitsFromChunk(tile, 1 + Mathf.CeilToInt(extent / 16f));
    }

    private static bool Enemy(Actor unit, long owner, Kingdom side, long target)
    {
        if (unit == null || unit.isRekt() || !unit.isAlive() || unit.id == owner) return false;
        Actor source = World.world.units.get(owner);
        if (source?.isAlive() == true)
            return SkillTargetRelationResolver.IsHostile(source, unit, side);
        return (unit.id == target || side?.isEnemy(unit.kingdom) == true) &&
               unit.asset.can_be_killed_by_stuff && !unit.isInsideSomething() && !unit.isInMagnet();
    }

    private bool TryMove(Actor actor, Vector2 next)
    {
        WorldTile tile = Tile(next);
        if (tile == null || tile.Type.liquid || tile.Type.block || tile.Type.lava || tile.top_type?.wall == true ||
            !ConstructedAbilityService.GroundMovementAllowed(actor, actor.current_position, next, SpatialActorPose.Height(actor)))
            return false;
        actor.stopMovement();
        actor.current_position = next;
        if (actor.current_tile != tile) actor.setCurrentTile(tile);
        actor.updatePos();
        return true;
    }

    /// <summary>围绕人物的实际火球参加同一段来袭路径的最早接触。</summary>
    internal static bool InterceptOrbit(Vector3 from, Vector3 to, float radius, Kingdom side, long owner,
        float force, out Vector3 contact)
    {
        contact = default;
        FireballCast winner = null;
        Orb selected = null;
        float first = float.PositiveInfinity;
        var a = Ball(from, radius);
        var b = Ball(to, radius);
        foreach (FireballCast orbit in Orbits)
        {
            if (!orbit.SourceAlive || !orbit.EnemyProjectile(owner, side)) continue;
            foreach (Orb orb in orbit.circling)
            {
                if (!orb.InOrbit || !AbilityPairSweep.Find(a, b, Ball(orb.Previous, orb.Size), Ball(orb.Point, orb.Size),
                        out float at, out Vector3 point, out _) || at >= first) continue;
                winner = orbit;
                selected = orb;
                first = at;
                contact = Vector3.Lerp(from, to, at);
            }
        }
        if (winner == null) return false;
        bool absorbed = selected.Resistance >= force;
        selected.Resistance -= force;
        if (winner.ReinforcedOrbit && selected.Resistance >= 12f)
        {
            winner.Fade(contact, selected.Direction, selected.Size, "环火承力", BurstKind.Shield);
            return true;
        }
        winner.circling.Remove(selected);
        winner.Fade(contact, selected.Direction, selected.Size * 1.45f, "环火牺牲一颗", BurstKind.Shield);
        if (winner.circling.Count == 0) winner.finishAfter = winner.time + .29f;
        return absorbed;
    }

    private bool EnemyProjectile(long owner, Kingdom side) =>
        owner != casterId && ((owner > 0 && Enemy(Map.units.get(owner), casterId, kingdom, namedTarget)) ||
                               side != null && kingdom?.isEnemy(side) == true);

    private static AbilityCapsule Ball(Vector3 point, float radius) => new(0, point, point, radius, null);

    /// <summary>同一火核完整持有物理和表现需要的输入。</summary>
    private sealed class Orb
    {
        internal Vector3 Start, Previous, Point, Velocity;
        internal Vector2 Direction;
        internal Vector2? Goal;
        internal float Age, Duration, Lift, Size, Radius, Damage, Energy, Angle, Resistance, BlastWidth = 1f;
        internal bool InOrbit;
        internal int Seed, Passes, Reflections;
        internal FireballPath Path;
        internal GetHitEvent Payload;
        internal long Owner, Target;
        internal Kingdom Kingdom;
        internal readonly HashSet<long> Touched = new();
    }

    /// <summary>不同真实碰撞结果选用不同收尾。</summary>
    internal enum BurstKind { Fire, Water, Shield, Ash, Glance }

    private sealed class Burst(Orb orb, Vector3 point, float time, BurstKind kind, float radius, float hot)
    {
        internal readonly Orb Orb = orb;
        internal readonly Vector3 Point = point;
        internal Vector2 Direction => Orb.Direction;
        internal int Seed => Orb.Seed;
        internal readonly float At = time, Radius = radius, Hot = hot;
        internal readonly BurstKind Kind = kind;
        internal readonly FireballFootprint Footprint = new(orb.Direction, orb.BlastWidth);
        internal float Front, NextHeat = .20f;
    }
}
