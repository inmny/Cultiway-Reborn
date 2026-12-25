using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Language;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Crafting;

/// <summary>图纸和已铺设的阵器采用同一个运转说明。只读计划，不消耗灵力也不保证发动成功。</summary>
internal static class ArrayReading
{
    internal static ContentPlan Describe(ArrayPattern plan, DeviceWork work)
    {
        var body = new ContentPlan();
        var subject = new Referent("array/" + work, ("Cultiway.Inspect.Work." + work).Localize());
        void Tell(string key, Meaning kind, int importance, params object[] args) =>
            body.Add(new Evidence(subject, kind, key), Phrase.Term("Cultiway.Book.Intro." + key, args), importance);
        var words = Words.Current;
        var arts = (plan.Spells ?? []).Distinct().ToArray();
        if (plan.Combines && ArrayFocus.Accepts(plan))
        {
            var cycle = words.Names(SpellConfluence.Cycle.Select(id => Words.Term("Cultiway.Book.Intro.Root." + id)));
            Tell("Combine", Meaning.Ability, 100, cycle, ArrayDrawing.SpellName(FieldSpells.Spectrum));
        }
        else if (arts.Length == 1 && SkillReading.Spell(arts[0]) is { } spell)
            body.Include(spell.DescribeUse(Phrase.Term("Cultiway.Book.Intro.Inscribed", spell.Name)));
        else if (arts.Length > 0)
            Tell("Inscribed", Meaning.Ability, 100, words.Names(arts.Select(ArrayDrawing.SpellName)));
        else Tell("Work", Meaning.Ability, 100, subject.Name);

        if (plan.Guard) Tell("Guard", Meaning.Ability, 90);
        if (plan.Pool) Tell("Pool", Meaning.Ability, 90);
        foreach (var response in plan.Responses ?? [])
            Tell("Respond", Meaning.Relation, 85, ("Cultiway.Inspect.On." + response.On).Localize(),
                ArrayDrawing.SpellName(response.Spell));
        if (plan.Failure == ArrayBreak.Closed) Tell("Closed", Meaning.Relation, 65);
        return body;
    }
}
