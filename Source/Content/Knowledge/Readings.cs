using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Core.Language;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Knowledge;

/// <summary>门类只解读取自定稿的内容。合卷、版本和措辞不依赖书名或具体物件。</summary>
internal static partial class Scholarship
{
    /// <summary>各语言按本地句序插入题名和读数。</summary>
    internal static string Say(string key, params object[] args) => Format("Intro." + key, args);
    /// <summary>按当前语言选择量词和标点。</summary>
    internal static bool Chinese => Words.Current.Chinese;
    /// <summary>短计数按典籍习惯书写。</summary>
    internal static string CountWord(int count) => Words.Current.Ordinal(count);
    /// <summary>在行文中并列同类项目。</summary>
    internal static string JoinNames(IEnumerable<string> names) => Words.Current.Names(names);
    /// <summary>跳过没有依据的分句。</summary>
    internal static string Prose(params string[] parts) => Words.Current.Sentences(parts);

    /// <summary>书封和文字按同一次序读出最看重的灵根。</summary>
    internal static IEnumerable<string> Roots(CultibookAsset method)
    {
        var r = method.ElementReq;
        var requirements = new[] { r.MinIron, r.MinWood, r.MinWater, r.MinFire, r.MinEarth, r.MinNeg, r.MinPos, r.MinEntropy };
        var materials = new[] { SpellV4Decorations.Metal, SpellV4Decorations.Wood, SpellV4Decorations.Water,
            SpellV4Decorations.Fire, SpellV4Decorations.Earth, SpellV4Decorations.Yin, SpellV4Decorations.Yang, SpellV4Decorations.Chaos };
        return Enumerable.Range(0, materials.Length).Where(i => requirements[i] > 0)
            .OrderByDescending(i => requirements[i]).Select(i => materials[i]);
    }

    /// <summary>功法只陈述修炼倾向和可能领悟的术法。</summary>
    private static PageFacts ReadMethod(Chapter page)
    {
        var method = Libraries.Manager.CultibookLibrary.get(page.Id);
        if (method == null) return null;
        var roots = Roots(method).ToArray();
        var arts = Method.References(null, page).Distinct().ToArray();
        var tendency = JoinNames(roots.Take(2).Select(id => Text("Intro.Root." + id)));
        var result = new PageFacts(Format("Depth", page.Depth))
        {
            Aspects = { ["Roots"] = method.ElementReq, ["Art"] = string.Join("/", arts), ["Stats"] = JsonConvert.SerializeObject(method.FinalStats) }
        }.Tell(Meaning.Property, "Method", 90, page.Title);
        if (!string.IsNullOrWhiteSpace(method.Description))
            result.Tell(Meaning.Ability, "Original", 96, method.Description);
        if (roots.Length > 0) result.Tell(Meaning.Relation, "Roots", 70, tendency);
        if (string.IsNullOrWhiteSpace(method.Description))
        {
            if (arts.Length > 0) result.Tell(Meaning.Ability, "Learn", 60, JoinNames(arts.Select(ArrayDrawing.SpellName)));
        }
        return result;
    }

    /// <summary>药性取成丹时的解读。药材条件允许替代，不能把品种名当作必需材料。</summary>
    private static PageFacts ReadMedicine(Chapter page)
    {
        var recipe = Libraries.Manager.ElixirLibrary.get(page.Id);
        if (recipe == null) return null;
        var inputs = recipe.ingredients ?? [];
        var effect = recipe.Weave == null ? recipe.description_key : Crafting.DosePlan.Describe(recipe.Weave);
        if (!string.IsNullOrWhiteSpace(effect)) effect = LMTools.GetOrFallback(effect, effect).TrimEnd('。', '.');
        var result = new PageFacts(JoinNames(inputs.Select(i => i.GetName())))
        {
            Aspects = { ["Effect"] = (recipe.effect_type, recipe.EffectKeys), ["Amount"] = (float)inputs.Length,
                ["Material"] = string.Join("/", inputs.Select(i => i.minimum_quality_stage + ":" +
                    string.Join("+", (i.semantics ?? []).Select(s => (s.semantic?.id, s.polarity, s.weight))))) }
        }.Tell(Meaning.Relation, "Medicine", 98, recipe.GetName(), Words.Current.Count(inputs.Length));
        if (!string.IsNullOrWhiteSpace(effect)) result.Tell(Meaning.Ability, "Effect", 96, effect);
        return result;
    }

    /// <summary>书中原术与实物借同一份行法，精确读数留在细目。</summary>
    private static PageFacts ReadSpell(Chapter page)
    {
        if (page.Skill.IsNull || SkillReading.Spell(SpellId(page.Skill)) is not { Facts: { } f } spell) return null;
        string depth = Format("Depth", page.Depth);
        var hasDamage = f.Rules.Any(rule => rule.Amount.HasValue);
        return new PageFacts(hasDamage ? spell.Short + "\n" + depth : depth) { Aspects = spell.Measures() }
            .Include(spell.DescribeUse(Phrase.Term("Cultiway.Book.Intro.Spell", page.Title)));
    }

    /// <summary>只在实际可合炼时说明合阵结果。普通轮转仍按刻术解读。</summary>
    private static PageFacts ReadDrawing(ArrayDrawing drawing)
    {
        var plan = drawing.Plan;
        var spells = plan.Spells ?? [];
        string layout = ("Cultiway.Inspect.Layout." + plan.Layout).Localize();
        var result = new PageFacts(drawing.Description())
        {
            Aspects =
            {
                ["Ward"] = plan.Guard, ["Gather"] = plan.Pool, ["Combine"] = plan.Combines,
                ["Work"] = drawing.Work, ["Formation"] = (plan.Layout, plan.Links, drawing.Flags, plan.Zone),
                ["Order"] = (plan.Order, plan.Interval, plan.Steps, plan.LinkHits), ["Waves"] = (float)plan.Waves,
                ["Trigger"] = (plan.Signal, JsonConvert.SerializeObject(plan.Responses)), ["Art"] = string.Join("/", spells)
            }
        }.Tell(Meaning.Property, "Array", 85, Words.Current.Count(drawing.Flags), layout, plan.Radius);
        return result.Include(ArrayReading.Describe(plan, drawing.Work));
    }

    /// <summary>器形、投料和成器所见能力均来自器谱。</summary>
    private static PageFacts ReadForge(ForgePlan plan)
    {
        var names = JoinNames(plan.Abilities.Select(id => id.Localize()));
        var result = new PageFacts(plan.Description())
        {
            Needs = plan.Inputs.Select(i => (i.Part, i.Form, i.Shape)).ToArray(),
            Aspects = { ["Shape"] = plan.Shape, ["Effect"] = string.Join("/", plan.Abilities),
                ["Material"] = JsonConvert.SerializeObject(plan.Inputs), ["Parts"] = string.Join("/", plan.Atoms) }
        }.Tell(Meaning.Property, "Forge", 95, plan.Name, plan.Shape.Localize());
        if (plan.Inputs.Length > 0) result.Tell(Meaning.Relation, "Inputs", 72,
            JoinNames(plan.Inputs.Select(i => i.Name.Replace(" · ", Chinese ? "" : " ")).Distinct()));
        if (names.Length > 0) result.Tell(Meaning.Ability, "Abilities", 94, names);
        return result;
    }

    /// <summary>符谱只说明写符条件和原术，纸上没有实际施法者。</summary>
    private static PageFacts ReadSeal(SealPlan plan)
    {
        var result = new PageFacts(Format("Engrave", plan.Name)) { Aspects = { ["Art"] = plan.Signature } };
        if (SkillReading.Spell(plan.Recipe) is { } spell)
            result.Include(spell.DescribeUse(Phrase.Term("Cultiway.Book.Intro.Seal", plan.Name)));
        else result.Tell(Meaning.Relation, "Seal", 95, plan.Name);
        return result.Tell(Meaning.Relation, "NeedArt", 80);
    }

    /// <summary>区分成熟用灵和采后再生的时间。</summary>
    private static PageFacts ReadPlant(PlantGuide guide)
    {
        if (guide.Kind is not { } plant) return null;
        return new PageFacts(Format("Botany", plant.Cost, plant.Years, plant.Activity))
        {
            Product = (plant.Part, "Whole", plant.Shape.id),
            Aspects = { ["Cost"] = plant.Cost, ["Period"] = plant.Years, ["Activity"] = plant.Activity }
        }.Tell(Meaning.Property, "Plant", 100, plant.Name)
            .Tell(Meaning.State, "Regrow", 95, plant.Cost, plant.Years, plant.Activity);
    }

    /// <summary>单料按工序取得成品，多料按配伍取得成品。</summary>
    private static PageFacts ReadProcess(ProcessPlan plan)
    {
        var result = Form(plan.Result);
        string names = JoinNames(plan.Inputs.Select(i => i.Name.Replace(" · ", Chinese ? "" : " ")));
        var record = new PageFacts(string.Join(" + ", plan.Inputs.Select(i => i.Name)) + " → " + result)
        {
            Product = plan.Output == null ? default : (plan.Output.Part, plan.Output.Form, plan.Output.Shape),
            Needs = plan.Inputs.Select(i => (i.Part, i.Form, i.Shape)).ToArray(),
            Aspects = { ["Material"] = JsonConvert.SerializeObject(plan.Inputs), ["Product"] = plan.Result }
        }.Tell(Meaning.Property, "Process", 78, result)
            .Tell(Meaning.Relation, plan.Inputs.Length == 1 ? "Transform" : "Blend", 100, names, result);
        if (plan.Loss > 0) record.Tell(Meaning.Event, "Loss", 70, Words.Current.Count(plan.Loss));
        return record;
    }
}
