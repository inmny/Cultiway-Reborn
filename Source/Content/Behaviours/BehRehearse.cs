using ai.behaviours;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Systems.Render;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Behaviours;

/// <summary>用当前功课的手法自娱一段。离屏同样占用时间，绝不提交修炼或熟练度。</summary>
public sealed class BehRehearse : BehaviourActionActor
{
    /// <summary>下令和真正开始时都核对当前所修。</summary>
    internal static bool CanPlay(Actor actor) => actor != null && actor.TryGetExtend(out var owner) &&
        owner.HasCultisys<Xian>() && CultivateMethods.Active(owner)?.Rhythm != null;

    /// <summary>与行功共用常驻身法的动作入口。</summary>
    public override BehResult execute(Actor actor)
    {
        if (!CanPlay(actor)) return BehResult.Stop;
        RealmDisplayRenderSystem.Exert(actor);
        actor.timer_action = 1.45f;
        return BehResult.Continue;
    }
}
