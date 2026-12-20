using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Const;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一名快速下落的友方脚下撑开半片风羽，接续一次向下的真实速度。</summary>
internal static class FeatherBrakeCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FeatherBrake", "skills/purification_wave",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>公共施放表使用的编号、灵力消耗和水平点选距离。</summary>
    internal const string AbilityId = "basic.feather_brake";
    internal const float Cost = 4f, Range = 3.8f;

    /// <summary>起势、实羽收尽、空收和观察落地所用的世界秒数。</summary>
    internal const float GatherTime = .14f, FeatherTime = .26f, EmptyTime = .14f, LandingWatch = .65f;

    /// <summary>实羽巨相的回折时间，仍沿用原术的真实落地观察时限。</summary>
    internal const float GrandFeatherTime = .88f;

    /// <summary>受理所需的最小下落速度，以及默认作用量下保留的下落比例。</summary>
    private const float MinFallSpeed = 2f, RetainedFall = .45f;

    /// <summary>主阵位同时刹住横漂，保留少量原来的水平速度。</summary>
    private const float RetainedDrift = .25f;

    /// <summary>支付前核对友方、当前水平距离和真实离地下落。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">人物、阵营及本次地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && source.isAlive() && request.Object is Actor { data: not null } actor &&
        actor != source && actor.isAlive() && InRange(source, actor) &&
        SkillTargetRelationResolver.IsFriendly(source, actor, request.AttackKingdom) &&
        Allowed(World.world, actor.current_position, request) && TryFallingVelocity(actor, out _);

    internal static Vector3 Brake(Actor actor, Vector3 before, float strength, bool holdDrift = false)
    {
        float retained = Retained(strength);
        float drift = holdDrift ? RetainedDrift : 1f;
        Vector3 next = new(before.x * drift, before.y * drift, before.z * retained);
        ConstructedActorImpulse.BeginDirected(actor, next, 0f, ConstructedAbilityService.BodyTerrain);
        ConstructedAbilityService.NotifyActorChanged(actor);
        return ConstructedActorImpulse.Velocity(actor);
    }

    /// <summary>人物停在原版地面或已由共用运动确认承托时，视为落地。</summary>
    /// <param name="actor">实际受术者。</param>
    internal static bool OnGround(Actor actor) =>
        actor.position_height <= 0f || ConstructedActorImpulse.TryGetSurface(actor, out _);

    /// <summary>取得真实下落速度。原版额外下落仅在共用受力尚未接管时计入。</summary>
    /// <param name="actor">实际受术者。</param>
    /// <param name="velocity">同一世界坐标下的横向和竖直速度。</param>
    internal static bool TryFallingVelocity(Actor actor, out Vector3 velocity)
    {
        velocity = default;
        if (World.world is not { } map || actor.asset is not { can_be_moved_by_powers: true } ||
            OnGround(actor) || actor.isImmovable() || actor.isInAir() || actor.is_inside_boat ||
            actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag) || ActorActionControl.ControlsHeight(actor.id) ||
            ConstructedActorImpulse.TryBody(actor.id, out _) ||
            ConstructedActorImpulse.TryRadialFoot(actor.id, map.getCurWorldTime(), out _)) return false;

        float massGravity = actor.stats["mass"] * SimGlobals.m.gravity;
        if (!(massGravity > 0f)) return false;
        velocity = ConstructedActorImpulse.Velocity(actor);
        if (actor.asset.update_z && !ConstructedActorImpulse.Owns(actor)) velocity.z -= massGravity;
        return velocity.z <= -MinFallSpeed;
    }

    /// <summary>施放距离采用两人的当前水平位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">实际受术者。</param>
    private static bool InRange(Actor source, Actor actor) =>
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>按脚下实际地块核对本次世界许可。</summary>
    /// <param name="map">施放所属世界。</param>
    /// <param name="point">受术者的水平位置。</param>
    /// <param name="request">携带本次许可的请求。</param>
    private static bool Allowed(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        (request.WorldScope == null || request.WorldScope.IsValid() && request.WorldScope.Allows(AbilityId, tile));

    internal static float Retained(float strength) => Mathf.Pow(RetainedFall, strength);
}
