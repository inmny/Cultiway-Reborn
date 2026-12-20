using Cultiway.Core.Visuals.ActorActions;
using System;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>压浪原式和四代配方共用的地面接触与实际受力规则。</summary>
internal static class WaterPressEffects
{
    /// <summary>贴地推移、水花寿命、无抗力推距和挡点前的间隔。</summary>
    internal const float SlideTime = .16f, PushDistance = .82f;
    internal const float SplashTime = .42f, StopGap = .02f;

    /// <summary>检查实际地块是否能承接水楔。</summary>
    internal static bool AllowsGround(MapBox map, Vector2 point, ConstructionWorldScope scope, string ability)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } &&
            tile.building?.isAlive() != true && !tile.isOnFire() && scope?.Allows(ability, tile) != false;
    }

    /// <summary>选最近的合法脚点，同距按人物编号决定。</summary>
    internal static Actor FindTarget(MapBox map, Vector2 centre, float radius,
        CombatTargeting.CastEnemies enemies, ConstructionWorldScope scope, string ability,
        long selectedId, Func<Actor, bool> qualifies, out Vector3 foot)
    {
        Actor chosen = null;
        float nearest = float.PositiveInfinity;
        foot = default;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies))
        {
            if (selectedId != 0 && actor.id != selectedId) continue;
            Vector3 candidate = SpatialActorPose.Foot(actor);
            float distance = ((Vector2)candidate - centre).sqrMagnitude;
            if (distance > nearest || distance == nearest && chosen != null && actor.id >= chosen.id ||
                !CanTouch(actor, map, centre, candidate, scope, ability) || qualifies?.Invoke(actor) == false)
                continue;
            chosen = actor;
            nearest = distance;
            foot = candidate;
        }
        return chosen;
    }

    /// <summary>只碰到脚在地面上且能从水楔落点到达的敌人。</summary>
    internal static bool CanTouch(Actor actor, MapBox map, Vector2 centre, Vector2 foot,
        ConstructionWorldScope scope, string ability) =>
        actor.position_height == 0f && actor.move_jump_offset.y == 0f && !actor.isInAir() &&
        AllowsGround(map, foot, scope, ability) &&
        WindStepCast.GroundStepPathIsOpen(actor, map, centre, foot, scope, ability);

    /// <summary>推移前再核对人物能移动，且站姿和受力没有被其它动作接管。</summary>
    internal static bool CanPush(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && actor.asset.can_be_moved_by_powers &&
        !ConstructedActorImpulse.Owns(actor) && !ActorActionControl.IsBusy(actor.id);

    /// <summary>按人物的实际抗力计算无障碍时的推距。</summary>
    internal static float Distance(Actor target, Actor source) =>
        PushDistance * Mathf.Clamp01(target.GetExtend().ForceResponseScale(source));

    /// <summary>有墙时先截短推距，再由已有的贴地受力推进人物。</summary>
    internal static float AvailableDistance(Actor target, MapBox map, Vector2 start, Vector2 forward, float requested,
        ConstructionWorldScope scope, string ability)
    {
        if (requested < StopGap) return 0;
        bool IsOpen(float length) =>
            WindStepCast.GroundStepPathIsOpen(target, map, start, start + forward * length, scope, ability);

        float distance = requested;
        if (!IsOpen(requested))
        {
            float open = 0f, closed = requested;
            for (int check = 0; check < 8; check++)
            {
                float middle = (open + closed) * .5f;
                if (IsOpen(middle)) open = middle;
                else closed = middle;
            }
            distance = Mathf.Max(0f, open - StopGap);
        }
        return distance;
    }
}
