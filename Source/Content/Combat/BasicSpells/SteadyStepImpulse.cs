using UnityEngine;

namespace Cultiway.Content.Skills;

internal static partial class ConstructedActorImpulse
{
    /// <summary>只读仍交给原版步进的贴地横推，取出这一次推力和它的实际横速。</summary>
    /// <param name="actor">当前人物。</param>
    /// <param name="motion">用来确认未被新推力替换的本次记录。</param>
    /// <param name="velocity">当前实际的世界横速。</param>
    internal static bool TryGetGroundPush(Actor actor, out Motion motion, out Vector2 velocity)
    {
        velocity = default;
        if (!motions.TryGetValue(actor.id, out motion) || motion.Body != null || motion.Radial || motion.Supported ||
            motion.SlideUntil <= World.world.getCurWorldTime() || motion.SlideUntil <= 0d ||
            !Matches(actor, motion) || actor.position_height > .0001f || actor.isFlying() || actor.velocity.z != 0f)
            return false;

        Vector3 speed = motion.Arc.Speed(motion.SampledAt - motion.StartedAt);
        velocity = new Vector2(speed.x, speed.y);
        return speed.z == 0f && velocity.sqrMagnitude > .000001f;
    }

    /// <summary>归还同一次横推占用的步进，沿用贴地滑动本来结束时的入口。</summary>
    /// <param name="actor">实际受术者。</param>
    /// <param name="expected">出手时确认的推力。</param>
    internal static bool TryEndGroundPush(Actor actor, Motion expected)
    {
        if (!TryGetGroundPush(actor, out Motion motion, out _) || motion != expected) return false;
        FinishSlide(actor);
        return true;
    }
}
