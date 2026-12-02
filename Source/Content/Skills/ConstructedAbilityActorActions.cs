using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>正式战技从自己已经确认的时点选帧。技能照常处理位置与接触。</summary>
    private static void PublishActorAction(RunningCast running)
    {
        if (!running.BodyControlled || running.Source?.data?.id != running.SourceId) return;
        CompiledBodyAction body = running.Cast.Plan.Body;
        if (running.ActionPresentation == null && !running.ActionPresentationStarted)
        {
            running.ActionPresentationStarted = true;
            running.ActionPresentation = ActorActions.Begin(running.Source, SelectActorAction(running, body), running.Direction);
        }
        if (running.ActionPresentation == null) return;

        float age = running.Cast.Age;
        CompiledBodyStage stage = body.Stages[body.StageAt(age)];
        AbilityCastPhase phase = running.Cast.Phase;
        if (phase is AbilityCastPhase.Finished or AbilityCastPhase.Interrupted)
        {
            ReleaseActorAction(running);
            return;
        }
        float release = stage.From <= body.ActiveFrom ? body.ReleaseAt : stage.From;
        if (phase == AbilityCastPhase.Preparing)
            running.ActionPresentation.Set(ActorActionPhase.Prepare, Mathf.InverseLerp(0f, release, age), running.Direction);
        else if (phase == AbilityCastPhase.Recovering)
            running.ActionPresentation.Set(ActorActionPhase.Recover, Mathf.InverseLerp(stage.Until, body.Duration, age), running.Direction);
        else
            running.ActionPresentation.Set(ActorActionPhase.Act, Mathf.InverseLerp(release, stage.Until, age), running.Direction);
    }

    /// <summary>按实际作用和持物选择共用整身动作。</summary>
    private static ActorActionId SelectActorAction(RunningCast running, CompiledBodyAction body)
    {
        if (body.Guard.Enabled) return ActorActionId.Guard;
        if (body.Strike is { } strike && strike.Arc != 0f) return ActorActionId.Slash;
        if (body.Strike.HasValue && body.Part.Contact == BodyContactPart.Knee) return ActorActionId.Heavy;
        string group = running.Body.Weapon?.getAsset()?.group_id;
        if (group is "spear" or "staff") return ActorActionId.Thrust;
        if (group is "hammer" or "axe") return ActorActionId.Heavy;
        if (body.Construction.HasControlRelations) return ActorActionId.Carry;
        if (group != null || body.Part.IsOrgan) return ActorActionId.Slash;
        if (running.Movement != null) return ActorActionId.Dash;
        return ActorActionId.Unarmed;
    }

    /// <summary>旧施放收尾只能结束它自己的那次动画。</summary>
    private static void ReleaseActorAction(RunningCast running)
    {
        running.ActionPresentation?.Dispose();
        running.ActionPresentation = null;
    }
}
