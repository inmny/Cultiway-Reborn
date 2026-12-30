using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>同时报价。两本仙法共用一个余额时按两份合计，另一系付不起仍可原样出招。</summary>
    internal static SkillCastPayment Pay(ActorExtend owner, string main, float cost, ref WayMatch match)
    {
        if (match.Bond != null && match.Second != null)
        {
            var payment = SkillCastPayment.TryBegin(owner, new[] { ConstructionResources.Resolve(main), match.Second },
                SkillCastResourceRequirementMode.AllOf, cost);
            if (payment != null) return payment;
            match = default;
        }

        return ConstructionResources.TryBegin(owner, main, cost);
    }

    /// <summary>只把已受理的本领写入本次法体，后续出手不会改动它。</summary>
    internal static SpellFlightArchive.Support Freeze(ActorExtend owner, WayMatch pair)
    {
        if (pair.Bond == null) return null;
        var gift = pair.Aid.Gift;
        // 合流后主路改变运转。琴的节律可以作用于剑、阵和丹火，阵地同样可以承载不同主术。
        if (pair.Bond.Depth >= 3 && pair.Lead.Gift == WayGift.Chorus) gift = WayGift.Chorus;
        return new SpellFlightArchive.Support
        {
            Payer = owner.Base.id, First = pair.Lead.Id, Second = pair.Aid.Id, Form = (int)gift, Depth = pair.Bond.Depth
        };
    }

    /// <summary>受理后才消耗余韵，取消预览不拨弦。</summary>
    internal static void Release(ActorExtend owner, WayMatch pair)
    {
        if ((pair.Lead.Line == PracticeLine.Strings || pair.Aid.Line == PracticeLine.Strings) &&
            PracticeResponse.Current(owner, out var voice) && voice.Reserve > 0) voice.Reserve--;
    }
}