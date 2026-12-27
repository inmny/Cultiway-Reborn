using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Language;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.Knowledge;

/// <summary>一篇定稿的主旨、行法、精确读数和可比事项。文字只供阅读，差异只比原始值。</summary>
internal sealed class PageFacts(string detail)
{
    /// <summary>数值细目独立于卷首。使用章节身份绑定事实，避免同名篇互相指代。</summary>
    internal readonly string Detail = detail;
    internal readonly ContentPlan Body = new();

    /// <summary>篇章按行法顺序提交，再由篇幅和文体决定取舍。</summary>
    internal PageFacts Tell(Meaning kind, string key, int priority, params object[] arguments)
    {
        Body.Add(new Evidence(default, kind, key), Phrase.Term("Cultiway.Book.Intro." + key, arguments), priority);
        return this;
    }

    /// <summary>将独立的原术解读纳入本篇，保留原术的身份和触发条件。</summary>
    internal PageFacts Include(ContentPlan plan)
    {
        if (plan != null) Body.Include(plan);
        return this;
    }

    /// <summary>供逐篇比较的开关、数值和做法。只比较同一门类的同名项。</summary>
    internal ChangeSet Aspects = new();
    /// <summary>材料部位、形态和器形均吻合才认作前后工序。</summary>
    internal (string Part, string Form, string Shape) Product;
    /// <summary>空器形表示该做法不限定器形。</summary>
    internal (string Part, string Form, string Shape)[] Needs = [];

    /// <summary>缺少旧资料时仅按篇名和记录深度展示。</summary>
    internal static PageFacts Of(Chapter page)
    {
        var facts = Topic(page)?.Read?.Invoke(page) ??
            new PageFacts(Format("Depth", page.Depth)).Tell(Meaning.Property, "Record", 90, page.Title);
        // 新门类若只提供了一段行法，卷首也沿用这段有来源的文字。
        if (facts.Body.Count == 0 && !string.IsNullOrWhiteSpace(facts.Detail))
            facts.Tell(Meaning.Ability, "Original", 90, facts.Detail);
        var subject = new Referent(page.Key, page.Title);
        facts.Body.Bind(subject);
        return facts;
    }

    /// <summary>仅由可核对的用料推断衔接，不根据书名猜用途。</summary>
    internal bool Supplies(PageFacts other) => !string.IsNullOrEmpty(Product.Form) && other.Needs.Any(n =>
        (!string.IsNullOrEmpty(n.Part) || !string.IsNullOrEmpty(n.Shape)) && n.Form == Product.Form &&
        (string.IsNullOrEmpty(n.Part) || n.Part == Product.Part) &&
        (string.IsNullOrEmpty(n.Shape) || n.Shape == Product.Shape));

    /// <summary>替换同一位置时提取变化。只改题名、部署尺寸和卷次不产生能力差异。</summary>
    internal static RevisionChange[] Compare(Chapter[] original, Chapter[] pages)
    {
        var result = new List<RevisionChange>();
        for (int i = 0; i < original.Length; i++)
        {
            if (original[i].Key == pages[i].Key) continue;
            foreach (var change in Of(pages[i]).Aspects.ComparedWith(Of(original[i]).Aspects))
                result.Add(new RevisionChange { Index = i, Aspect = change.Aspect, Action = change.Kind.ToString() });
        }
        return result.ToArray();
    }
}

/// <summary>书封、卷首和目录共用主篇。附术按实际引用归并，并列篇保留编者的目录顺序。</summary>
internal sealed class BookOutline
{
    /// <summary>优先选引用卷内术法最多的篇章。</summary>
    internal readonly Chapter Main;
    /// <summary>去掉附术后的目录。</summary>
    internal readonly Chapter[] Subjects;
    /// <summary>顺着行法列出的附篇，同一篇只计一次。</summary>
    internal readonly Chapter[] Appendix;
    /// <summary>叠印时每类只露出一道书脊。</summary>
    internal Chapter[] Bindings => Subjects.Where(p => p.Kind != Main.Kind && Topic(p) != null)
        .GroupBy(p => p.Kind).Select(g => g.First()).ToArray();

    /// <summary>目录非空时调用。选题与书册复用相同的术法匹配。</summary>
    internal BookOutline(Chapter[] pages)
    {
        Main = pages[0];
        var included = new List<Chapter>();
        int best = 0;
        if (pages.Length > 1)
            foreach (var page in pages)
            {
                var inputs = Required(null, page, pages).ToArray();
                included.AddRange(inputs);
                if (inputs.Length <= best) continue;
                Main = page;
                best = inputs.Length;
            }
        Appendix = included.Distinct().ToArray();
        Subjects = pages.Except(Appendix).ToArray();
    }
}
