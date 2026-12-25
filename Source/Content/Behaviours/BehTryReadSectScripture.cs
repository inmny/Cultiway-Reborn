using ai.behaviours;
using Cultiway.Content.Sects;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.Behaviours;

public class BehTryReadSectScripture : BehaviourActionActor
{
    public BehTryReadSectScripture() => land_if_hovering = true;

    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        if (!SectScriptureStudyService.TryStudy(pObject)) return BehResult.Stop;
        // 进入研读时才按当前世界日历换算一至三个月，避免沿用上一个世界的日长。
        pObject.timer_action = Cultiway.Const.TimeScales.SecPerMonth * Randy.randomFloat(1f, 3f) *
            Knowledge.Editions.Fraction(pObject, pObject.beh_book_target);
        return BehResult.Continue;
    }
}
