using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原版人物沿可走地面短跃，只在实际落脚时放出一次雷伤。</summary>
/// <param name="order">受理时交来的点位、倍率和世界许可。</param>
/// <param name="radiusScale">落脚时可震及的地面范围倍率。</param>
/// <param name="appearance">电枝张开和抬高时使用的外观曲线。</param>
/// <param name="targets">多脚之间共用的已受作用人物。</param>
internal static class ThunderStompCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderStomp", "artifact_atoms/thunder_pattern",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>点地登记、世界许可与实录共用的编号。</summary>
    internal const string AbilityId = "basic.thunder_stomp";

    /// <summary>一次灵力费用、点选距离和以真脚点量取的伤害半径。</summary>
    internal const float Cost = 5f, MinRange = 1.6f, Range = 2f, Radius = 1f;

    /// <summary>相对地面的跃起最高点和允许触及的敌人脚高，单位为地块。</summary>
    internal const float Peak = .55f;
    internal const float GroundReach = .25f;

    /// <summary>蓄力、低跃、回正和落地余形的世界秒数。</summary>
    internal const float Windup = .10f, FlightTime = .32f, Recovery = .15f, Fade = .22f;

    /// <summary>巨相的电枝完全退回地面所需的时间，人物仍按原时点归还控制。</summary>
    internal const float GrandFade = .49f;

    /// <summary>进入共同减伤流程前的基础雷伤。</summary>
    internal const float BaseDamage = 18f;

    /// <summary>支付前核对可起跳的站姿、点选距离和整条地面路线。</summary>
    /// <param name="source">实际要起跳的人物。</param>
    /// <param name="target">地图点和任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        source != null && CanTraverse(source, source.current_position, target);

    /// <summary>依照相同的短跃规则检查脚下或上一阵位出发的一段路线。</summary>
    /// <param name="source">实际要起跳的人物。</param>
    /// <param name="start">该段起跳的地图坐标。</param>
    /// <param name="target">该段落点和任务许可。</param>
    private static bool CanTraverse(Actor source, Vector2 start, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanHop(source) || source.position_height != 0f ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        float distance = (end - start).sqrMagnitude;
        const float precision = .0001f;
        return distance >= MinRange * MinRange - precision && distance <= Range * Range + precision &&
            RouteIsOpen(source, map, start, end, target.WorldScope);
    }

    /// <summary>起跳和腾空时都需保有自行移动的能力。高度由本招单独核对。</summary>
    /// <param name="actor">实际正在起跳的人物。</param>
    private static bool CanHop(Actor actor) =>
        actor?.data != null && actor.asset != null && actor.isAlive() && !actor.under_forces &&
        !actor.isInAir() && !actor.isInsideSomething() && !actor.is_unconscious && !actor.isImmovable() &&
        !actor.mustAvoidGround() && !actor.asset.is_boat && !actor.stats.hasTag(ActorControlTags.Staggered) &&
        !ConstructedActorImpulse.Owns(actor);

    /// <summary>沿用步法对地块、模型和权限的检查，腾空时也以地表高度查拦人屏障。</summary>
    /// <param name="actor">实际人物，用于体高和敌我检查。</param>
    /// <param name="map">本次施放所属地图。</param>
    /// <param name="from">已经通过检查的脚点。</param>
    /// <param name="to">本小段或整条路线的终点。</param>
    /// <param name="scope">可选的世界任务许可。</param>
    internal static bool RouteIsOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope)
    {
        if (!WindStepCast.GroundStepPathIsOpen(actor, map, from, to, scope, AbilityId)) return false;

        var terrain = ConstructedAbilityService.BodyTerrain;
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float bodyHeight = SpatialActorPose.Height(actor);
        if (BodyLocomotion.DestinationAllowed?.Invoke(end, bodyHeight) == false) return false;
        if (actor.position_height == 0f) return true;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        return ConstructedAbilityService.GroundMovementAllowed(actor, start, end, bodyHeight);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float time, bool launched, float landedAt,
        float height)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float lean = -.13f * load, squash = .22f * load;
        if (launched)
        {
            float lift = Mathf.Clamp01(height / Peak);
            lean = .10f + .22f * lift;
            squash = -.10f * lift;
        }
        if (landedAt >= 0f)
        {
            float recoil = 1f - Mathf.SmoothStep(0f, 1f, (time - landedAt) / Recovery);
            lean = .18f * recoil;
            squash = .32f * recoil;
        }

        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (shoulder * lean);
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -shoulder * squash),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }
}
