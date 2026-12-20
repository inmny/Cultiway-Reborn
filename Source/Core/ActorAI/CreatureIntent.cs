using System;
using UnityEngine;

namespace Cultiway.Core.ActorAI;

/// <summary>行动选择用到的身体能力。地面与空中共用目标和需要。</summary>
[Flags]
internal enum CreatureAbility : byte { None = 0, Fly = 1, Dive = 2, Project = 4, Rest = 8, Hunt = 16, Guard = 32 }

/// <summary>一次决定持续到收到新消息、动作结束或下一次感知。</summary>
internal enum CreatureIntent : byte { Roam, Approach, Withdraw, Rest, Dive, Strike, Follow, Investigate }

/// <summary>只含数值的本轮观察。工作线程不接触人物、动画或世界单例。</summary>
internal readonly struct CreatureNeeds(long id, int turn, CreatureAbility abilities, float health, float fatigue,
    Vector2? enemy, bool land, bool following, bool searching)
{
    /// <summary>先处理危险，再选择有射界的攻击。没有当前敌人时返回最后观察点或主人附近。</summary>
    internal CreatureIntent Choose()
    {
        if (enemy is { } gap)
        {
            if (health < .2f) return CreatureIntent.Withdraw;
            bool dive = (abilities & CreatureAbility.Dive) != 0;
            bool ready = dive && Mathf.Abs(gap.y) <= 1 && Mathf.Abs(gap.x) is >= 6 and <= 38;
            if (ready) return CreatureIntent.Dive;
            float reach = (abilities & CreatureAbility.Project) != 0 ? 2.5f : dive ? 8f : 1.2f;
            return gap.sqrMagnitude <= reach * reach && (land || !dive) ? CreatureIntent.Strike : CreatureIntent.Approach;
        }
        if (following && (abilities & CreatureAbility.Guard) != 0) return CreatureIntent.Follow;
        if (searching) return CreatureIntent.Investigate;
        var choice = new WorkChoice(id, turn);
        choice.Offer(nameof(CreatureIntent.Roam), 10);
        if (land && (abilities & CreatureAbility.Rest) != 0 && fatigue >= .8f)
            choice.Offer(nameof(CreatureIntent.Rest), (int)(fatigue * 44));
        return choice.Selected == nameof(CreatureIntent.Rest) ? CreatureIntent.Rest : CreatureIntent.Roam;
    }
}

/// <summary>只记最近一次真实观察。目标失去身份或离开本世界即遗忘。</summary>
internal sealed class CreatureMemory
{
    /// <summary>目标的持久身份。</summary>
    internal long Target;
    /// <summary>只存上一次实际观察到的位置。</summary>
    internal Vector2 Point;
    /// <summary>观察失效的当地时刻。</summary>
    internal double Until;
    /// <summary>本人的判断轮次。</summary>
    internal int Turn;
    /// <summary>本轮行动。</summary>
    internal CreatureIntent Intent;

    /// <summary>抵达旧点或超时后停止搜索。</summary>
    internal bool Remember(double now, Vector2 foot, long target, Vector2? seen, bool valid)
    {
        if (seen.HasValue)
        {
            Target = target;
            Point = seen.Value;
            Until = now + 2.5;
        }
        else if (!valid || now >= Until || (Point - foot).sqrMagnitude < 1f) Target = 0;
        Turn++;
        return Target != 0 && !seen.HasValue;
    }
}
