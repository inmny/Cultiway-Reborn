using ai;
using ai.behaviours;
using Cultiway.Content.FamilyFarming;

namespace Cultiway.Content.Behaviours;

/// <summary>农民每次只认领一个家庭农活或风车工位。</summary>
public sealed class BehPrepareFamilyFarm : BehCityActor
{
    /// <inheritdoc />
    public override BehResult execute(Actor pActor) => Begin(pActor);

    /// <summary>首次上工和连续工作走同一套认领、到场和计时规则。</summary>
    internal static BehResult Begin(Actor pActor)
    {
        if (FamilyFarmService.Prepare(pActor))
        {
            if (FamilyFarmService.OnSite(pActor))
            {
                pActor.punchTargetAnimation(pActor.beh_tile_target.posV3);
                pActor.timer_action = FamilyFarmService.RemainingWork(pActor);
            }
            else if (pActor.goTo(pActor.beh_tile_target) == ExecuteEvent.False)
            {
                FamilyFarmService.CannotReach(pActor);
                return BehResult.Stop;
            }
            return BehResult.Continue;
        }
        if (VillageDuties.VillageOccupationService.TrySeasonalSupport(pActor)) return BehResult.Continue;
        pActor.timer_action = System.Math.Min(2f, (float)(Core.WorldCalendar.ShiftDays * Core.WorldCalendar.DaySeconds)); return BehResult.Stop;
    }
}

/// <summary>劳动后结算材料、检查需求并继续下一轮，避免高倍速时多等几个画面帧。</summary>
public sealed class BehCompleteFamilyFarm : BehCityActor
{
    /// <summary>保持原有的生活需求检查和连续劳动次数上限。</summary>
    private readonly BehCheckNeeds needs = new(12);

    /// <inheritdoc />
    public override BehResult execute(Actor pActor)
    {
        float remaining = FamilyFarmService.RemainingWork(pActor);
        if (remaining > .00001f)
        {
            pActor.timer_action = remaining;
            return BehResult.RepeatStep;
        }
        if (FamilyFarmService.OnSite(pActor)) pActor.punchTargetAnimation(pActor.beh_tile_target.posV3);
        if (!FamilyFarmService.Complete(pActor)) return BehResult.Stop;
        if (needs.execute(pActor) != BehResult.Continue) return BehResult.Stop;
        // 原版 RestartTask 要到下一轮才重新领取工单。此处只接工，绝不提前执行下一次交付。
        pActor.ai.restarts++;
        return BehPrepareFamilyFarm.Begin(pActor) == BehResult.Continue ? BehResult.RepeatStep : BehResult.Stop;
    }
}
