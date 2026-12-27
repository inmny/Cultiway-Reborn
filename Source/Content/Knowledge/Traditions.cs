using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Knowledge;

/// <summary>理论和套路都是原有典籍的一章。可当面传授，原作和实战资历不随书转移。</summary>
internal static partial class Scholarship
{
    /// <summary>缺少原作也能研读方法，真正起手仍要求本人掌握对应的法术或动作。</summary>
    private static Subject TraditionTopic(string kind, bool martial)
    {
        Lineage Notes(ActorExtend owner) => martial
            ? owner.TryGetComponent(out Knight k) ? k.training : null
            : owner.TryGetComponent(out Magic m) ? m.research : null;
        var topic = Design<Teaching>(kind, (_, _) => {}, _ => null, _ => null, p => new PageFacts(Summary(p, martial)),
            (owner, p) =>
            {
                if (martial && owner.HasCultisys<Knight>()) return (owner.GetCultisys<Knight>().training ??= new()).File(p);
                if (!martial && owner.HasCultisys<Magic>()) return (owner.GetCultisys<Magic>().research ??= new()).File(p);
                return false;
            }, identity: p => p.Key, validate: p => p.Author > 0 && p.Founder > 0 &&
                p.Attempts >= 3 && p.Effective > 0 && !string.IsNullOrEmpty(p.Work) &&
                !string.IsNullOrEmpty(p.Basis) && !string.IsNullOrEmpty(p.Rule), experiment: false);
        topic.Icon = (martial ? Method : Spell).Icon;
        topic.Sources = Pages;
        topic.Known = (owner, page) => Notes(owner)?.Methods.Any(m => Fingerprint(m.Key) == page.Id) == true ||
            StudyNotes.Read(owner).Any(p => p.Key == page.Key);
        topic.Score = (owner, page, _) => !Qualified(owner, page) || topic.Known(owner, page) ? 0 : 160;
        topic.Study = (owner, page) => Qualified(owner, page) && !topic.Known(owner, page) &&
            topic.Practice(owner, page) && StudyNotes.Remember(owner, page);
        return topic;

        IEnumerable<Chapter> Pages(ActorExtend owner)
        {
            var notes = Notes(owner);
            if (notes == null) yield break;
            foreach (var item in notes.Methods)
            {
                if (item.Author != owner.Base.id) continue;
                yield return Document(kind, Caption(item, martial), item, 1, p => p.Key, null);
            }
        }
    }

    /// <summary>取术式和动作自己的本地化名称，缺失的旧版本保留书名和来历。</summary>
    private static string NameOf(string id, bool martial)
    {
        if (martial && KnightTechniqueCatalog.TryGet(id, out var technique)) return technique.ResolveName();
        if (!martial && SpellV4Catalog.TryGet(id, out var definition)) return definition.Label.Localize();
        return Text("LostWork");
    }

    /// <summary>用动作衔接或术式的实际构造命名。</summary>
    internal static string Caption(Teaching p, bool martial) => Format(martial ? "RoutineTitle" : "TheoryTitle",
        NameOf(p.Basis, martial), martial ? NameOf(p.Work, true) : Text("Operation." + p.Rule));

    /// <summary>书中只描述实际观测，记录代价和对照，避免把巧合写成必然规律。</summary>
    private static string Summary(Teaching p, bool martial) => (martial
        ? Format("RoutineDetail", NameOf(p.Basis, true), NameOf(p.Work, true), p.Effective, p.Attempts, p.Cost)
        : Format("TheoryDetail", Text("Band." + p.Condition), NameOf(p.Basis, false), p.Previous,
            p.Controls, Text("Operation." + p.Rule), p.Effective, p.Attempts, p.Cost, p.BeforeCost, p.BeforeTime, p.Preparation)) +
        (p.Parent == null ? "" : Format("Derived", NameOf(p.Second, martial)));

    /// <summary>归纳、师承和反例显示在原人物修炼详情。</summary>
    internal static void Describe(Lineage notes, bool martial, ICollection<CultisysDisplayLine> lines)
    {
        if (notes == null) return;
        if (notes.School != null)
            lines.Add(new CultisysDisplayLine(martial ? "Cultiway.Book.RoutineSchool" : "Cultiway.Book.TheorySchool",
                notes.SchoolName + (notes.Branch != null && notes.Methods.LastOrDefault(m => m.Parent != null) is { } branch ? " → " + Caption(branch, martial) : "")));
        if (notes.Methods.LastOrDefault() is { } method)
            lines.Add(new CultisysDisplayLine("Cultiway.Book." + (martial ? "Routine" : "Theory"), Caption(method, martial)));
        if (notes.Recent.LastOrDefault() is { } row)
            lines.Add(new CultisysDisplayLine("Cultiway.Book.Evidence",
                Format("Results", martial ? NameOf(row.Work, true) : Text("Band." + row.Condition), row.Hits, row.Total, row.Cost)));
    }
}
