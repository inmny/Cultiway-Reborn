using ai.behaviours;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

/// <summary>
///     统一进阶行为。具体体系只声明过渡规则，行为本身不理解境界条件或奖励内容。
/// </summary>
public sealed class BehCultivationProgression : BehaviourActionActor
{
    /// <summary>执行本人优先的可调度进阶，并在大境界成功时增加升级幸福度。</summary>
    public override BehResult execute(Actor pObject)
    {
        var owner = pObject.GetExtend();
        if (ProgressionService.CanScheduleAny(owner)) Autonomy.Medicine.TryUse(owner, ActorJobs.CultivationProgression.id);
        var result = ProgressionService.TryAdvanceFirst(owner, Ways.Primary(owner));
        if (result.Code == ProgressionResultCode.MajorAdvanced)
        {
            pObject.changeHappiness(HappinessAssets.LevelUp.id);
        }
        return result.Code is ProgressionResultCode.PreparationStarted
            or ProgressionResultCode.ChallengeStarted
            or ProgressionResultCode.MinorAdvanced
            or ProgressionResultCode.MajorAdvanced
            or ProgressionResultCode.Synchronized
            or ProgressionResultCode.Transferred
            ? BehResult.Continue
            : BehResult.Stop;
    }
}
