using ai.behaviours;
using Cultiway.Content.Extensions;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

/// <summary>明确表示愿意合练或主动退回独修，施令和执行各核一次本人。</summary>
public sealed class BehSetResponse(bool join) : BehaviourActionActor
{
    /// <summary>没有相应功课或已经作过相同决定时不重复执行。</summary>
    internal static bool CanChoose(Actor actor, bool agree) =>
        actor != null && actor.TryGetExtend(out var owner) && PracticeResponse.Current(owner, out var study) &&
        owner.GetMainCultibook() != null && study.Choice != (agree ? 1 : -1);

    /// <summary>只记本人选择，不代替对方同意，也不产生余韵。</summary>
    public override BehResult execute(Actor actor)
    {
        if (!CanChoose(actor, join) || !PracticeResponse.Current(actor.GetExtend(), out var study)) return BehResult.Stop;
        study.Choice = join ? 1 : -1;
        return BehResult.Continue;
    }
}
