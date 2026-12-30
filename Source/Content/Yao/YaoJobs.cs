using Cultiway.Abstract;
using Cultiway.Content.Behaviours.Conditions;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>妖兽日常工作的选择器与任务编排。</summary>
public partial class ActorJobs
{
    /// <summary>妖兽日常工作：按优先级执行进阶、吞食、休整与巡行。</summary>
    public static ActorJob YaoLife { get; private set; }

    private static void InitYaoJobs()
    {
        YaoLife.addTask(ActorTasks.YaoProgression.id);
        YaoLife.addCondition(new CondHasYao());
        YaoLife.addCondition(new CondYaoCanProgress());

        YaoLife.addTask(ActorTasks.YaoDevour.id);
        YaoLife.addCondition(new CondHasYao());

        YaoLife.addTask(ActorTasks.YaoMeditate.id);
        YaoLife.addCondition(new CondYaoPowerLow());

        YaoLife.addTask(ActorTasks.RandomMove.id);
        YaoLife.addTask(ActorTasks.EndJob.id);
        ActorJobSelectionRegistry.Register(TrySelectYaoJob, 800);
    }

    /// <summary>妖身可以轮换已经入门的功课。入妖的人保持城中岗位，兽主不会代替灵兽找饵。</summary>
    private static bool TrySelectYaoJob(Actor actor, ref string jobId)
    {
        var owner=actor.GetExtend();
        if (!owner.HasCultisys<Yao>()) return false;
        if(!YaoBeasts.SpiritBond.IsKeeper(actor))YaoBeasts.SpiritBond.Visit(actor);
        if (actor.asset.civ && (actor.has_attack_target || actor.city?.isInDanger()==true || actor.isHungry()))return false;
        if (Ways.Mixed(owner))
        {
            if(ProgressionService.CanScheduleAny(owner))
            {
                jobId=CultivationProgression.id;
                return true;
            }
            long month=WorldCalendar.MonthIndex(World.world.getCurWorldTime())+actor.id;
            bool alternate=month%3==0;
            if (actor.asset.civ)
            {
                var yao=owner.GetCultisys<Yao>();
                if(!alternate || Ways.Preference(owner,Cultisyses.Yao)<0 ||
                   yao.yao_power>=actor.stats[BaseStatses.MaxYaoPower.id]*.95f)return false;
            }
            else if (alternate)
            {
                var path=Ways.NextOutside(owner);
                if(path!=null){jobId=path;return true;}
            }
        }
        jobId = YaoLife.id;
        return true;
    }
}
