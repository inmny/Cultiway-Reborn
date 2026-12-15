using Cultiway.Content.KnightCombat;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>最后一段收势时，允许战术系统预选，不提前交还控制或出手。</summary>
    internal static event System.Action<Actor, long> Recovering;

    /// <summary>正式战技从自己已经确认的时点选帧。技能照常处理位置与接触。</summary>
    private static void PublishActorAction(RunningCast running)
    {
        if (!running.BodyControlled || running.Source?.data?.id != running.SourceId) return;
        AbilityCast cast = running.Cast;
        if (!cast.ControlsBody)
        {
            ReleaseActorAction(running);
            return;
        }

        // 先取执行器确认的段次。结果收势可能提前开始，此时后面原定的窗口不再切换动作。
        CompiledBodyAction body = cast.Plan.Body;
        int index = cast.BodyStage;
        CompiledBodyStage stage = body.Stages[index];
        if (running.PresentedBodyStage != index)
        {
            ActorActionId id = stage.ActorAction ?? SelectActorAction(running, body);
            if (running.PresentedBodyStage < 0)
                running.ActionPresentation = ActorActions.Begin(running.Source, id, running.Direction);
            else running.ActionPresentation?.SetStyle(id);
            running.PresentedBodyStage = index;
        }
        if (running.BodyLease != null) running.BodyLease.Interruptible = cast.Phase != AbilityCastPhase.Recovering;
        running.BodyLease?.SetStability(cast.Phase is not (AbilityCastPhase.Preparing or AbilityCastPhase.Recovering),
            body.Guard.Enabled || running.Movement != null);
        ActorAction action = running.ActionPresentation;
        if (action == null) return;

        Vector2 direction = ActionDirection(cast, action.Clip, running.Direction);
        float age = cast.Age;
        float release = index == 0 ? body.ReleaseAt : stage.From;
        AbilityCastPhase phase = cast.Phase;
        if (phase == AbilityCastPhase.Preparing)
            action.Set(ActorActionPhase.Prepare, Mathf.InverseLerp(0f, release, age), direction);
        else if (phase == AbilityCastPhase.Recovering)
        {
            float from = cast.BodyResponse?.At ?? stage.Until;
            float until = cast.BodyResponse.HasValue || index == body.StageCount - 1 ? cast.BodyUntil : body.Stages[index + 1].From;
            float hold = cast.BodyStageHadContact || cast.BodyResponse.HasValue
                ? 0f : Mathf.Min(action.Clip.MissHold, (until - from) * .5f);
            if (age < from + hold) action.Set(ActorActionPhase.Act, 1f, direction);
            else
            {
                action.Set(ActorActionPhase.Recover, Mathf.InverseLerp(from + hold, until, age), direction);
                if (index == body.StageCount - 1 || cast.BodyResponse.HasValue)
                    Recovering?.Invoke(running.Source, running.Id);
            }
        }
        else if (cast.BodyStageHadContact && action.Clip.ContactPose.HasValue)
            action.Set(ActorActionPhase.Contact, 1f, direction);
        else action.Set(ActorActionPhase.Act, Mathf.InverseLerp(release, stage.Until, age), direction);
    }

    /// <summary>地图与演武共用发力方向。扫击跟随当前扫角，其余动作保留锁定方向。</summary>
    internal static Vector2 ActionDirection(AbilityCast cast, ActorActionClip clip, Vector2 locked)
    {
        if (!clip.FollowsAim || cast.BodyPose is not { } pose) return locked;
        var body = cast.Plan.Body;
        return body.AimFromFootwork || body.Strike is { Arc: not 0f }
            ? pose.EffectorRotation * Vector3.forward
            : pose.Forward;
    }

    /// <summary>按实际作用和持物选择共用整身动作。</summary>
    private static ActorActionId SelectActorAction(RunningCast running, CompiledBodyAction body)
    {
        if (body.Guard.Enabled) return ActorActionId.Guard;
        if (body.Strike is { } strike && strike.Arc != 0f) return ActorActionId.Slash;
        if (body.Strike.HasValue && body.Part.Contact == BodyContactPart.Knee) return ActorActionId.Heavy;
        string group = running.Body.Weapon?.getAsset()?.group_id;
        var profile = WeaponCombatProfile.For(group);
        if (profile.LongGrip) return ActorActionId.Thrust;
        if (profile.Impact || profile.Art == "axe") return ActorActionId.Heavy;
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
