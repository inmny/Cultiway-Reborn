using System;
using Cultiway.Core.Libraries;

namespace Cultiway.Core.Progression;

/// <summary>只在自然进阶已通过资格后存在。外部来源提出助力，原进阶规则按实际需要使用。</summary>
internal sealed class NaturalAttempt(ActorExtend actor, BaseCultisysAsset system, ProgressionKind kind)
{
    /// <summary>当前线程同步执行中的尝试。嵌套时由调用者恢复，不持有跨帧世界引用。</summary>
    [ThreadStatic] internal static NaturalAttempt Current;
    /// <summary>已确认有资格的本人。</summary>
    internal readonly ActorExtend Actor = actor;
    /// <summary>实际进阶体系。</summary>
    internal readonly BaseCultisysAsset System = system;
    /// <summary>小境界或大境界。</summary>
    internal readonly ProgressionKind Kind = kind;
    /// <summary>有实际支持来源的尝试才分配上下文。</summary>
    internal static readonly System.Collections.Generic.List<Func<ActorExtend, BaseCultisysAsset, bool>> Sources = new();

    /// <summary>不收集背景人口的世界对象，仅查询本次尝试者。</summary>
    internal static bool Needed(ActorExtend actor, BaseCultisysAsset system)
    {
        foreach (var test in Sources)
            if (test(actor, system)) return true;
        return false;
    }

    /// <summary>从外部只读收集凝聚强度。</summary>
    internal static event Action<NaturalAttempt> Prepare;
    /// <summary>正式提交之后，提供方按实际使用扣除。</summary>
    internal static event Action<NaturalAttempt, ProgressionResult> Settled;
    /// <summary>所有来源合计提供的凝聚增幅。</summary>
    internal float Strength;
    /// <summary>不相容的经脉负担只影响需要实际凝聚的判定，不影响授予与硬性资格。</summary>
    internal float Resistance;
    /// <summary>在实际使用了凝聚判定以后，按本次冻结的报价交付。嵌套尝试不能覆盖外层。</summary>
    internal Action<ProgressionResult> AfterUse;
    /// <summary>准备时的修炼资源余额，供事后按实耗结算。</summary>
    internal float Before;
    /// <summary>有实际凝聚计算时才花费。</summary>
    internal bool Used;

    /// <summary>软判定最多提高五成，不能改变硬性门槛。</summary>
    internal static float Factor(ActorExtend actor)
    {
        if (Current == null || Current.Actor != actor) return 1;
        Current.Used |= Current.Strength>0;
        return 1 + Math.Min(.5f, Current.Strength) - Math.Clamp(Current.Resistance,0,.35f);
    }

    /// <summary>在同一调用栈内划分只读准备、原规则和结果通知。</summary>
    internal ProgressionResult Run(Func<ProgressionResult> commit)
    {
        var previous = Current;
        try
        {
            Current = this;
            Prepare?.Invoke(this);
            var result = commit();
            Current = previous;
            if(Used) AfterUse?.Invoke(result);
            Settled?.Invoke(this, result);
            return result;
        }
        finally { Current = previous; }
    }
}
