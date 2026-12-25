using System;
using Cultiway.Core.ActorAI;

namespace Cultiway.Core.Interaction;

/// <summary>意图由双方当前可以提供的内容决定。</summary>
internal enum Intent : byte { Visit, Ask, Teach, Discuss }

/// <summary>发言动作与词句分离。会面双方都能发问或提出异议。</summary>
internal enum Speech : byte { Greet, Reply, Question, Explain, Offer, Accept, Doubt, Compare, Suggest, Reserve, Thank }

/// <summary>纯资料候选。只在主线程把所学、关系、旅程与实际问题换算为这些输入。</summary>
internal readonly struct Opportunity(long person, int distance, int affinity, bool urgent, bool pupil,
    bool canGive, bool canAsk, bool common, bool interested, bool repeated)
{
    internal readonly long Person = person;
    internal readonly Intent Purpose = pupil && canGive ? Intent.Teach :
        common && interested ? Intent.Discuss : canAsk ? Intent.Ask : common ? Intent.Discuss : Intent.Visit;
    private readonly int cost = distance + (repeated ? 36 : 0);
    private readonly int value = affinity + (urgent ? 22 : 0);

    /// <summary>同优先度采用稳定身份决胜，换线程数不会改变选人。</summary>
    private int Score => (Purpose switch
    {
        Intent.Visit => 16,
        Intent.Teach => 58,
        Intent.Ask => 48,
        _ => 52
    }) + value - cost;

    internal static int Choose(Opportunity[] inputs, int lanes)
    {
        if (inputs.Length == 0) return -1;
        var scores = new int[inputs.Length];
        PersonBatch.Compute(inputs.Length, 8, lanes, (start, end) =>
        {
            for (int i = start; i < end; ++i) scores[i] = inputs[i].Score;
        });
        int best = -1;
        for (int i = 0; i < scores.Length; ++i)
            if (scores[i] > 0 && (best < 0 || scores[i] > scores[best] ||
                scores[i] == scores[best] && inputs[i].Person < inputs[best].Person)) best = i;
        return best;
    }
}

/// <summary>每轮只推进一个回答。问题、证据与异议决定下一步，语言和地图演出只读。</summary>
internal static class Conversation
{
    /// <summary>第一轮由发起人开口，其后双方轮换。没有依据的推断只可保留。</summary>
    internal static Speech Next(Intent intent, Speech previous, bool questioned, bool canTest) => previous switch
    {
        Speech.Greet => Speech.Reply,
        Speech.Question => Speech.Explain,
        Speech.Offer => Speech.Accept,
        Speech.Accept => Speech.Explain,
        Speech.Explain when !questioned && intent == Intent.Discuss => Speech.Doubt,
        Speech.Doubt => Speech.Compare,
        Speech.Compare => canTest ? Speech.Suggest : Speech.Reserve,
        Speech.Explain => Speech.Thank,
        _ => throw new InvalidOperationException()
    };

    internal static Speech Open(Intent intent) => intent switch
    {
        Intent.Visit => Speech.Greet,
        Intent.Teach => Speech.Offer,
        _ => Speech.Question
    };

    internal static bool Last(Speech action) => action is Speech.Thank or Speech.Reserve or Speech.Suggest or Speech.Reply;
}
