using System.Linq;
using Cultiway.Content.Artifacts;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>把人物与环境地点转换成同一份实际施放输入，不制造代替地点的人物。</summary>
public sealed partial class ActionSimulation
{
    /// <summary>召唤或器灵可代施构造，身体动作和握持实物仍由真实操作者执行。</summary>
    /// <param name="plan">已经编译的能力。</param>
    private static bool AllowsArtifactCasting(CompiledAbility plan) =>
        plan.Body == null && plan.Binding?.Anchor != AbilityAnchor.Carrier;

    /// <summary>先检查自己的能力，再检查与当下实际召唤者或器灵主人共用的能力。</summary>
    /// <param name="caster">当前请求主体。</param>
    /// <param name="handle">当前能力及授予来源。</param>
    /// <param name="context">经过校验的归属和空间来源。</param>
    /// <param name="plan">正式编译后的计划。</param>
    private static bool TryResolveUseContext(ActorExtend caster, ActiveAbilityHandle handle,
        out SkillCasterContext context, out CompiledAbility plan)
    {
        context = default;
        plan = null;
        if (handle.ProviderId != ProviderId || !ActionLessons.Contains(handle.EntryId)) return false;
        plan = ActionLessons.PlanFor(handle.EntryId);
        if (ActionLessons.Knows(caster, handle.EntryId) && (plan.Binding?.Anchor == AbilityAnchor.Carrier
                ? ConstructedArtifactCarrier.Equipped(caster).Contains(handle.Source) : handle.Source == caster.E))
        {
            context = SkillCasterContextService.Resolve(caster);
            return context.IsValid;
        }
        if (!AllowsArtifactCasting(plan) || !ArtifactCastingLink.TryResolve(caster, out ArtifactCastingLink link) ||
            handle.Source != link.Owner.E || !ActionLessons.Knows(link.Owner, handle.EntryId)) return false;
        var original = SkillCasterContextService.Resolve(link.Owner);
        if (!original.IsValid) return false;
        context = new SkillCasterContext(link.Owner, caster, original.EffectScale, hasPhysicalBody: false);
        return true;
    }

    /// <summary>在正式使用边界解析选择，人物采用共同时间姿态，地点保持受理时的位置。</summary>
    /// <param name="caster">实际施法者。</param>
    /// <param name="plan">已经编译的选择与作用规则。</param>
    /// <param name="target">统一主动入口传入的选择。</param>
    /// <param name="actor">需要跟随的真实人物，地点为空。</param>
    /// <param name="point">共同地图坐标及离地高度。</param>
    /// <param name="height">人物实际体高，地点为零。</param>
    /// <param name="explicitReactionTarget">原反应已由事件点名，只校验这一个人物的生命和身份。</param>
    /// <param name="self">直接施放时「本人」实际指向的人物。旧来源沿其原有目标。</param>
    private static bool TryResolveUseTarget(ActorExtend caster, CompiledAbility plan,
        in ActiveAbilityTarget target, out Actor actor, out Vector3 point, out float height,
        bool explicitReactionTarget = false, Actor self = null)
    {
        actor = null;
        point = target.Position;
        height = 0f;
        ActiveAbilityTargetMode mode = plan.Use.Target;
        if (mode == ActiveAbilityTargetMode.Self)
        {
            if (caster == null) return false;
            actor = self ?? caster.Base;
        }
        else if (mode == ActiveAbilityTargetMode.Object ||
                 mode == ActiveAbilityTargetMode.ObjectOrPoint && target.Object != null)
        {
            if (target.Object == null || target.Object.isRekt() || !target.Object.isActor()) return false;
            actor = target.Object.a;
            if (explicitReactionTarget && plan.Impact.SelectedTargetOnly)
            {
                if (!actor.isAlive() || !actor.hasHealth()) return false;
            }
            else if (!MatchesUseActor(caster, plan, actor, target.AttackKingdom)) return false;
        }

        if (actor != null)
        {
            StartingPose(actor, out point, out height);
            return true;
        }

        // 地点可没有活体；地图边界和非数值只在接受外部选择时检查。
        return !float.IsNaN(point.x) && !float.IsNaN(point.y) && !float.IsNaN(point.z) &&
               !float.IsInfinity(point.x) && !float.IsInfinity(point.y) && !float.IsInfinity(point.z) &&
               World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) != null;
    }

    /// <summary>正式选人和预览目录使用同一人物关系，不需要先采集姿态。</summary>
    /// <param name="caster">实际施法者。</param><param name="plan">已编译规则。</param>
    /// <param name="actor">待选人物。</param><param name="attackKingdom">正式出手可指定的阵营。</param>
    private static bool MatchesUseActor(ActorExtend caster, CompiledAbility plan, Actor actor, Kingdom attackKingdom) =>
        actor != null && !actor.isRekt() && actor.isAlive() && actor.hasHealth() &&
        (caster != null ? SkillTargetRelationResolver.Matches(plan.Impact.Targets, caster.Base, actor, attackKingdom) : plan.Impact.SelectedTargetOnly);

}
