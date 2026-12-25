using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.Knowledge;

/// <summary>一轮研究只取一次本人所学。书里引用的术须与本人所学相交，不能借此解锁术式。</summary>
internal sealed class ResearchInputs(ActorExtend owner, Motive reason)
{
    internal readonly ActorExtend Owner = owner;
    internal readonly Motive Reason = reason;
    internal readonly Chapter[] Pages = Sources(owner).ToArray();
    internal readonly Dictionary<string, Chapter> Spells = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, Chapter> Citations = new(StringComparer.Ordinal);

    internal void Resolve()
    {
        foreach (var page in Pages)
            if (Topic(page) == Spell) Spells.TryAdd(SpellId(page.Skill), page);
        foreach (var page in Pages)
        {
            var topic = Topic(page);
            if (topic?.References == null) continue;
            foreach (string id in topic.References(Owner, page))
                if (id != null && Spells.ContainsKey(id) && (!Citations.TryGetValue(id, out var previous) ||
                    topic != Drawing && Topic(previous) == Drawing)) Citations[id] = page;
        }
    }
}

internal static partial class Scholarship
{
    internal static string SpellId(Entity entity) => entity.GetComponent<SkillContainer>().SkillEntityAssetID;

    /// <summary>书中提到的法术也能作为附篇。按原输入查找，缺项保持缺项。</summary>
    internal static IEnumerable<Chapter> Required(ActorExtend owner, Chapter page, Chapter[] pages)
    {
        var references = Topic(page)?.References;
        if (references == null) yield break;
        foreach (string id in references(owner, page).Distinct())
            if (pages.FirstOrDefault(p => Topic(p) == Spell && !p.Skill.IsNull && SpellId(p.Skill) == id) is { } found) yield return found;
    }

    /// <summary>各门类独立给出有限的可行方案，派工、记录出处和入藏共用。</summary>
    internal static IEnumerable<Proposal> Proposals(ActorExtend owner, Motive reason)
    {
        var desk = new ResearchInputs(owner, reason);
        desk.Resolve();
        foreach (var topic in Topics)
            if (topic.Combine != null)
                foreach (var idea in topic.Combine(desk).Take(8)) yield return idea;
    }

    private static string DrawingRules(ArrayDrawing d)
    {
        var rules = d.Plan.Copy();
        rules.Radius = rules.UnitCost = 0;
        return JsonConvert.SerializeObject(new { rules, d.Work, d.Flags, d.Material, d.Offsets });
    }

    /// <summary>从阵图本身能产生的结果中挑触发条件，接入法术、符谱或功法提供的已学术式。</summary>
    private static IEnumerable<Proposal> DevelopDrawing(ResearchInputs desk)
    {
        if (!GeneralSettings.EnableSkillSystems) yield break;
        var owner = desk.Owner;
        var devices = owner.GetItems().Where(i => i.HasComponent<InscribedDevice>()).ToArray();
        if (devices.Length == 0) yield break;
        var spells = InscribedDevices.Projectable(owner).Where(s => desk.Spells.ContainsKey(s.Id))
            .OrderByDescending(s => desk.Citations.ContainsKey(s.Id)).ThenBy(s => s.Cost).Take(16).ToArray();
        foreach (var basis in desk.Pages.Where(p => Topic(p) == Drawing).Take(8))
        {
            var sample = JsonConvert.DeserializeObject<ArrayDrawing>(basis.Data);
            var plan = sample.Plan;
            var responses = plan.Responses ?? [];
            if (responses.Length >= sample.Flags) continue;
            var signals = plan.Signals(sample.Work).Distinct().Where(on => responses.All(r => r.On != on))
                .OrderByDescending(on => on == SpellEventKind.Intercepted && desk.Reason is Motive.Defended or Motive.Hurt)
                .ThenBy(on => on == SpellEventKind.Pulse);
            foreach (var on in signals)
            {
                foreach (var spell in spells)
                {
                    if (spell.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control or BasicSpellRole.Guard) ||
                        spell.Role == BasicSpellRole.Guard && on == SpellEventKind.Intercepted) continue;
                    var result = JsonConvert.DeserializeObject<ArrayDrawing>(basis.Data);
                    result.Plan.Responses = [.. responses, new ArrayResponse { On = on, Spell = spell.Id }];
                    var study = Document(Drawing.Key, Format("Linked", basis.Title, ArrayDrawing.SpellName(spell.Id)),
                        result, basis.Rank, null, DrawingRules);
                    if (desk.Pages.Any(p => p.Key == study.Key) || !devices.Any(i => InscribedDevices.Fits(owner, i, result))) continue;
                    var sources = new List<Chapter> { basis, desk.Spells[spell.Id] };
                    if (desk.Citations.TryGetValue(spell.Id, out var extra) && extra.Key != basis.Key) sources.Add(extra);
                    int merit = on == SpellEventKind.Intercepted && desk.Reason is Motive.Defended or Motive.Hurt ? 90 :
                        on == SpellEventKind.Pulse ? 21 : 39;
                    if (desk.Reason == Motive.Exhaustion) merit -= 25;
                    yield return new Proposal(study.Key, study.Title, merit + 10 * (sources.Count - 2),
                        sources.ToArray(), () => study);
                }
                // 每张阵图一次只研究一种尚缺的联动。
                if (on == SpellEventKind.Intercepted && desk.Reason == Motive.Defended) break;
            }
        }
    }

    /// <summary>沿用领悟对境界、施术位置、组合与容量的限制。缺灵时只接受实付更低的变式。</summary>
    private static IEnumerable<Proposal> DevelopSpell(ResearchInputs desk)
    {
        var owner = desk.Owner;
        if (!LearnedSpellV4Abilities.Available(owner) || desk.Spells.Count == 0) yield break;
        var request = SpellV4Creations.Capture(owner, LearnedSpellV4Abilities.StudyLevel(owner));
        if (request.Known.Length is 0 or >= 128) yield break;
        foreach (var (spell, basis) in SpellV4Creations.Generate(request, unchecked((int)owner.Base.id)).Take(12))
        {
            if (spell.Definition == null || !desk.Spells.TryGetValue(basis, out var original) ||
                !SpellV4Catalog.TryGet(basis, out var before)) continue;
            float saving = before.Cost - spell.Definition.Cost;
            if (desk.Reason == Motive.Exhaustion && saving <= 0) continue;
            var inputs = new List<Chapter> { original };
            foreach (string id in new[] { basis, spell.Design.Follow }.Concat(spell.Design.Companions ?? []))
            {
                if (id == null || !desk.Spells.TryGetValue(id, out var page)) continue;
                if (!inputs.Contains(page)) inputs.Add(page);
                if (desk.Citations.TryGetValue(id, out var citation) && !inputs.Contains(citation)) inputs.Add(citation);
            }
            if (inputs.Count > Limit) continue;
            int score = desk.Reason switch
            {
                Motive.Exhaustion => 80 + Math.Min(10, (int)saving),
                Motive.Practice => 60,
                Motive.Hurt when spell.Definition.Role == BasicSpellRole.Guard => 75,
                _ => 24
            };
            yield return new Proposal(spell.Id, Format("StudySpell", original.Title), score + Math.Min(8, inputs.Count * 2),
                inputs.ToArray(), () =>
                {
                    var learned = SpellV4Creations.LearnCreation(owner, spell, basis);
                    return learned.IsNull ? null : SpellPage(learned);
                })
            {
                Comparison = () => SkillReading.Spell(basis, spell)?.Difference(SkillReading.Spell(basis))
            };
        }
    }

    /// <summary>以库存中可研究的实物及其栽培、加工记录为依据试药。先满足现有订单。</summary>
    private static IEnumerable<Proposal> DevelopMedicine(ResearchInputs desk)
    {
        var owner = desk.Owner;
        if (!GeneralSettings.EnableElixirSystems || !owner.HasCultisys<Xian>() ||
            owner.GetCultisys<Xian>().CurrLevel < Const.XianLevels.Jindan || CraftSessionService.HasActiveCraft(owner.Base)) yield break;
        foreach (var proposal in ImproveMedicine(desk)) yield return proposal;
        if (desk.Reason != Motive.Shortage || FinishedGoods.Order(owner) != null) yield break;
        var stock = DailyWork.ResearchStock(owner).Take(8).ToArray();
        var inputs = stock.Select(i => (item: i, references: Topics.Select(topic => topic.Record?.Invoke(i))
            .Where(p => p != null).ToArray())).Where(entry => entry.references.Length > 0).Take(2).ToArray();
        if (inputs.Length == 0) yield break;
        var materials = inputs.Select(i => i.item).ToArray();
        var recipe = ElixirRecipeBuilder.Build(materials);
        if (desk.Pages.Any(p => p.Kind == Medicine.Key && p.Id == recipe.AssetId)) yield break;
        var parents = inputs.SelectMany(i => i.references).GroupBy(p => p.Key).Select(g => g.First()).ToArray();
        yield return new Proposal(recipe.AssetId, Format("StudyMaterials", parents[0].Title), 80, parents,
            () => ElixirDiscoveryService.Experiment(owner.Base, materials, out var asset, out _) ?
                MedicinePage(asset, owner.GetMaster(asset)) : null);
    }
}
