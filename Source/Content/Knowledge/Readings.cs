using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Core.Chronicles;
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
    internal static bool Chinese => LocalizedTextManager.instance.language == "cz";
    /// <summary>短计数按典籍习惯书写。</summary>
    internal static string CountWord(int count) => Chinese ? Narrator.Number(count) : count.ToString();
    /// <summary>在行文中并列同类项目。</summary>
    internal static string JoinNames(IEnumerable<string> names) => string.Join(Chinese ? "、" : ", ", names.Where(x => !string.IsNullOrEmpty(x)));
    /// <summary>跳过没有依据的分句。</summary>
    internal static string Prose(params string[] parts) => string.Join(Chinese ? "" : " ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));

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
        return new PageFacts(Say("Method", page.Title), Prose(method.Description,
            roots.Length > 0 ? Say("Roots", tendency) : null,
            arts.Length > 0 ? Say("Learn", JoinNames(arts.Take(3).Select(ArrayDrawing.SpellName))) : null),
            Format("Depth", page.Depth))
        {
            Aspects = { ["Roots"] = method.ElementReq, ["Art"] = string.Join("/", arts), ["Stats"] = JsonConvert.SerializeObject(method.FinalStats) }
        };
    }

    /// <summary>药性取成丹时的解读。药材条件允许替代，不能把品种名当作必需材料。</summary>
    private static PageFacts ReadMedicine(Chapter page)
    {
        var recipe = Libraries.Manager.ElixirLibrary.get(page.Id);
        if (recipe == null) return null;
        var inputs = recipe.ingredients ?? [];
        var effect = recipe.description_key;
        if (!string.IsNullOrWhiteSpace(effect)) effect = LMTools.GetOrFallback(effect, effect).TrimEnd('。', '.');
        return new PageFacts(Say("Medicine", recipe.GetName(), Chinese && inputs.Length == 2 ? "两" : CountWord(inputs.Length)),
            string.IsNullOrWhiteSpace(effect) ? null : Say("Effect", effect),
            JoinNames(inputs.Select(i => i.GetName())))
        {
            Aspects = { ["Effect"] = (recipe.effect_type, recipe.description_key), ["Amount"] = (float)inputs.Length,
                ["Material"] = string.Join("/", inputs.Select(i => i.minimum_quality_stage + ":" +
                    string.Join("+", (i.semantics ?? []).Select(s => (s.semantic?.id, s.polarity, s.weight))))) }
        };
    }

    /// <summary>卷首省去数值，篇中沿用原术对飞行、触发与后续各式的解读。</summary>
    private static PageFacts ReadSpell(Chapter page)
    {
        if (page.Skill.IsNull || SkillReading.Spell(SpellId(page.Skill)) is not { Facts: { } f } spell) return null;
        return new PageFacts(Say("Spell", page.Title), Prose(spell.Purpose, spell.MovementText),
            Prose(spell.Body, Format("Depth", page.Depth)))
        {
            Aspects =
            {
                ["Shape"] = f.Gesture, ["Element"] = f.Material, ["Effect"] = f.Results, ["Trigger"] = f.Triggers,
                ["Cost"] = spell.Cost, ["Range"] = spell.Range, ["Waves"] = (float)f.Waves, ["Count"] = (float)f.Count,
                ["Path"] = (f.Route, f.Returns, f.Penetrations, f.Layout), ["Duration"] = f.Duration,
                ["Power"] = f.Rules.FirstOrDefault(r => r.Amount.HasValue).Amount
            }
        };
    }

    /// <summary>只在实际可合炼时说明合阵结果。普通轮转仍按刻术解读。</summary>
    private static PageFacts ReadDrawing(ArrayDrawing drawing)
    {
        var plan = drawing.Plan;
        var spells = plan.Spells ?? [];
        string layout = ("Cultiway.Inspect.Layout." + plan.Layout).Localize();
        string lead = Say("Array", CountWord(drawing.Flags), layout, plan.Radius);
        string work;
        if (plan.Combines && ArrayFocus.Accepts(plan))
        {
            string cycle = JoinNames(SpellConfluence.Cycle.Select(id => Text("Intro.Root." + id)));
            work = Say("Combine", cycle, ArrayDrawing.SpellName(FieldSpells.Spectrum));
        }
        else if (spells.Length > 0)
        {
            var arts = spells.Distinct().ToArray();
            work = Prose(Say("Inscribed", JoinNames(arts.Take(4).Select(ArrayDrawing.SpellName))),
                arts.Length == 1 ? SkillReading.Spell(arts[0])?.Purpose : null);
        }
        else work = Say("Work", ("Cultiway.Inspect.Work." + drawing.Work).Localize());
        string responses = Prose((plan.Responses ?? []).Select(r =>
            Say("Respond", ("Cultiway.Inspect.On." + r.On).Localize(), ArrayDrawing.SpellName(r.Spell))).ToArray());
        return new PageFacts(lead, Prose(work, plan.Guard ? Say("Guard") : null, plan.Pool ? Say("Pool") : null,
            responses, plan.Failure == ArrayBreak.Closed ? Say("Closed") : null), drawing.Description())
        {
            Aspects =
            {
                ["Ward"] = plan.Guard, ["Gather"] = plan.Pool, ["Combine"] = plan.Combines,
                ["Work"] = drawing.Work, ["Formation"] = (plan.Layout, plan.Links, drawing.Flags, plan.Zone),
                ["Order"] = (plan.Order, plan.Interval, plan.Steps, plan.LinkHits), ["Waves"] = (float)plan.Waves,
                ["Trigger"] = (plan.Signal, JsonConvert.SerializeObject(plan.Responses)), ["Art"] = string.Join("/", spells)
            }
        };
    }

    /// <summary>器形、投料和成器所见能力均来自器谱。</summary>
    private static PageFacts ReadForge(ForgePlan plan)
    {
        var names = JoinNames(plan.Abilities.Select(id => id.Localize()));
        return new PageFacts(Say("Forge", plan.Name, plan.Shape.Localize()), Prose(
            plan.Inputs.Length > 0 ? Say("Inputs", JoinNames(plan.Inputs.Select(i => i.Name.Replace(" · ", Chinese ? "" : " ")).Distinct())) : null,
            names.Length > 0 ? Say("Abilities", names) : null), plan.Description())
        {
            Needs = plan.Inputs.Select(i => (i.Part, i.Form, i.Shape)).ToArray(),
            Aspects = { ["Shape"] = plan.Shape, ["Effect"] = string.Join("/", plan.Abilities),
                ["Material"] = JsonConvert.SerializeObject(plan.Inputs), ["Parts"] = string.Join("/", plan.Atoms) }
        };
    }

    /// <summary>符谱只借用原术的效果，不假定读者已经会用。</summary>
    private static PageFacts ReadSeal(SealPlan plan) => new(Say("Seal", plan.Name),
        Prose(SkillReading.Spell(plan.Recipe)?.Purpose, Say("NeedArt")), Format("Engrave", plan.Name))
        { Aspects = { ["Art"] = plan.Signature } };

    /// <summary>区分成熟用灵和采后再生的时间。</summary>
    private static PageFacts ReadPlant(PlantGuide guide)
    {
        if (guide.Kind is not { } plant) return null;
        return new PageFacts(Say("Plant", plant.Name), Say("Regrow", plant.Cost, plant.Years, plant.Activity),
            Format("Botany", plant.Cost, plant.Years, plant.Activity))
        {
            Product = (plant.Part, "Whole", plant.Shape.id),
            Aspects = { ["Cost"] = plant.Cost, ["Period"] = plant.Years, ["Activity"] = plant.Activity }
        };
    }

    /// <summary>单料按工序取得成品，多料按配伍取得成品。</summary>
    private static PageFacts ReadProcess(ProcessPlan plan)
    {
        var result = Form(plan.Result);
        string names = JoinNames(plan.Inputs.Select(i => i.Name.Replace(" · ", Chinese ? "" : " ")));
        return new PageFacts(Say("Process", result), Prose(
            Say(plan.Inputs.Length == 1 ? "Transform" : "Blend", names, result),
            plan.Loss > 0 ? Say("Loss", CountWord(plan.Loss)) : null),
            string.Join(" + ", plan.Inputs.Select(i => i.Name)) + " → " + result)
        {
            Product = plan.Output == null ? default : (plan.Output.Part, plan.Output.Form, plan.Output.Shape),
            Needs = plan.Inputs.Select(i => (i.Part, i.Form, i.Shape)).ToArray(),
            Aspects = { ["Material"] = JsonConvert.SerializeObject(plan.Inputs), ["Product"] = plan.Result }
        };
    }
}
