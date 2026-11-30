using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从近身送出一枚铜铎，只在实地接住它时尝试让一名敌人昏眩。</summary>
/// <param name="order">正式选点时的攻击归属和地块许可。</param>
/// <param name="appearance">铜铎的外观大小与生长时间。</param>
/// <param name="targets">要求错开目标时，记录本阵已实际震晕的人物。</param>
internal static partial class DroppedBellCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DroppedBell", "element_root/iron",
        Cost, Range, EchoRadius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术登记编号、灵力消耗和选点距离。</summary>
    internal const string AbilityId = "basic.dropped_bell";
    internal const float Cost = 4f, Range = 2.5f;

    /// <summary>铃心的碰撞半径、回响的最大脚位距离和原版昏眩时间。</summary>
    internal const float BodyRadius = .25f, EchoRadius = .82f, StunTime = .35f;

    /// <summary>出手、落地、回正与短回响的时间，按世界秒计。</summary>
    internal const float ReleaseAt = .12f, LandAt = .40f, EchoTime = .17f;
    private const float RecoverAt = .46f;

    /// <summary>付费前检查近处干地、人物站姿和地块许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选世界位置及许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        source?.data != null && target.Object == null && World.world != null &&
        !source.is_unconscious && !source.under_forces && IsGrounded(World.world, source) &&
        !BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) &&
        ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && HangingBladeContact.IsOpenGround(World.world, target.Position) &&
        target.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(World.world, target.Position)) != false;

    internal static Vector3 HandAt(Actor caster, Vector2 direction, float distance, float at, float floor)
    {
        float extend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, ReleaseAt, at));
        Vector3 point = SpatialActorPose.Hand(caster, direction,
            Mathf.Lerp(-.08f, Mathf.Min(.36f, distance * .48f), extend));
        point.z = Mathf.Max(BodyRadius + .22f, point.z + .10f * extend) + floor;
        return point;
    }

    /// <summary>脚下确有可站立的干地，且人物在原版中没有离地。</summary>
    /// <param name="map">当前游戏地图。</param>
    /// <param name="actor">需要检查脚位的人物。</param>
    internal static bool IsGrounded(MapBox map, Actor actor) =>
        actor.move_jump_offset.y <= .03f && !actor.isAffectedByLiquid() && WallSparkContact.IsGrounded(map, actor);

    internal static bool TryStun(Actor actor) => !actor.hasStatusStunned() &&
        actor.addStatusEffect(WorldboxGame.StatusEffects.Stunned, StunTime, pColorEffect: false) &&
        actor.hasStatusStunned();

    internal static bool PaintThrow(Actor actor, SpriteRenderer renderer, Vector2 direction, float time)
    {
        if (renderer.sprite == null || time < 0f || time >= RecoverAt) return false;
        float pull = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.055f, .17f, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, RecoverAt, time)));
        Vector3 shift = (Vector3)direction * (.19f * push - .12f * pull) - Vector3.forward * (.08f * push);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        bool right = Mathf.Abs(direction.x) > .02f ? direction.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .57f,
            renderer.transform.position, scale, null, new Vector2(.08f * push, -.10f * pull), flipX: right);
        return true;
    }
}
