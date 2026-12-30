using System;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>挂在原本的自然尝试内，询价、授予、同步与手动载入都不触发。</summary>
    private static void RegisterAscent()
    {
        NaturalAttempt.Sources.Add(static (owner, _) => owner.HasComponent<ParallelPractice>());
        NaturalAttempt.Prepare += BeforeAdvance;
        NaturalAttempt.Settled += AfterAdvance;
    }

    /// <summary>只借另一种余额。不抢本次冲关已经算在门槛里的资源。恢复与药力仍由原规则分别处理。</summary>
    private static void BeforeAdvance(NaturalAttempt turn)
    {
        var owner = turn.Actor;
        if (Read(owner) is not { } book) return;
        turn.Resistance += Math.Min(.35f, .05f * book.Scars + Math.Max(0, book.Stress - 40) * .004f);
        var match = Match(owner, turn.System);
        if (match.Bond == null || match.Aid.Path == turn.System || match.Second == null ||
            !match.Second.IsAvailable(owner)) return;
        var amount = SkillCastPayment.Quote(owner, match.Second, turn.Kind == ProgressionKind.Major ? 6 : 2);
        if (amount <= 0 || match.Second.ReadAmount(owner) < amount || turn.Strength >= .5f) return;
        turn.Strength += Math.Min(.5f - turn.Strength,
            .06f * match.Bond.Depth +
            (book.Twin?.United == true && TwinReady(owner, book.Twin)?.Depth >= 3 ? .08f : 0));
        turn.AfterUse += result =>
        {
            if ((!result.Changed && result.Code != ProgressionResultCode.Failed) || !owner.Base.isAlive()) return;
            match.Second.SpendAmount(owner, amount);
            book.Assisted = Math.Min(100000, book.Assisted + 1);
            Answer(owner, match.Bond, result.Changed, result.TransitionId);
        };
    }

    /// <summary>同一人、同一过渡只结一次。没有进入实质判定的等待不会损耗。</summary>
    private static void AfterAdvance(NaturalAttempt turn, ProgressionResult result)
    {
        var owner = turn.Actor;
        if (Read(owner) is not { } book || !owner.Base.isAlive()) return;
        if (result.Code == ProgressionResultCode.Failed)
        {
            book.Setbacks = Math.Min(100000, book.Setbacks + 1);
            if (book.Links.Count == 0) return;
            book.Stress = Math.Min(100, book.Stress + (book.Pace == WayPace.Force ? 30 : 9));
            if (book.Stress >= 85) Wound(owner, book, turn.System);
            return;
        }

        if (!result.Changed) return;
        // 固定成功的路不额外掷一次骰。借来的力量只用于守住新境。
        if (!turn.Used && turn.Kind == ProgressionKind.Major && book.Ward < GuardLimit(owner) &&
            SupportTrial(owner, turn.System) is { } ward)
        {
            using (ward)
            {
                float had = book.Ward;
                ReturnForce(owner, WayGift.Guard, owner.Base.getMaxHealth() * (1 - ward.Ratio));
                if (book.Ward > had) ward.Commit(false, result.TransitionId);
            }
        }

        if (turn.System == Cultisyses.Xian || turn.System == Cultisyses.Yao) Nurture(owner, book);
    }

    /// <summary>风阵按轮、劫雷按次冻结，原劫程继续决定接触、证据、间隔与生死。</summary>
    internal sealed class TrialAid(ActorExtend owner, WayMatch match, SkillCastPayment payment) : IDisposable
    {
        /// <summary>最多挡去近三成，仍需本人承劫。</summary>
        internal readonly float Ratio = 1 - .07f * match.Bond.Depth;

        /// <summary>只有确实发出的风雷才会消耗。这里不把尚未命中的雷算进渡劫次数。</summary>
        internal void Commit(bool trial = true, string action = null)
        {
            payment.Commit();
            var book = Read(owner);
            if (trial) book.Sheltered = Math.Min(100000, book.Sheltered + 1);
            else
            {
                book.Assisted = Math.Min(100000, book.Assisted + 1);
                Answer(owner, match.Bond, true, action);
            }

            Release(owner, match);
        }

        /// <summary>起手失败时归还原款。</summary>
        public void Dispose() => payment.Dispose();
    }

    /// <summary>同一余额不能同时护住两边，按现有真实余量预留。</summary>
    internal static TrialAid SupportTrial(ActorExtend owner, BaseCultisysAsset path)
    {
        var match = Match(owner, path);
        if (match.Bond == null || match.Aid.Path == path || match.Second == null) return null;
        var payment =
            SkillCastPayment.TryBegin(owner, new[] { match.Second }, SkillCastResourceRequirementMode.Single, 3);
        return payment == null ? null : new TrialAid(owner, match, payment);
    }
}