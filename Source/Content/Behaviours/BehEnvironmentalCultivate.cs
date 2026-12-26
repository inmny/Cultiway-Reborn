using ai.behaviours;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours;

/// <summary>在选定地块持续分派主修功法的环境修炼结算。</summary>
public sealed class BehEnvironmentalCultivate : BehaviourActionActor
{
    /// <summary>环境条件由功法复查，离开对应功法时停止这一段计时。</summary>
    [Hotfixable]
    public override BehResult execute(Actor pActor)
    {
        var owner = pActor.GetExtend();
        var rule = owner.GetMainCultibook()?.GetCultivateMethod()?.EnvironmentRule;
        if (rule != null && (CultivationEnvironmentService.CanMeditateOutside(pActor, pActor.current_tile) ||
            CultivationEnvironmentService.IsCandidateUsable(owner, rule, pActor.current_tile)))
            return BehXianCultivate.Meditate(pActor, this, CultivationActivityKind.EnvironmentalMeditation);
        Autonomy.WorkClock.End(pActor);
        return BehResult.Continue;
    }
}
