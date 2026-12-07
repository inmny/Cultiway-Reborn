using Cultiway.Content.Combat;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>按招式实际作用选择身位，不指定前招或后招的编号。</summary>
internal enum KnightManeuver
{
    None, Point, Flurry, Sweep, Charge, Lift, Ground, Turn, Guard, Cover, Bash, Pull, Heavy, Retreat, Shot, Fan, LongShot,
    RushStop, CloseSweep, Skyfall, Withdraw, CheckAdvance, Intercept, Advance, Split, Counter, Whirl,
    StrafeShot, PursuitShot, PulseShot, LaneShot, VaultShot, RainShot
}

/// <summary>一次战技可用的起手距离和主要作用，由招式自己提供。</summary>
internal readonly struct KnightManeuverUse(KnightManeuver motion, float min, float range,
    bool readsWindup = false, bool choosesOpenSide = false)
{
    /// <summary>动作主要用途。</summary>
    internal readonly KnightManeuver Motion = motion;
    /// <summary>实际起手距离，最大值为零时沿用当前武器的基础近战距离。</summary>
    internal readonly float Min = min, Range = range;
    /// <summary>架锋等防御留意实际来击，带长横步的动作优先查看空侧。</summary>
    internal readonly bool ReadsWindup = readsWindup, ChoosesOpenSide = choosesOpenSide;
}

/// <summary>用实际目标和已有脚法选可以站稳的落脚方向。</summary>
internal static class KnightFootwork
{
    /// <summary>预测已制作步法的末步。接续可在起势前段多走一点，各段仍走正式碰撞。</summary>
    internal static bool TryPlan(Actor actor, Actor target, KnightTechniqueAsset technique, KnightManeuverUse use,
        bool linked, Vector2 carriedDirection, int openSide, out bool mirror, out Vector2 lead, out Vector2 landing)
    {
        mirror = false;
        lead = default;
        var path = technique.ActiveUse.ConstructionFor(actor.getWeaponAsset()?.group_id)?.Body?.Construction;
        var keys = path?.Footwork?.Keys;
        Vector2 start = actor.current_position;
        landing = start;
        Vector2 delta = target.current_position - start;
        float distance = delta.magnitude;
        Vector2 forward = delta.normalized;
        Vector2 side = new(forward.y, -forward.x);
        Vector2 ahead = default, across = default;
        float height = SpatialActorPose.Height(actor);
        float scale = path?.FootworkTargetDistance > 0f ? Mathf.Min(distance, path.FootworkTargetDistance) : height;
        if (keys is { Length: > 1 } && keys[keys.Length - 1].Point is { Length: >= 2 } point)
        {
            ahead = forward * (point[0] * scale);
            across = side * (point[1] * height);
        }
        // 有明确转进空间时，从前一招实际余势一侧切过去。盾护援侧步还要留在来势和友军之间。
        int coverSide = use.Motion == KnightManeuver.Cover ? CoverSide(actor, target, side, ahead, across) : 0;
        if (coverSide != 0) openSide = coverSide;
        bool preferMirror = across.sqrMagnitude > .001f && (openSide != 0
            ? Vector2.Dot(across, side) * openSide < 0f
            : linked && use.Motion != KnightManeuver.Cover && Vector2.Dot(across, carriedDirection) < -.04f);
        Vector2 extra = linked ? FollowLead(use.Motion, distance, forward, ahead.magnitude) : default;
        if (keys == null && extra == Vector2.zero) return true;
        if (Check(preferMirror, extra, out landing)) { mirror = preferMirror; lead = extra; return true; }
        if (across.sqrMagnitude > .001f && Check(!preferMirror, extra, out landing))
        { mirror = !preferMirror; lead = extra; return true; }
        if (extra == Vector2.zero) return false;
        if (Check(preferMirror, Vector2.zero, out landing)) { mirror = preferMirror; return true; }
        if (across.sqrMagnitude <= .001f || !Check(!preferMirror, Vector2.zero, out landing)) return false;
        mirror = !preferMirror;
        return true;

        bool Check(bool other, Vector2 step, out Vector2 end)
        {
            end = start;
            if (keys == null)
            {
                end += step;
                return KnightTechniqueRuntimeService.IsStraightPathClear(start, end);
            }
            foreach (var key in keys)
            {
                // 补出的半步随原步法展开。各折点都得可落脚，不能用总直线跳过转角。
                Vector2 next = start + forward * (key.Point[0] * scale) +
                    side * (key.Point[1] * height * (other ? -1f : 1f)) +
                    step * Mathf.Clamp01(key.At / .18f);
                if (!KnightTechniqueRuntimeService.IsStraightPathClear(end, next)) return false;
                end = next;
            }
            return true;
        }
    }

    /// <summary>追击的额外踏步按剩余距离限制，近身重招和枪的长位移沿各自原有落点。</summary>
    private static Vector2 FollowLead(KnightManeuver motion, float distance, Vector2 forward, float travel)
    {
        if (motion == KnightManeuver.Retreat) return -forward * .38f;
        float burst = motion switch
        {
            KnightManeuver.Sweep => .44f, KnightManeuver.Point => .28f, KnightManeuver.Pull => .28f,
            KnightManeuver.Bash => .52f, KnightManeuver.Heavy => .36f, KnightManeuver.Flurry => .28f, _ => 0f
        };
        return forward * Mathf.Min(burst, Mathf.Max(0f, distance - travel - .50f));
    }

    /// <summary>友军正在受威胁，且盾手确实能斜步插到对方身前。</summary>
    internal static bool CanCoverAlly(Actor source, Actor enemy)
    {
        BaseSimObject ally = enemy.attack_target;
        if (ally.isRekt() || ally == source || !ally.isActor() ||
            !Core.Skills.Effects.SkillTargetRelationResolver.IsFriendly(source, ally)) return false;
        Vector2 start = enemy.current_position;
        Vector2 incoming = ally.current_position - start;
        if (incoming.sqrMagnitude < .02f || incoming.sqrMagnitude > 12.25f) return false;
        Vector2 shield = Vector2.MoveTowards(source.current_position, start, .55f * SpatialActorPose.Height(source));
        float along = Vector2.Dot(shield - start, incoming) / incoming.sqrMagnitude;
        return along is > 0f and < 1f && (shield - start - incoming * along).sqrMagnitude < .7f * .7f;
    }

    /// <summary>侧跨护援时选更接近真实来势路线的末脚，其他情况下沿用共用空位。</summary>
    private static int CoverSide(Actor source, Actor enemy, Vector2 side, Vector2 ahead, Vector2 across)
    {
        if (across.sqrMagnitude < .001f || !CanCoverAlly(source, enemy)) return 0;
        Vector2 incoming = enemy.attack_target.current_position - enemy.current_position;
        Vector2 projected = (Vector2)source.current_position + ahead - enemy.current_position;
        float along = Mathf.Clamp01(Vector2.Dot(projected, incoming) / incoming.sqrMagnitude);
        return Vector2.Dot(incoming * along - projected, side) >= 0f ? 1 : -1;
    }
}
