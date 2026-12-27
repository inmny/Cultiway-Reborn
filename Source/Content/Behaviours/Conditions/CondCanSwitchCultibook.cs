using Cultiway.Content;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Utils;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours.Conditions;

/// <summary>
/// 检查是否应该转修功法
/// </summary>
public class CondCanSwitchCultibook : BehaviourActorCondition
{
    public override bool check(Actor pActor)
    {
        var ae = pActor.GetExtend();
        
        // 必须有主修功法才考虑转修
        var mainCultibook = ae.GetMainCultibook();
        if (mainCultibook == null) return false;
        
        if (ae.TryGetComponent(out ActorCultibookState state) && state.Notes?.Changed is > 0 &&
            GrowthOutlook.Today - state.Notes.Changed < 360) return false;
        bool reconsider = GrowthOutlook.Read(ae).Reconsider;
        if (!reconsider && ae.HasCultisys<Xian>() &&
            ae.GetCultisys<Xian>().wakan < ae.Base.stats[BaseStatses.MaxWakan.id] * .5f) return false;
        if (!reconsider && ae.GetMainCultibookMastery() > 80f &&
            new Core.FortuneSample(World.world.map_stats.life_dna, 0, pActor.id,
                (long)(GrowthOutlook.Today / Core.WorldCalendar.ShiftDays), 0x535749, 0).Unit() >= .3) return false;
        var best = ae.SelectBestCultibookToSwitch();
        if (best == null) return false;
        Autonomy.WorkClock.Propose(pActor, mainCultibook, best);
        return true;
    }
}
