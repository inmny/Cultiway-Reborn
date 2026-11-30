using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从站稳的脚点抛出金索，钉地并拉紧后沿直线迈到点选处。</summary>
/// <param name="order">点选的地图坐标和任务许可。</param>
/// <param name="appearance">金索的外观倍率和展开时间。</param>
internal static class GrappleStepCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GrappleStep", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>基础法术登记、地面许可和事件记录共用的编号。</summary>
    internal const string AbilityId = "basic.grapple_step";

    /// <summary>受理时由基础法术入口支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>从真实脚点到点选坐标的最短和最长距离，单位为地块。</summary>
    internal const float MinRange = 1.2f, Range = 2.4f;

    /// <summary>容许地图坐标相减时的舍入误差，避免恰好在距离边界的点选被拒绝。</summary>
    private const float PointPrecision = .0001f;

    /// <summary>收身、出索、拉紧、掠行与收索各自所需的世界秒数。</summary>
    internal const float Windup = .07f, CastTime = .11f, TightenTime = .08f, StepTime = .26f, RecoverTime = .14f;

    /// <summary>支付前检查站姿、点地距离及整段地面路线。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">玩家选定的坐标和任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        source != null && CanTraverse(source, source.current_position, target);

    /// <summary>以给定脚点为起点，检查钉索点是否也是实际可达的脚点。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="from">这一段实际或计划的起点。</param>
    /// <param name="target">作为钉索点和落脚点的坐标，以及任务许可。</param>
    internal static bool CanTraverse(Actor source, Vector2 from, in ActiveAbilityTarget target, string ability = AbilityId)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || !CanStand(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 end = target.Position;
        float distance = (end - from).magnitude;
        return distance >= MinRange - PointPrecision && distance <= Range + PointPrecision &&
            WindStepCast.GroundStepPathIsOpen(source, map, from, end, target.WorldScope, ability);
    }

    /// <summary>沿用地面步法的站稳条件，外来推动时把人物交还给原控制。</summary>
    /// <param name="actor">实际施术者。</param>
    private static bool CanStand(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float load, float brace, float drive, float brake)
    {
        if (renderer.sprite == null) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .62f;
        Vector2 shift = forward * (shoulder * (.32f * drive + .11f * brake - .15f * load - .18f * brace));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * (.14f * load + .08f * brace + .12f * brake)),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }
}
