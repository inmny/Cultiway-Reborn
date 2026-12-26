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
        Strength = (body + qi + mind) / 3 * (.4f + .6f * known) * stability;
        Shelter = .18f * (body + mind) * .5f * stability * known;
    }

    /// <summary>已有根基可以支撑低阶增订。新创完整功法仍走原有高阶门槛。</summary>
    internal static bool CanRevise(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out Xian xian)) return false;
        if (xian.CurrLevel >= XianLevels.Yuanying) return true;
        if (!ManualTraining.TryFlow(owner, out var notes, out var flow) || flow.Risk > 0 ||
            notes.Current.Insight < 24 || notes.Current.Months < 36 || owner.GetMainCultibookMastery() < 100) return false;
        return new PathSupport(owner).Missing > 0 || flow.Harmony > 0 || GrowthOutlook.Read(owner).Stalled;
    }

    /// <summary>对同一候选给求学、遗府和宗门一致的补短权重。</summary>
    internal static float Interest(ActorExtend owner, CultibookAsset candidate)
    {
        if (candidate?.Pattern == null || !owner.HasCultisys<Xian>()) return 0;
        if (!ManualTraining.TryFlow(owner, out var notes, out var flow)) return .5f;
        var main = owner.GetMainCultibook();
        if (candidate == main)
            return notes.Current.Pages != 0 && notes.Current.Pages != (1 << main.Pattern.Lines.Length) - 1 ? 1 : 0;
        var need = new PathSupport(owner);
        float val = need.Missing > 0 && candidate.Pattern.Lines.Length > flow.Levels ? .4f : 0;
        if (main.Pattern.Relation(candidate.Pattern) > 0) val += .25f;
        if (GrowthOutlook.Read(owner).Reconsider)
            val += Math.Max(0, GrowthOutlook.Fit(owner, candidate) - GrowthOutlook.Fit(owner, main));
        return Math.Min(1, val);
    }

    /// <summary>后天所学影响软判定，外援继续在原框架中按实耗计费。</summary>
    internal float Refine(float aptitude) => aptitude * (1 + .25f * Strength) + 2 * Strength;
}
