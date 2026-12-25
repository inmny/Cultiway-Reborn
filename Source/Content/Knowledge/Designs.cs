using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;

namespace Cultiway.Content.Knowledge;

/// <summary>定稿只保留可复用的做法。材料批号、作者库存、磨损、正在执行的动作都不随书传递。</summary>
internal static partial class Scholarship
{
    /// <summary>共用图谱的定稿、查重和记录能力。复现时还要由对应玩法验收。</summary>
    private static Subject Design<T>(string kind, Action<Visuals.BookArt, T> illustrate, Func<Entity, T> capture, Func<T, string> name,
        Func<T, PageFacts> read, Func<ActorExtend, T, bool> use,
        Func<ActorExtend, T, string> needs = null, Func<T, string> identity = null, Func<T, bool> validate = null,
        Func<T, string> version = null, bool experiment = true,
        Func<ActorExtend, T, IEnumerable<string>> references = null,
        Func<ResearchInputs, IEnumerable<Proposal>> combine = null) where T : class
    {
        return new Subject(kind)
        {
            Illustrate = (canvas, page) => illustrate(canvas, JsonConvert.DeserializeObject<T>(page.Data)),
            Experiment = experiment,
            Combine = combine,
            References = references == null ? null : (actor, p) =>
                references(actor, JsonConvert.DeserializeObject<T>(p.Data)),
            Valid = p =>
            {
                if (!p.Skill.IsNull || string.IsNullOrEmpty(p.Data) ||
                    JsonConvert.DeserializeObject<T>(p.Data) is not { } value || validate?.Invoke(value) == false ||
                    Fingerprint(identity?.Invoke(value) ?? p.Data) != p.Id) return false;
                if (version != null) p.Version = Fingerprint(version(value));
                return true;
            },
            Record = item =>
            {
                var record = capture(item);
                if (record == null) return null;
                return Document(kind, name(record), record, item.TryGetComponent(out ItemLevel rank) ? (int)rank : 0,
                    identity, version);
            },
            Read = p => read(JsonConvert.DeserializeObject<T>(p.Data)),
            Practice = (a, p) => use(a, JsonConvert.DeserializeObject<T>(p.Data)),
            Requirement = needs == null ? null : (a, p) => needs(a, JsonConvert.DeserializeObject<T>(p.Data))
        };
    }

    /// <summary>研究结果和实物使用完全相同的定稿和查重。</summary>
    private static Chapter Document<T>(string kind, string name, T record, int rank, Func<T, string> identity, Func<T, string> version)
    {
        string data = JsonConvert.SerializeObject(record);
        return new Chapter
        {
            Version = version == null ? null : Fingerprint(version(record)),
            Kind = kind, Title = name, Data = data, Id = Fingerprint(identity?.Invoke(record) ?? data),
            Depth = 100, Rank = rank
        };
    }

    /// <summary>内容键只取做法，避免把整份方案再写一次或传入任务选择键。</summary>
    private static string Fingerprint(string data)
    {
        using var digest = System.Security.Cryptography.SHA256.Create();
        return Convert.ToBase64String(digest.ComputeHash(System.Text.Encoding.UTF8.GetBytes(data)));
    }

    /// <summary>仅在人物确实有可写物件时提议著书，不在自主评分阶段复制实物。</summary>
    internal static bool CanRecord(Entity item) => item.IsAvailable() && (item.HasComponent<InscribedDevice>() ||
        item.HasComponent<Artifact>() || item.HasComponent<Talisman>() || item.HasComponent<MaterialLot>());

    internal static Subject Drawing { get; private set; }
    private static IEnumerable<Subject> Designs()
    {
        yield return Drawing = Design<ArrayDrawing>("Array", (art, d) => art.Diagram(d), ArrayDrawing.Capture,
            d => d.Name, ReadDrawing, (a, d) => d.Apply(a), (a, d) => d.Missing(a),
            validate: d => d.Flags is > 0 and < InscribedDevices.MaxNodes && d.Plan?.Valid(d.Flags + 1) == true &&
                (d.Plan.Layout == ArrayLayout.Free ? d.Offsets?.Length == d.Flags + 1 : d.Offsets == null),
            experiment: false, version: DrawingRules, references: (_, d) => d.Spells, combine: DevelopDrawing);
        yield return Design<ForgePlan>("Forge", (art, plan) => art.Forge(plan.Shape, plan.Atoms), ForgePlan.Capture, plan => plan.Name,
            ReadForge, (a, plan) => plan.Forge(a),
            (a, plan) => plan.Materials(a) == null ? Text("LackMaterial") : null,
            plan => JsonConvert.SerializeObject(new { plan.Shape, plan.Inputs, plan.Atoms, plan.Abilities }),
            plan => plan.Inputs != null && plan.Abilities != null && plan.Atoms != null);
        yield return Design<SealPlan>("Seal", (art, plan) => art.Seal(plan.Recipe), SealPlan.Capture, plan => Format("SealTitle", plan.Name),
            ReadSeal, (a, plan) => plan.Engrave(a),
            (a, plan) => plan.Skill(a).IsNull ? Format("Missing", plan.Name) : null, plan => plan.Signature, references: (actor, plan) => actor == null ? (plan.Recipe == null ? [] : [plan.Recipe]) :
                plan.Skill(actor) is { IsNull: false } e ? [SpellId(e)] : []);
        yield return Design<PlantGuide>("Plant", (art, p) => art.Plant(p.Code, p.Kind.Structure), PlantGuide.Capture, p => p.Kind.Name,
            ReadPlant,
            (a, p) => PlantHarvest.Sow(a.Base, p.Seed(a)), (a, p) => p.Seed(a).IsNull ? Text("LackSeed") : null, validate: p => p.Kind != null);
        yield return Design<ProcessPlan>("Process", (art, p) => art.Process(p.Result, p.Inputs.Length), ProcessPlan.Capture,
            p => Form(p.Result), ReadProcess,
            (a, p) => p.Make(a), identity: p => JsonConvert.SerializeObject(new { p.Result, p.Inputs }), validate: p => p.Inputs is { Length: 1 or 2 } && p.Inputs.All(i => i != null));
    }

    private static string Form(string name) => ("Cultiway.Inspect.Material." + name).Localize();

    /// <summary>符式只是封存方案，原法术须由写符者自己掌握。</summary>
    private sealed class SealPlan
    {
        public string Signature, Name;
        /// <summary>留给符纹与合卷选题的原术编号。旧册仍按完整签名校验和制符。</summary>
        public string Recipe;
        internal static SealPlan Capture(Entity item) => item.TryGetComponent(out Talisman seal) && !seal.SkillContainer.IsNull
            ? new SealPlan { Signature = SkillContainerSignature.Build(seal.SkillContainer), Recipe = SpellId(seal.SkillContainer), Name = SkillName(seal.SkillContainer) } : null;
        internal Entity Skill(ActorExtend actor) => actor.GetLearnedSkillsInOrder().FirstOrDefault(s =>
            SkillContainerSignature.Build(s) == Signature);
        internal bool Engrave(ActorExtend actor)
        {
            var skill = Skill(actor);
            return !skill.IsNull && actor.HasCultisys<Xian>() && BehCraftTalisman.CanEngrave(actor, skill, actor.GetCultisys<Xian>().wakan)
                && BehCraftTalisman.Engrave(actor.Base, skill) == ai.behaviours.BehResult.Continue;
        }
    }

    /// <summary>记品种而不记株号。留种仍要消耗本人的可种材料。</summary>
    private sealed class PlantGuide
    {
        public int Code;
        public string Part;
        [JsonIgnore] internal PlantHarvest.Species Kind => new NaturalForm(Code) is { Valid: true } form
            ? PlantHarvest.Describe(form) : PlantHarvest.Find(Part);
        internal static PlantGuide Capture(Entity item) =>
            item.TryGetComponent(out MaterialLot lot) && PlantHarvest.CanSow(lot)
                ? new PlantGuide { Part = lot.Part, Code = lot.NaturalCode } : null;
        internal Entity Seed(ActorExtend actor) => actor.GetItems().FirstOrDefault(e => MaterialWorkshop.Available(e) &&
            e.TryGetComponent(out MaterialLot lot) && lot.NaturalCode == Code && lot.Part == Part && PlantHarvest.CanSow(lot));
    }

    /// <summary>需要的材料形态。身份由部位和工序决定，现有原料的品阶与数量由工坊检查。</summary>
    private sealed class Input
    {
        public string Shape, Part, Form;
        internal string Name => string.IsNullOrEmpty(Shape) && string.IsNullOrEmpty(Part) ? Scholarship.Form(Form) :
            (string.IsNullOrEmpty(Shape) ? LMTools.GetOrFallback("Cultiway.Resource." + Part, "") :
                Shape.Localize()) is { Length: > 0 } source ? source + " · " + Scholarship.Form(Form) : Scholarship.Form(Form);
        internal bool Accepts(Entity item) => MaterialWorkshop.Available(item) &&
            (string.IsNullOrEmpty(Shape) || item.GetComponent<ItemShape>().shape_id == Shape) &&
            (item.TryGetComponent(out MaterialLot lot) ? (string.IsNullOrEmpty(Part) || Part == lot.Part) &&
             (string.IsNullOrEmpty(Form) || Form == lot.Form) : string.IsNullOrEmpty(Part) && string.IsNullOrEmpty(Form));
    }

    private sealed class ProcessPlan
    {
        public string Result;
        public Input[] Inputs;
        /// <summary>原稿所见成品与损耗只供解读。沿用原先的工序和输入查重，旧稿没有此项。</summary>
        public Input Output;
        public int Loss;

        internal static ProcessPlan Capture(Entity item)
        {
            if (!item.TryGetComponent(out MaterialLot output)) return null;
            bool blend = item.TryGetComponent(out CraftIngredients both) && both.Inputs is { Length: 2 };
            if (!blend && string.IsNullOrEmpty(output.PreviousForm)) return null;
            return new ProcessPlan
            {
                Result = blend ? output.Form : output.Procedure,
                Inputs = blend ? both.Inputs.Select(i => new Input { Part = i.Part, Form = i.Form }).ToArray()
                    : [new Input { Form = output.PreviousForm, Part = output.PreviousPart }],
                Output = new Input { Shape = item.GetComponent<ItemShape>().shape_id, Form = output.Form, Part = output.Part },
                Loss = output.Loss
            };
        }

        internal bool Make(ActorExtend actor)
        {
            foreach (var input in actor.GetItems().Where(Inputs[0].Accepts).ToArray())
            {
                if (Inputs.Length == 1)
                {
                    if (MaterialWorkshop.TryProcess(actor.Base, input, Result, out _)) return true;
                    continue;
                }
                var mix = MaterialWorkshop.Blends(actor.Base, input)
                    .FirstOrDefault(x => x.Cut.Form == Result && Inputs[1].Accepts(x.Secondary));
                if (!mix.Secondary.IsNull) return MaterialWorkshop.Combine(actor.Base, input, mix);
            }
            return false;
        }
    }

    /// <summary>器谱记录原料、器形与能力供对照。按现有材料重新开炉，不从成品资料直接生成法宝。</summary>
    private sealed class ForgePlan
    {
        public string Name, Shape;
        public string[] Abilities, Atoms;
        public Input[] Inputs;
        internal static ForgePlan Capture(Entity item)
        {
            if (!item.HasComponent<Artifact>() || !item.TryGetComponent(out ArtifactMaterialData materials) ||
                materials.materials == null || !item.TryGetComponent(out ArtifactAbilitySet abilities) ||
                !item.TryGetComponent(out ArtifactAtomData atoms)) return null;
            string shape = item.GetComponent<ItemShape>().shape_id;
            return new ForgePlan
            {
                Name = item.HasName ? item.Name.value : shape.Localize(), Shape = shape,
                Atoms = (atoms.entries ?? []).Select(x => x.atom_id).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                Abilities = (abilities.abilities ?? []).Select(x => x.ability_id).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                Inputs = materials.materials.SelectMany(m => Enumerable.Repeat(new Input
                    { Shape = m.shape_id, Form = m.lot.Form, Part = m.lot.Part }, m.count)).ToArray()
            };
        }
        internal string Description() => Shape.Localize() + " · " + string.Join("、", Abilities.Select(id => id.Localize())) +
            "\n" + string.Join("、", Inputs.Select(i => i.Name));
        internal Entity[] Materials(ActorExtend owner)
        {
            if (Inputs.Length == 0) return null;
            var found = new List<Entity>();
            foreach (var required in Inputs)
            {
                var item = owner.GetItems().FirstOrDefault(i => !found.Contains(i) && required.Accepts(i));
                if (item.IsNull) return null;
                found.Add(item);
            }
            return found.ToArray();
        }

        internal bool Forge(ActorExtend owner)
        {
            var items = Materials(owner);
            if (items == null) return false;
            var order = new ControlledTaskInvocation(ControlledTaskTarget.None, new Dictionary<string, IReadOnlyList<string>>
                { [ArtifactCraftCommandConfigurator.MaterialsParameter] = items.Select(i => "entity:" + i.Id).ToArray() });
            return ControlledTaskOrderService.TryBegin(owner.Base.id, ControlledTaskCommands.CraftArtifact.id, order).Success;
        }
    }
}
