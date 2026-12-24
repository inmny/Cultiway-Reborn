using System;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using UnityEngine;

namespace Cultiway.Core.Combat.Tactical;

/// <summary>交手者亲见的阶段，以及正式入口已经受理的决定。</summary>
public enum CombatExchangeKind
{
    /// <summary>看见这一段起手。</summary>
    Observed,
    /// <summary>已经受理步法。</summary>
    StepStarted,
    /// <summary>已按原版规则选定即时防守。</summary>
    NativeDefense,
    /// <summary>这一段的实际作用窗口关闭。</summary>
    WindowClosed,
    /// <summary>从当前落点另起一招成功。</summary>
    CounterStarted,
    /// <summary>第三人实际扣去守方生命，当前来招的机会已清除。</summary>
    ThirdPartyHit
}

/// <summary>同一作用段可同时产生多种结果。</summary>
[Flags]
public enum CombatExchangeResult
{
    /// <summary>尚无这些结果。</summary>
    None = 0,
    /// <summary>起手时对手站在亮出的攻击路径内。</summary>
    InPath = 1,
    /// <summary>窗口收束时原目标已经离开原路径。</summary>
    LeftPath = 2,
    /// <summary>实际碰到原目标，包括被其近身防守接住。</summary>
    TargetContact = 4,
    /// <summary>实际攻击被格挡或偏转。</summary>
    Blocked = 8,
    /// <summary>这一段碰到了其他人物。</summary>
    OtherContact = 16,
    /// <summary>这一段碰到了地形或建筑。</summary>
    Terrain = 32,
    /// <summary>这一段碰到了另一招。</summary>
    Clash = 64,
    /// <summary>攻击提前中断或失去承托。</summary>
    Interrupted = 128
}

/// <summary>在正式实战中按施放、段次和人物对照位置与受理结果。</summary>
public readonly struct CombatExchangeObservation
{
    /// <summary>被观察的施放、攻击者和直接受威胁者。</summary>
    public readonly long CastId, SourceId, ObserverId;
    /// <summary>实际打断守方机会的第三人，其他事件为零。</summary>
    public readonly long ThirdPartyId;
    /// <summary>从零开始的作用段次。</summary>
    public readonly int Stage;
    /// <summary>已确认的事件与累计结果。</summary>
    public readonly CombatExchangeKind Kind;
    /// <summary>该段至今已经确认的结果。</summary>
    public readonly CombatExchangeResult Result;
    /// <summary>实际世界时点、攻击窗口开始和机会截止。</summary>
    public readonly double WorldTime, ActiveFrom, Until;
    /// <summary>当前双方脚点及受理时瞄准的地点。</summary>
    public readonly Vector2 SourcePosition, ObserverPosition, Aim;
    /// <summary>攻击者亮出的方向。</summary>
    public readonly Vector2 Direction;
    /// <summary>侧移、即时防守或回手实际选中的招式。</summary>
    public readonly string AbilityId;

    /// <summary>在对应时点复制数据，录像订阅者无需持有运行中的人物。</summary>
    internal CombatExchangeObservation(CombatExchange window, CombatExchangeKind kind, double now, string ability, Vector2 aim, long thirdPartyId)
    {
        CastId = window.CastId; Stage = window.Stage; SourceId = window.SourceId; ObserverId = window.ObserverId;
        Kind = kind; Result = window.Result; WorldTime = now; ActiveFrom = window.ActiveFrom; Until = window.Until;
        SourcePosition = window.SourceFoot ?? window.Source.current_position;
        ObserverPosition = window.ObserverFoot ?? window.Observer.current_position;
        Direction = window.Direction; AbilityId = ability; Aim = aim; ThirdPartyId = thirdPartyId;
    }
}

/// <summary>一次受理的来招在一个实际作用段内留下的观察。</summary>
internal sealed class CombatExchange(long castId, int stage, Actor source, Actor observer, Vector2 direction,
    double activeFrom, double until, CombatExchangePath path)
{
    /// <summary>独立战场中的真实脚点，主世界直接读取人物。</summary>
    internal Vector2? SourceFoot, ObserverFoot;
    /// <summary>当初的施放及双方身份。</summary>
    internal readonly long CastId = castId, SourceId = source.id, ObserverId = observer.id;
    /// <summary>实际作用段次。</summary>
    internal readonly int Stage = stage;
    /// <summary>可见的来源与直接受威胁者。</summary>
    internal readonly Actor Source = source, Observer = observer;
    /// <summary>已亮出的方向与实际起效时点。</summary>
    internal readonly Vector2 Direction = direction;
    /// <summary>攻击首次能够接触的世界时点。</summary>
    internal readonly double ActiveFrom = activeFrom;
    /// <summary>用亮出的攻击形状判断一个脚点是否在原路径内。</summary>
    internal bool InPath(Vector2 point) => path.Contains(point);
    /// <summary>起手时截至作用末端，关闭后截至下段开始或收势结束。</summary>
    internal double Until = until;
    /// <summary>守方下一次可作决定的时点。</summary>
    internal double DecideAt;
    /// <summary>这一段实际收束、防守已付费或守方已评估过侧移。</summary>
    internal bool Closed, Defended, ConsideredStep;
    /// <summary>独立飞行的来招不会让攻击者保持近战收势。近战则等实际动作窗口结束再回手。</summary>
    internal bool IndependentAttack;
    /// <summary>只由正式时点和实际接触追加的结果。</summary>
    internal CombatExchangeResult Result;
}

/// <summary>冻结这一段亮出的攻击路径及守方身体的上下界，脚点改变时只重算距离。</summary>
internal readonly struct CombatExchangePath
{
    /// <summary>徒手攻击从起点经中点到末端，直线攻击只检查首末一段。</summary>
    private readonly Vector3 start, middle, end;
    /// <summary>攻守半径之和的平方及目标身体竖轴的上下端。</summary>
    private readonly float radiusSquared, bottom, top;
    /// <summary>横扫分两段，握持器物则使用真实冻结形状。</summary>
    private readonly bool curved;
    /// <summary>器物和其他复杂动作仍保留每对形状的实际扫掠。</summary>
    private readonly (AbilityCapsule From, AbilityCapsule To)[] sweeps;
    /// <summary>复杂形状与守方竖轴做接触判断时使用的人物半径。</summary>
    private readonly float targetRadius;

    /// <summary>从实际球心路径或兵器形状以及原目标身体建立一次观察。</summary>
    internal CombatExchangePath(in AbilityCapsule target, Vector3 start = default, Vector3 middle = default,
        Vector3 end = default, float width = 0f, bool curved = false, (AbilityCapsule, AbilityCapsule)[] sweeps = null)
    {
        this.start = start; this.middle = middle; this.end = end; this.curved = curved; this.sweeps = sweeps;
        bottom = target.A.z; top = target.B.z; targetRadius = target.Radius;
        float radius = width + targetRadius + .00001f; // 与共同接触判断的表面误差一致。
        radiusSquared = radius * radius;
    }

    /// <summary>徒手的球沿线段移动，只需求路径与竖直身体轴之间的最短距离。</summary>
    internal bool Contains(Vector2 point)
    {
        Vector3 a = new(point.x, point.y, bottom), b = new(point.x, point.y, top);
        if (sweeps == null)
            return curved ? Within(start, middle, a, b) || Within(middle, end, a, b) : Within(start, end, a, b);
        var receiver = new AbilityCapsule(0, a, b, targetRadius, null);
        foreach (var pair in sweeps)
            if (AbilityPairSweep.Find(pair.From, pair.To, receiver, receiver, out _, out _, out _)) return true;
        return false;
    }

    /// <summary>不推进时间，只比较两条有限线段的最近距离。</summary>
    private bool Within(Vector3 from, Vector3 to, Vector3 a, Vector3 b)
    {
        AbilityPairSweep.Closest(from, to, a, b, out var attack, out var target);
        return (attack - target).sqrMagnitude <= radiusSquared;
    }
}

/// <summary>能力提供自己的真实侧移路线，战术层负责选择与受理。</summary>
internal interface ICombatStepRoute
{
    /// <summary>只读已学招式的配方，不检查资源或脚点。</summary>
    bool HasStepRoute(ActiveAbilityHandle handle);

    /// <summary>按战术站位和可见来招取得实际点选、预计落脚和时点。</summary>
    bool TryPlanStep(Actor actor, ActiveAbilityHandle handle, Vector2 goal, CombatExchange window,
        double now, out CombatStep step, SubWorlds.Runtime.SubWorldCombat scene, SubWorlds.Runtime.SubWorldCombat.Fighter body);
}

/// <summary>仅对能估计实际出手时间的招式参加短暂的收势回手选择。</summary>
internal interface ICombatCounterTiming
{
    /// <summary>从当前脚点针对这个目标出手所需世界秒数，不可用时返回无穷大。</summary>
    float CounterSeconds(ActiveAbilityHandle handle, Actor target);
}
