using System;
using System.Collections.Generic;
using Cultiway.Content.Events;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills;

namespace Cultiway.Content.Testing;

/// <summary>世界长跑与短实验共享的正式事件订阅。关停后释放所引用的观察器。</summary>
public sealed class ExperimentEvents : IDisposable
{
    private Action<ProductionCompletedEvent> production;
    private Action<ProgressionCommittedEvent> progression;
    private Action<long, IReadOnlyList<SkillCastPaymentEntry>> payment;

    /// <summary>一次装入成品、境界提交和施法支付的观察者。</summary>
    public ExperimentEvents(Action<ProductionCompletedEvent> produced, Action<ProgressionCommittedEvent> progressed,
        Action<long, IReadOnlyList<SkillCastPaymentEntry>> paid)
    {
        production = produced;
        progression = progressed;
        payment = paid;
        ProductionLifecycle.RegisterCompleted(production);
        ProgressionLifecycle.RegisterCommitted(progression);
        SkillCastPayment.Committed += payment;
    }

    /// <summary>可在提前退出或正常结束时重复调用。</summary>
    public void Dispose()
    {
        ProductionLifecycle.UnregisterCompleted(production);
        ProgressionLifecycle.UnregisterCommitted(progression);
        SkillCastPayment.Committed -= payment;
        production = null;
        progression = null;
        payment = null;
    }
}
