using System;

namespace Cultiway.Core.Combat;

/// <summary>标识一次伤害属于主动伤害还是由其他效果派生的二次反应伤害。</summary>
public enum DamageOrigin : byte
{
    /// <summary>普通攻击、主动技能或其他允许继续触发被动效果的主伤害。</summary>
    Primary,

    /// <summary>反击、持续伤害和追加伤害等不应再次触发同类被动的二次伤害。</summary>
    Reaction,
}

/// <summary>
/// 保存当前实际受击结算栈的伤害来源类别和跨事件外部作用域。
/// 来源必须在事件出队并调用 <see cref="ActorExtend.GetHit"/> 时建立，不能只包围事件入队。
/// </summary>
public static class DamageResolutionContext
{
    [ThreadStatic]
    private static DamageOrigin currentOrigin;

    [ThreadStatic]
    private static int depth;

    [ThreadStatic]
    private static long currentSourceScopeId;

    /// <summary>当前近战确认允许立即结算的一次原目标，领取后立即清空。</summary>
    [ThreadStatic]
    private static long immediateTargetId;

    /// <summary>当前原版攻击只允许原目标领取一次结果观察。</summary>
    [ThreadStatic]
    private static DamageObservation observation;

    /// <summary>领取结果后仍保留本次攻击的来源，直到原版处理完同击的推力。</summary>
    [ThreadStatic]
    private static bool observationClaimed;

    /// <summary>查询当前原版命中是否由这一次构造接触负责。</summary>
    internal static DamageObservation ForAttack(long source, long target) =>
        observation != null && observation.Source == source && observation.Target == target ? observation : null;

    /// <summary>当前结算栈的伤害来源；没有活动结算时返回主动伤害。</summary>
    public static DamageOrigin CurrentOrigin => depth > 0 ? currentOrigin : DamageOrigin.Primary;

    /// <summary>当前是否正在结算二次反应伤害。</summary>
    public static bool IsReaction => CurrentOrigin == DamageOrigin.Reaction;

    /// <summary>当前伤害入队时冻结的外部来源作用域；没有活动结算时为零。</summary>
    public static long CurrentSourceScopeId => depth > 0 ? currentSourceScopeId : 0;

    /// <summary>进入一次伤害结算，并在释放返回值时恢复外层上下文。</summary>
    /// <param name="origin">原伤害类别。</param><param name="sourceScopeId">原作用域。</param>
    /// <param name="immediateTarget">仅此原目标的一次近战受击需要在当前边界确认，零沿原队列。</param>
    /// <param name="observer">只观察本次原版攻击的原目标。</param>
    internal static Scope Enter(DamageOrigin origin, long sourceScopeId = 0, long immediateTarget = 0,
        DamageObservation observer = null)
    {
        var scope = new Scope(currentOrigin, currentSourceScopeId, depth, immediateTargetId, observation, observationClaimed);
        currentOrigin = origin;
        currentSourceScopeId = sourceScopeId;
        immediateTargetId = immediateTarget;
        observation = observer;
        observationClaimed = false;
        depth++;
        return scope;
    }

    /// <summary>只领取本次原目标的一次立即受击，派发回调之前清空，附加伤害继续原队列。</summary>
    /// <param name="target">原受击人物编号。</param>
    internal static bool TryClaimImmediateHit(long target)
    {
        if (depth == 0 || target == 0 || immediateTargetId != target) return false;
        immediateTargetId = 0;
        return true;
    }

    /// <summary>把观察交给原攻击的同一份事件，衍生攻击不会重复领取。</summary>
    /// <param name="source">实际攻击者。</param><param name="target">实际受击人物。</param>
    internal static DamageObservation ClaimObservation(long source, long target)
    {
        var result = ForAttack(source, target);
        if (observationClaimed || result == null) return null;
        observationClaimed = true;
        return result;
    }

    /// <summary>负责恢复嵌套伤害结算上下文的作用域。</summary>
    internal readonly struct Scope : IDisposable
    {
        private readonly DamageOrigin previousOrigin;
        private readonly long previousSourceScopeId;
        private readonly int previousDepth;

        /// <summary>外层尚未领取的原目标确认。</summary>
        private readonly long previousImmediateTarget;

        /// <summary>外层仍可能等待的原版受击观察。</summary>
        private readonly DamageObservation previousObservation;
        /// <summary>外层原版命中是否已经领取观察。</summary>
        private readonly bool previouslyClaimed;

        /// <summary>保存进入当前结算前的上下文。</summary>
        /// <param name="origin">外层伤害类别。</param><param name="sourceScopeId">外层作用域。</param>
        /// <param name="contextDepth">外层深度。</param><param name="immediateTarget">外层原目标确认。</param>
        /// <param name="observer">外层原版受击观察。</param>
        internal Scope(DamageOrigin origin, long sourceScopeId, int contextDepth, long immediateTarget,
            DamageObservation observer, bool claimed)
        {
            previousOrigin = origin;
            previousSourceScopeId = sourceScopeId;
            previousDepth = contextDepth;
            previousImmediateTarget = immediateTarget;
            previousObservation = observer;
            previouslyClaimed = claimed;
        }

        /// <summary>恢复外层伤害来源和嵌套深度。</summary>
        public void Dispose()
        {
            currentOrigin = previousOrigin;
            currentSourceScopeId = previousSourceScopeId;
            depth = previousDepth;
            immediateTargetId = previousImmediateTarget;
            observation = previousObservation;
            observationClaimed = previouslyClaimed;
        }
    }
}
