using ai.behaviours;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours.Apprentices;

/// <summary>
/// AI行为：跟随师傅修炼
/// </summary>
public class BehFollowMaster : BehaviourActionActor
{
    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        var ae = pObject.GetExtend();
        var master = ae.GetMaster();
        
        if (master.isRekt())
        {
            return BehResult.Stop;
        }
        var master_ae = master.GetExtend();
        
        // 检查师傅是否在修炼
        if (!IsMasterCultivating(master_ae))
        {
            return BehResult.Stop;
        }
        
        // 跟随师傅
        var distance = Toolbox.DistTile(pObject.current_tile, master.current_tile);
        if (distance > 3)
        {
            Autonomy.WorkClock.End(pObject);
            pObject.goTo(master.current_tile);
            return BehResult.RepeatStep;
        }
        
        if (!ae.HasCultisys<Xian>()) return BehResult.Continue;
        var result = BehXianCultivate.Meditate(pObject, this, Libraries.CultivationActivityKind.Meditation);
        if (result == BehResult.Continue) ae.AddIntimacy(.1f);
        return result;
    }

    /// <summary>只有师父正在闭关时，弟子才能一起打坐。</summary>
    private static bool IsMasterCultivating(ActorExtend master) =>
        master.HasCultisys<Xian>() && (master.Base.ai.task == ActorTasks.DailyXianCultivate ||
                                     master.Base.ai.task == ActorTasks.DailyEnvironmentalCultivate);
}
