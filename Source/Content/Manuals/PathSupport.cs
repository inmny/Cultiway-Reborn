using System;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>各关共读的个人功底，不消费药力，不降低原有资格。</summary>
internal readonly struct PathSupport
{
    /// <summary>已练成篇章及有效合参能支持的深度。</summary>
    internal readonly int Depth;
    /// <summary>当前境界距离充分支持还差的篇章数。</summary>
    internal readonly int Missing;
    /// <summary>结丹、淬炼和蜕变可用的稳定程度。</summary>
    internal readonly float Strength;
    /// <summary>肉身与心神共同提供的渡劫减伤。</summary>
    internal readonly float Shelter;
    /// <summary>已有根基与实际经历。</summary>
    internal readonly PracticeRoots Roots;

    /// <summary>只有真正练过才生效。没有完整后篇时可以靠长期积累或兼修弥补一部分。</summary>
    internal PathSupport(ActorExtend owner)
    {
        if (!ManualTraining.TryFlow(owner, out var notes, out var flow)) return;
        Roots = notes.Roots;
        float body = PracticeRoots.Weight(Roots.Body);
        float mind = PracticeRoots.Weight(Roots.Mind + .25f * Roots.Teaching);
        float qi = PracticeRoots.Weight(Roots.Breath + .25f * Roots.Creation);
        int required = 2 + owner.GetCultisys<Xian>().CurrLevel;
        Depth = flow.Levels + Math.Min(2, flow.Harmony);
        Missing = Math.Max(0, required - Depth);
        float known = Math.Min(1, Depth / (float)required);
        float stability = 1 / (1 + flow.Risk + notes.Strain / 100f);
        // 早期专精有用，越过筑基后薄弱根基的影响逐步增加。没有篇章也不封死境界。
        float breadth = Math.Clamp((required - 2) * .08f, 0, .32f);
        float balance = Math.Min(body, Math.Min(qi, mind));
        Strength = ((body + qi + mind) / 3 * (1 - breadth) + balance * breadth) *
            (.4f + .6f * known) * stability;
        // 已托付器中的心念不能同时替本人御风。只计本轮确实运转的寄念。
        int occupied = Artifacts.Pledges.Occupied(owner);
        Shelter = .18f * (body + mind) * .5f * stability * known / (1 + occupied * .25f);
    }

    /// <summary>已有根基可以支撑低阶增订。新创完整功法仍走原有高阶门槛。</summary>
    internal static bool CanRevise(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out Xian xian)) return false;
        if (xian.CurrLevel >= XianLevels.Yuanying) return true;
        if (!ManualTraining.TryFlow(owner, out var notes, out var flow) || flow.Risk > 0 ||
            notes.Current.Insight < 24 || notes.Current.Months < 36 || owner.GetMainCultibookMastery() < 100) return false;
        return new PathSupport(owner).Missing > 0 || flow.Harmony > 0 || GrowthOutlook.Read(owner).Reconsider ||
               notes.Current.School is { Errors: >= 2, Tested: >= 6, Alternative: not null };
    }

    /// <summary>只为确实短缺的后篇和根基加分，不因收集到同一本书而叠加。</summary>
    internal float Supplement(ActorExtend owner, CultibookAsset book)
    {
        if (book?.Pattern == null || owner.GetMainCultibook() == null || owner.GetMainCultibook() == book)
            return 0;
        float value = Missing > 0 && book.Pattern.Lines.Length > Depth ? .45f : 0;
        float body = PracticeRoots.Weight(Roots.Body);
        float breath = PracticeRoots.Weight(Roots.Breath);
        float mind = PracticeRoots.Weight(Roots.Mind);
        float strongest = Math.Max(body, Math.Max(breath, mind));
        float coverage = 0;
        foreach (var line in book.Pattern.Lines)
        {
            float evidence = line.Action switch
            {
                Discipline.Temper or Discipline.Guard => body,
                Discipline.Insight or Discipline.Divide => mind,
                Discipline.Condense or Discipline.Gather => breath,
                _ => strongest
            };
            coverage = Math.Max(coverage, strongest - evidence);
        }
        return value + coverage * .5f;
    }

    /// <summary>对同一候选给求学、遗府和宗门一致的补短权重。</summary>
    internal static float Interest(ActorExtend owner, CultibookAsset candidate, CultivationEnvironmentService.Survey batch = null)
    {
        if (candidate?.Pattern == null || !owner.HasCultisys<Xian>()) return 0;
        if (!ManualTraining.TryFlow(owner, out var notes, out _)) return .5f;
        var main = owner.GetMainCultibook();
        if (candidate == main)
            return notes.Current.Pages != 0 && notes.Current.Pages != (1 << main.Pattern.Lines.Length) - 1 ? 1 : 0;
        var need = new PathSupport(owner);
        float val = need.Supplement(owner, candidate);
        if (main.Pattern.Relation(candidate.Pattern) > 0) val += .25f;
        var goal = new PracticeGoal(owner.GetComponent<ActorCultibookState>());
        if (goal.Threshold > 0)
        {
            // 只取相符程度最高的一篇，长卷不因重复出现同一路经历占优。
            float match = 0;
            foreach (var line in candidate.Pattern.Lines)
                if (line.Action == goal.Action)
                    match = Math.Max(match, line.Source == goal.Source ? .25f : .1f);
            val += match;
        }
        if (GrowthOutlook.Read(owner).Reconsider)
        {
            using var local = batch == null ? CultivationEnvironmentService.Survey.For(owner) : null;
            var survey = batch ?? local;
            if (survey != null) val += Math.Max(0, survey.Fit(candidate) - survey.Fit(main));
        }
        return Math.Min(1, val);
    }

    /// <summary>后天所学影响软判定，外援继续在原框架中按实耗计费。</summary>
    internal float Refine(float aptitude) => aptitude * (1 + .25f * Strength) + 2 * Strength;
}
