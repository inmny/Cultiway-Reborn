using System;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.Semantics;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Components;

/// <summary>按实际动作归集三花及专长证据。压缩到固定数值，不保留逐次交锋。</summary>
public struct PracticeRoots
{
    /// <summary>精、气、神的长期积累。</summary>
    public float Body, Breath, Mind;
    /// <summary>实战、造物与授业形成的经验。</summary>
    public float Combat, Creation, Teaching;

    /// <summary>只处理已经确认的经历，以当前层次决定炼化比例。</summary>
    internal void Add(PracticeEvent source, float amount, in ManualFlow flow)
    {
        float mark = amount * (1f + Math.Min(1, flow.Levels * .1f)) / (1f + flow.Risk);
        if (source == PracticeEvent.Strike || source == PracticeEvent.Hurt) Combat = Math.Min(1000, Combat + mark);
        if (source == PracticeEvent.Make) Creation = Math.Min(1000, Creation + mark);
        if (source == PracticeEvent.Teach) Teaching = Math.Min(1000, Teaching + mark);
        // 修行本身留下一种主证据。已运转的层可将部分体会带给其他方向。
        float physical = source is PracticeEvent.Hurt or PracticeEvent.Strike or PracticeEvent.Journey ? 1 : 0;
        float spirit = source is PracticeEvent.Teach or PracticeEvent.Cast or PracticeEvent.Respond or PracticeEvent.Reflect ? 1 : 0;
        float qi = 1 - physical - spirit;
        if (flow.Has(Discipline.Guard) || flow.Has(Discipline.Temper)) physical += .65f;
        if (flow.Has(Discipline.Divide) || flow.Has(Discipline.Insight)) spirit += .65f;
        if (flow.Has(Discipline.Condense) || flow.Has(Discipline.Gather)) qi += .65f;
        mark /= qi + spirit + physical;
        Body = Math.Min(1000, Body + physical * mark);
        Breath = Math.Min(1000, Breath + qi * mark);
        Mind = Math.Min(1000, Mind + spirit * mark);
    }

    /// <summary>成长收益递减。零积累不会凭空提供力量。</summary>
    internal static float Weight(float value) => value > 0 ? value / (value + 24) : 0;
    /// <summary>从本人取得只读快照。</summary>
    internal static PracticeRoots Read(ActorExtend actor) =>
        actor != null && actor.TryGetComponent(out ActorCultibookState state) ? state.Notes?.Roots ?? default : default;

    /// <summary>向原有成果语义提供经过实践的依据。剑道仍须实际具有剑道来源。</summary>
    internal float Evidence(SemanticAsset tag)
    {
        if (tag == CultivationSemantics.Form.Body) return Weight(Body);
        if (tag == CultivationSemantics.Resource.Reserve) return Weight(Breath);
        if (tag == CultivationSemantics.Resource.Spirituality) return Weight(Mind);
        if (tag == CultivationSemantics.Resource.BattleIntent) return Weight(Combat);
        if (tag == CultivationSemantics.Craft.SpiritReservoir) return Weight(Creation);
        if (tag == CultivationSemantics.Theme.Soul) return Weight(Mind + Teaching);
        return 0;
    }
}
