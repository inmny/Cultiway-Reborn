using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿出手方向甩出一条短藤，藤梢触及点选人物才沿地轻拉一次。</summary>
/// <param name="order">点选的人物、敌对阵营及任务地块许可。</param>
/// <param name="appearance">本索的外观大小与生长时间。</param>
internal static partial class VineTetherCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VineTether", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>基础法术表使用的编号、灵力和点选距离。</summary>
    internal const string AbilityId = "basic.vine_tether";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>聚藤、甩出、贴地拉动和回卷的世界秒数。</summary>
    internal const float Windup = .13f, FlightTime = .19f, SlideTime = .12f, RecoilTime = .29f;

    /// <summary>藤尖实际接触半径、拉距上限、身前留空及有效位移误差，单位是格。</summary>
    internal const float TipRadius = .20f;
    internal const float MaxPull = .90f, BodyGap = .28f, StopGap = .018f;

    /// <summary>在支付前核对单一地面人物、敌对关系、距离和地块许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">技能栏提交的对象和任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        World.world is { } map && source?.data != null && request.Object is Actor receiver &&
        OnGround(receiver) && SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false &&
        TileAllows(TileAt(map, receiver.current_position), request.WorldScope);

    /// <summary>只允许站在地面的人物参与；飞行、落地中和搭乘中的人物都不贴地。</summary>
    /// <param name="actor">实际被点中的人物。</param>
    private static bool OnGround(Actor actor) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && !actor.isInAir() && !actor.isFlying() &&
        actor.position_height == 0f && !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    internal static Vector3 Hand(Actor source, Vector2 forward) =>
        SpatialActorPose.Foot(source) + (Vector3)(forward * .16f) + Vector3.forward * (SpatialActorPose.Height(source) * .50f);

    internal static Vector3 WindingTip(Vector3 hand, Vector2 forward, float progress)
    {
        Vector2 side = new(-forward.y, forward.x);
        return hand + (Vector3)(forward * Mathf.Lerp(.06f, .28f, progress) +
            side * (.18f * Mathf.Sin(progress * Mathf.PI))) + Vector3.forward * (.12f * progress);
    }

    internal static bool CanPull(Actor target) => !target.under_forces && !ConstructedActorImpulse.Owns(target) &&
        !target.isImmovable() && target.asset.can_be_moved_by_powers &&
        !ActorActionControl.IsBusy(target.id);
}
