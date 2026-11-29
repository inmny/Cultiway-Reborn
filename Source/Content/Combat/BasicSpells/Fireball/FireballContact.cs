using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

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
            damage * order.Power, ElementComposition.Static.Fire, attackerPowerLevel: order.Level,
            damageOrigin: order.DamageOrigin);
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
        if (orb.AwaitingDamage) return false;
        if (orb.PierceResult is DamageSettlement settlement)
        {
            orb.PierceResult = null;
            if (settlement.HealthLost <= 0)
            {
                Explode(orb, orb.Point, "人物接触");
                return true;
            }
            orb.Passes--;
            orb.Energy *= .67f;
            orb.Size *= .79f;
            Fade(orb.Point, orb.Direction, orb.Size, "火芯穿过", BurstKind.Glance);
        }
        orb.Previous = orb.Point;
        orb.Age = Mathf.Min(orb.Duration, orb.Age + delta);
        float progress = Mathf.Clamp01(orb.Age / orb.Duration);
        Vector3 next;
        if (orb.Goal is Vector2 aim)
        {
            // 进阶陨石先从云里抽出，再一起加快横移和下坠。
            float travel = orb.CityMeteor ? progress * (.36f + .64f * progress) : progress;
            Vector2 xy = Vector2.Lerp(orb.Start, aim, travel);
            float altitude = (1f - travel) * orb.Start.z + Mathf.Sin(progress * Mathf.PI) * orb.Lift;
            next = new Vector3(xy.x, xy.y, altitude);
            orb.Velocity = (next - orb.Point) / delta;
        }
        else next = orb.Point + orb.Velocity * delta;

        WorldTile ground = null;
        var previous = Ball(orb.Previous, orb.Size);
        var current = Ball(next, orb.Size);
        float search = Vector2.Distance(orb.Previous, next) * .5f + orb.Size + 2.5f;
        CombatTargeting.CaptureBodies((orb.Previous + next) * .5f, search, Enemies(orb), orb.Touched, candidateBodies);
        CombatTargeting.TargetBody actorHit = CombatTargeting.FirstContact(previous, current, candidateBodies, out float nearest);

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
                Fade(orb.Point, orb.Direction, orb.Size, "离开地图", recordHeight: orb.CityMeteor);
                return true;
            }
            bool wall = tile.Type.block || tile.top_type?.wall == true;
            bool water = tile.Type.liquid && sampling.z <= .13f;
            bool planted = orb.Goal.HasValue && progress >= 1f && i == segments;
            if (!water && !planted && !(wall && sampling.z - orb.Size * .4f <= 1.35f) &&
                !(tile.building?.isAlive() == true && tile.building.isBurnable() &&
                  sampling.z - orb.Size * .4f <= 1.18f && orb.Path != FireballPath.Sun)) continue;
            ground = tile;
            actorHit = default;
            nearest = at;
            break;
        }

        Vector3 point = Vector3.Lerp(orb.Point, next, nearest);
        float force = orb.Payload.Damage * orb.Energy;
        if (ConstructedAbilityService.InterceptFireOrb(orb.Previous, point, orb.Size, orb.Kingdom, orb.Owner,
                force, orb.Reflections < 2, out var barrier, out Vector3 orbitHit))
        {
            if (barrier == null)
            {
                Fade(orbitHit, orb.Direction, orb.Size, "环火拦截", BurstKind.Shield, orb.CityMeteor);
                return true;
            }
            if (barrier.Owner != null)
            {
                long previousOwner = orb.Owner;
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
                Fade(barrier.Point, orb.Direction, orb.Size, "火球反射", BurstKind.Shield, orb.CityMeteor);
                if (barrier.ReturnMirrorCastId != 0)
                    ReturnMirrorCast.ConfirmFireReflection(barrier, previousOwner, orb.Velocity, force);
                return false;
            }
            Fade(barrier.Point, orb.Direction, orb.Size, "屏障截火", BurstKind.Shield, orb.CityMeteor);
            return true;
        }

        orb.Point = point;
        if (actorHit.Id != 0)
        {
            orb.Touched.Add(actorHit.Id);
            if (orb.Passes > 0 && orb.Path == FireballPath.Pierce && actorHit.Height <= 2.6f)
            {
                orb.AwaitingDamage = Touch(orb, actorHit.Id, point, orb.Energy, result =>
                {
                    orb.AwaitingDamage = false;
                    orb.PierceResult = result;
                });
                if (!orb.AwaitingDamage) orb.PierceResult = default(DamageSettlement);
                return false;
            }
            Touch(orb, actorHit.Id, point, orb.Energy);
            Explode(orb, point, "人物接触");
            return true;
        }
        if (ground != null)
        {
            if (ground.Type.liquid || WorldMaterialService.HasGroundSpellWater(Vector2Int.FloorToInt(point)))
                Fade(point, orb.Direction, orb.Size, "水面熄灭", BurstKind.Water, orb.CityMeteor);
            else
            {
                Explode(orb, point, "实地触火", groundContact: !ground.Type.block && ground.top_type?.wall != true);
                if (orb.Owner == casterId && !ground.Type.block && ground.top_type?.wall != true)
                    ReportResult(SpellResultKind.GroundContact, point, orb.Direction);
            }
            return true;
        }
        if (progress < 1f) return false;
        Fade(point, orb.Direction, orb.Size, "火球掠空", recordHeight: orb.CityMeteor);
        return true;
    }

    /// <summary>人物受击沿用原版减伤、阵营、护体和死亡。</summary>
    private bool Touch(Orb orb, long target, Vector3 point, float force, System.Action<DamageSettlement> confirm = null)
    {
        float contactTime = time;
        Vector2 directionAtContact = orb.Direction;
        bool originalOwner = orb.Owner == casterId;
        bool accepted = CombatDamageEffects.QueueContact(orb.Payload, target, point, force, result =>
        {
            pendingDamage--;
            if (result.SettledCount > 0)
                Report("实际受击", point, contactTime, directionAtContact, target, result.HealthLost,
                    result.ShieldAbsorbed, EffectEventKind.Damage);
            if (result.HealthLost > 0 && originalOwner)
                ReportResult(SpellResultKind.Damage, point, directionAtContact, target, result.HealthLost);
            confirm?.Invoke(result);
        });
        if (accepted) pendingDamage++;
        return accepted;
    }

    /// <summary>爆心只开始一次，各个实际爆区独立去重。</summary>
    private void Explode(Orb orb, Vector3 point, string phase, bool groundContact = false)
    {
        float hot = spec.Hot;
        if (point.z > 1.6f && orb.Path is not FireballPath.Sun) hot = 0f;
        var burst = new Burst(orb, point, time, BurstKind.Fire, orb.Radius, hot, groundContact);
        bursts.Add(burst);
        Report(phase, point, time, orb.Direction, kind: EffectEventKind.Contact, height: orb.CityMeteor ? point.z : 0f);
    }

    private void Fade(Vector3 point, Vector2 forward, float radius, string phase, BurstKind kind = BurstKind.Ash,
        bool recordHeight = false)
    {
        var orb = new Orb { Direction = forward, Seed = ++nextSeed };
        bursts.Add(new Burst(orb, point, time, kind, Mathf.Max(.32f, radius), 0f));
        Report(phase, point, time, forward, kind: kind == BurstKind.Shield ? EffectEventKind.Clash : EffectEventKind.Marker,
            height: recordHeight ? point.z : 0f);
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
            foreach (Actor unit in CombatTargeting.EnemiesAround(burst.Point, front, Enemies(orb)))
            {
                if (Mathf.Abs(unit.position_height + .28f - burst.Point.z) > 1.4f ||
                    burst.Footprint.DistanceSquared(unit.current_position - (Vector2)burst.Point) > front * front ||
                    !orb.Touched.Add(unit.id)) continue;
                float relative = Mathf.Sqrt(burst.Footprint.DistanceSquared(unit.current_position - (Vector2)burst.Point)) /
                    burst.Radius;
                Touch(orb, unit.id, new Vector3(unit.current_position.x, unit.current_position.y, burst.Point.z),
                    orb.Energy * Mathf.Lerp(.82f, .46f, relative));
            }
            if (spec.Burns && burst.Hot > 0f) BurnLand(burst, front);
            burst.Front = front;
            if (front >= burst.Radius && order.GroundAffix is { } affix && burst.Point.z <= 1.6f &&
                (affix != GroundHazardAffix.FireTrail || burst.GroundContact))
                EventSystemHub.Publish(new CombatGroundHazard(affix, Map, Definition, Id, orb.Owner, orb.Kingdom,
                    orb.Target, burst.Point, orb.Direction, burst.Footprint, front, orb.Payload, orb.Energy, orb.Seed,
                    order.Scope, "fireball.ignite", order.GroundHazardGroup));
        }
        if (burst.Hot > 0f && age >= burst.NextHeat && age < burst.Hot &&
            (order.GroundAffix != GroundHazardAffix.FireTrail || !burst.GroundContact))
        {
            burst.NextHeat = age + .46f;
            float radius = burst.Radius * .86f;
            foreach (Actor unit in CombatTargeting.EnemiesAround(burst.Point, radius, Enemies(orb)))
            {
                if (unit.position_height > .25f ||
                    Tile(unit.current_position)?.Type.liquid != false ||
                    WorldMaterialService.HasGroundSpellWater(Vector2Int.FloorToInt(unit.current_position)) ||
                    burst.Footprint.DistanceSquared(unit.current_position - (Vector2)burst.Point) > radius * radius) continue;
                Touch(orb, unit.id, unit.current_position, .13f);
            }
        }
        return false;
    }

    /// <summary>将实际爆区交给统一地图效果处理，只有确认的地块与建筑进入事实记录。</summary>
    private void BurnLand(Burst burst, float front)
    {
        float at = time;
        EventSystemHub.Publish(new CombatIgnition(burst.Orb.Owner, burst.Orb.Kingdom, burst.Point,
            burst.Footprint, front * .86f, spec.Broad || order.ImpactStructures ? burst.Orb.Payload.Damage * .30f : 0f,
            order.Scope, combustion,
            (cell, id) => Report("建筑受火", cell, at, burst.Direction, id, kind: EffectEventKind.WorldResult),
            count => Report("地块起火", burst.Point, at, burst.Direction, kind: EffectEventKind.WorldResult, strength: count)));
    }

    private static CombatTargeting.CastEnemies Enemies(Orb orb) => new(orb.Owner, orb.Kingdom, orb.Target);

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
        owner != casterId && ((owner > 0 && new CombatTargeting.CastEnemies(casterId, kingdom, namedTarget)
                                   .Matches(Map.units.get(owner))) ||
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
        /// <summary>使用城域陨石的加速落线、专属火核和真实高度记录。</summary>
        internal bool CityMeteor;
        internal bool AwaitingDamage;
        internal DamageSettlement? PierceResult;
        internal int Seed, Passes, Reflections;
        internal FireballPath Path;
        internal GetHitEvent Payload;
        internal long Owner, Target;
        internal Kingdom Kingdom;
        internal readonly HashSet<long> Touched = new();
    }

    /// <summary>不同真实碰撞结果选用不同收尾。</summary>
    internal enum BurstKind { Fire, Water, Shield, Ash, Glance }

    private sealed class Burst(Orb orb, Vector3 point, float time, BurstKind kind, float radius, float hot,
        bool groundContact = false)
    {
        internal readonly Orb Orb = orb;
        internal readonly Vector3 Point = point;
        internal Vector2 Direction => Orb.Direction;
        internal int Seed => Orb.Seed;
        internal readonly float At = time, Radius = radius, Hot = hot;
        internal readonly BurstKind Kind = kind;
        internal readonly bool GroundContact = groundContact;
        internal readonly CombatFootprint Footprint = new(orb.Direction, orb.BlastWidth);
        internal float Front, NextHeat = .20f;
    }
}
