using Cultiway.Content.Combat.BasicSpells;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>受理时冻结的四代创法输入，和旧构造共用人物队列。</summary>
internal sealed class SpellV4CreationRequest
{
    /// <summary>冻结本次请求使用的生成规则。</summary>
    public int Rules = 1;
    /// <summary>最近在实物上完成的一条接续，能独立施展才会编入成品。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string ObservedLink;
    /// <summary>受理时的修炼等级。</summary>
    public int Level;
    /// <summary>受理时的元素和性格倾向。</summary>
    public StudyInspiration Inspiration;
    /// <summary>受理时按稳定顺序记录的已学术式编号。</summary>
    public string[] Known;
    /// <summary>发起创法时已具备的契约、机架、器身或元神出口。</summary>
    public string[] Stations = [];
    internal bool CanUse(string id) => !SpellV4Catalog.RequiresStation(id) || Stations?.Contains(id) == true;
    /// <summary>骑士本次真正练过的原招。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string KnightBasis;
    /// <summary>本次用的武器组，排队后换装备也不改变输入。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string WeaponGroup;
    /// <summary>从原招继续推演时为空，从已学变式推演时记成品编号。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string PracticedVariant;

    /// <summary>只读取有界、可复现的当时输入。</summary>
    internal void Validate()
    {
        if (Rules is not (1 or 2) || Rules == 1 && (KnightBasis != null || WeaponGroup != null || PracticedVariant != null) ||
            Rules == 2 && (string.IsNullOrEmpty(KnightBasis) || KnightBasis.Length > 128 ||
                string.IsNullOrEmpty(WeaponGroup) || WeaponGroup.Length > 64 || PracticedVariant?.Length > 128) ||
            Level < 0 || Inspiration == null || Known == null || Known.Length > 128 ||
            Known.Any(id => string.IsNullOrEmpty(id) || id.Length > 128) ||
            !Known.SequenceEqual(Known.Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal)))
            throw new InvalidDataException("四代创法请求缺少有效的倾向或已学资料");
    }
}

/// <summary>按人物已知部件生成四代成品，并管理本世界独有的定义。</summary>
internal static class SpellV4Creations
{
    /// <summary>世界登记的动态定义总额，读取和创作共用。</summary>
    internal const int MaximumDefinitions = 16384;
    /// <summary>单次创法最多选择原术的次数。</summary>
    private const int CandidateLimit = 16;
    /// <summary>按结构编号共用同一份成品和已编译的执行规则。</summary>
    private static readonly Dictionary<string, CompiledSpellV4> designs = new(StringComparer.Ordinal);
    internal static IEnumerable<CompiledSpellV4> Registered => designs.Values;

    /// <summary>当前世界已登记的完整成品。</summary>
    internal static CompiledSpellV4 Find(string id) => id != null && designs.TryGetValue(id, out var design) ? design : null;
    /// <summary>得到用于存档和推演的部件描述。</summary>
    internal static SpellV4Design DesignOf(string id) => Find(id)?.Design;
    /// <summary>按稳定顺序保存世界已经出现的成品。</summary>
    internal static SpellV4Design[] CaptureDefinitions()
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<SpellV4Design>(designs.Count);
        foreach (string id in designs.Keys.OrderBy(id => id, StringComparer.Ordinal)) Visit(id);
        return ordered.ToArray();

        void Visit(string id)
        {
            if (id == null || !visited.Add(id) || !designs.TryGetValue(id, out var entry)) return;
            Visit(entry.Design.Follow);
            if (entry.Design.Stages != null)
                foreach (var stage in entry.Design.Stages) Visit(stage.Spell);
            ordered.Add(entry.Design);
        }
    }
    /// <summary>换世界时释放已经离开的模板和执行资料。</summary>
    internal static void Clear()
    {
        if (designs.Count == 0) return;
        LearnedSpellV4Abilities.RemoveCreated(designs.Values.Where(spell => spell.Knight == null).Select(spell => spell.Id));
        foreach (var spell in designs.Values)
            if (spell.Knight != null) KnightTechniqueSkills.RemoveVariant(spell.Id);
        designs.Clear();
    }

    /// <summary>读取真实人物的倾向和当前掌握方式，固定排队所需的长期编号。</summary>
    internal static SpellV4CreationRequest Capture(ActorExtend actor, int level, bool mana = false) => new()
    {
        Level = level,
        ObservedLink = mana ? null : SpellInsights.Capture(actor.Base),
        Stations = SpellV4Catalog.CaptureStations(actor.Base),
        Inspiration = SkillStudy.ReadSpellInspiration(actor),
        Known = LearnedSpellV4Abilities.KnownRecipes(actor, mana).OrderBy(id => id, StringComparer.Ordinal).Take(128).ToArray(),
    };

    /// <summary>把所练动作和人物已知部件固定在与修士相同的请求里。</summary>
    internal static SpellV4CreationRequest CaptureKnight(ActorExtend actor, KnightTechniqueAsset technique,
        string weaponGroup, CompiledSpellV4 variant) => new()
    {
        Rules = 2, KnightBasis = technique.id, WeaponGroup = weaponGroup, PracticedVariant = variant?.Id,
        Level = actor.GetCultisys<Knight>().CurrLevel,
        Inspiration = SkillStudy.ReadSpellInspiration(actor),
        Known = LearnedSpellV4Abilities.KnownRecipes(actor)
            .Concat(KnightTechniqueSkills.KnownVariants(actor).Select(skill => skill.Id))
            .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).Take(128).ToArray(),
    };

    /// <summary>确认人物已经认识至少一种可组合的主术。</summary>
    internal static bool CanCompose(SpellV4CreationRequest request) => request.Known.Any(id =>
        DesignOf(id)?.RefineDamage(request.Level) != null || CanChange(SpellV4Catalog.FamilyOf(id)) ||
        SpellV4Catalog.ResultsOf(SpellV4Catalog.FamilyOf(id)).Any(result =>
            request.Known.Any(next => next != id && SpellV4Catalog.ResultFollow(next, result) != null)));

    /// <summary>只把已有可用变式或后招结果的基础术交给创法。</summary>
    private static bool CanChange(string basis) =>
        SpellV4Catalog.ArrangementOptions(basis).Any() || SpellV4Catalog.AffixOptions(basis).Length > 0;

    /// <summary>以稳定种子选主术和接续，先尝试对已学变式做一次实质调整。</summary>
    internal static IEnumerable<(CompiledSpellV4 Spell, string Source)> Generate(SpellV4CreationRequest request,
        int seed, string source = null)
    {
        request.Validate();
        var random = new System.Random(seed);
        var known = new HashSet<string>(request.Known, StringComparer.Ordinal);
        if (request.Rules == 2)
        {
            foreach (var draft in KnightDrafts(request, random))
                if (Build(draft) is { } spell) yield return (spell, request.PracticedVariant ?? request.KnightBasis);
            yield break;
        }
        // 先尝试在真实器物上验证过的组合。不能离开载体或已掌握时继续正常推演。
        if (request.Level >= 2 && SpellInsights.Rebuild(request.ObservedLink, known) is { } observed &&
            (source == null || source == observed.Basis) && Build(observed) is { } portable)
            yield return (portable, observed.Basis);
        if (source != null || request.Level >= 2 && random.Next(3) != 0)
        {
            foreach (var (draft, parent) in StageDrafts(request, random, source))
                if (Build(draft) is { } spell) yield return (spell, parent);
        }
        var pairs = new Dictionary<string, (string Spell, SpellEventKind Result)[]>(StringComparer.Ordinal);
        foreach (string basis in request.Known.Select(SpellV4Catalog.FamilyOf).Distinct(StringComparer.Ordinal))
            pairs[basis] = SpellV4Catalog.ResultsOf(basis).SelectMany(result => request.Known
                .Where(next => next != basis && SpellV4Catalog.ResultFollow(next, result) != null)
                .Select(next => (next, result))).ToArray();
        string[] roots = request.Known.Where(id =>
        {
            string basis = SpellV4Catalog.FamilyOf(id);
            return DesignOf(id)?.RefineDamage(request.Level) != null || CanChange(basis) || request.Level >= 2 && pairs[basis].Any(pair => pair.Spell != id);
        }).ToArray();
        if (source != null && !roots.Contains(source)) yield break;
        if (roots.Length == 0) yield break;

        // 学过的成品也能成为创法起点。每种原术先尝试原有编排的各个升级方向。
        var developed = roots.Where(id => DesignOf(id) is { } design &&
            (design.Cadence.HasValue || design.Arrangement != null || design.On == SpellEventKind.Damage)).ToArray();
        var explored = new HashSet<string>(StringComparer.Ordinal);
        for (int attempt = 0; attempt < CandidateLimit; attempt++)
        {
            string original = source ?? PickSpell(developed.Length > 0 && random.Next(3) != 0 ? developed : roots,
                request, random, favorControl: true);
            string basis = SpellV4Catalog.FamilyOf(original);
            SpellV4Design previous = DesignOf(original);
            if (request.Level >= 4 && previous?.Affixes.Contains(SpellV4Catalog.GatherForce) == true &&
                explored.Add(original + "/gather"))
            {
                // 只升级聚势，保留该成品已有的成员、节拍、来源和接续。
                var draft = previous.CopyForEdit();
                draft.Affixes = draft.Affixes.Select(id => id == SpellV4Catalog.GatherForce ? SpellV4Catalog.DeepGatherForce : id)
                    .OrderBy(id => id, StringComparer.Ordinal).ToArray();
                if (Build(draft) is { } upgrade) yield return (upgrade, original);
            }
            if (previous?.Stages != null || previous?.Swarm != null)
            {
                // 已经学到的成品继续改谱，沿用原阵，不能借此把后招改成自发。
                if (request.Level >= 2 && explored.Add(original + "/timing"))
                {
                    // 先挑本术本就允许的一种打法。有效接法、阵位、词条冲突仍交给同一编译入口检查。
                    var strokes = SpellV4Catalog.AffixOptions(basis).Where(SpellV4Catalog.IsStroke)
                        .Where(t => !previous.Affixes.Contains(t) && request.CanUse(t)).ToArray();
                    if (strokes.Length != 0 && previous.ChangeTerm(strokes[random.Next(strokes.Length)]) is { } varied &&
                        Build(varied) is { } turn && HeavenScrolls.Title(turn.Id) == null)
                        yield return (turn, original);
                    int first = random.Next(2);
                    for (int hand = 0; hand < 2; hand++)
                    {
                        var revision = previous.ChangeTerm(hand == first ? SpellV4Catalog.Quick : SpellV4Catalog.Wind);
                        if (revision == null || previous.Affixes.Any(t => !SpellV4Catalog.IsExertion(t) && !revision.Affixes.Contains(t)))
                            continue;
                        if (Build(revision) is { } edition && HeavenScrolls.Title(edition.Id) == null)
                            yield return (edition, original);
                    }
                }
                continue;
            }
            string[] allowed = SpellV4Catalog.AffixOptions(basis);
            var affixes = new List<string>((previous?.Affixes ?? []).Where(allowed.Contains));
            SpellArrangement arrangement = previous?.Arrangement;
            SpellV4Cadence? cadence = previous?.Cadence;
            bool hasPattern = arrangement != null || cadence.HasValue;
            string follow = previous?.Follow;
            SpellEventKind on = previous?.On ?? SpellEventKind.None;
            bool autoFollow = previous?.AutoFollow ?? false;
            var frequency = previous?.DamageFrequency ?? SpellDamageFrequency.Legacy;
            var timing = previous?.Imprint ?? ImprintTiming.Default;
            if (previous is { AutoFollow: true, On: SpellEventKind.StatusApplied } && request.Level >= 3 &&
                SpellV4Catalog.RecipeFor(follow)?.Source?.Kind == SpellSourceKind.Imprint &&
                explored.Add(original + "/imprint"))
            {
                var choices = new[] { ImprintTiming.Cadence, ImprintTiming.Hurt, ImprintTiming.Absorbed,
                    ImprintTiming.Expired, ImprintTiming.Purged };
                foreach (var choice in choices.OrderBy(_ => random.Next()))
                    if (choice != timing && Build(previous.ChangeImprint(choice)) is { } reactive)
                        yield return (reactive, original);
            }
            if (previous?.RefineDamage(request.Level) is { } refined && Build(refined) is { } betterFollow)
                yield return (betterFollow, original);

            if (hasPattern && explored.Add(original))
            {
                foreach (var upgrade in SpellV4Catalog.ImproveCadence(previous).OrderBy(_ => random.Next()))
                {
                    var candidate = Build(new SpellV4Design { Rules = 3, Basis = basis, Affixes = previous.Affixes,
                        Cadence = upgrade, Follow = previous.Follow, On = previous.On, AutoFollow = previous.AutoFollow,
                        DamageFrequency = frequency, Imprint = timing });
                    if (candidate != null) yield return (candidate, original);
                }
            }

            bool gathered = affixes.Contains(SpellV4Catalog.GatherForce);
            bool deepGathered = affixes.Contains(SpellV4Catalog.DeepGatherForce);
            if (affixes.FirstOrDefault(SpellV4Catalog.IsSource) is { } sourceId &&
                SpellV4Catalog.UpgradeSource(sourceId, request.Level) is { } nextSource &&
                explored.Add(original + "/source"))
            {
                var upgrade = Build(new SpellV4Design { Rules = previous.Rules, Basis = basis,
                    Affixes = affixes.Select(id => id == sourceId ? nextSource : id)
                        .OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                    Arrangement = arrangement, Cadence = cadence, Follow = follow, On = on,
                    AutoFollow = autoFollow, DamageFrequency = frequency, Imprint = timing });
                if (upgrade != null) yield return (upgrade, original);
            }

            if (request.Level >= 4 && affixes.Contains(SpellV4Catalog.OrbitRelease) && explored.Add(original + "/orbit"))
            {
                var upgrade = Build(new SpellV4Design { Rules = arrangement != null ? previous.Rules : cadence.HasValue ? 3 : 2,
                    Basis = basis, Affixes = affixes.Select(id => id == SpellV4Catalog.OrbitRelease
                        ? SpellV4Catalog.DeepOrbitRelease : id).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                    Arrangement = arrangement, Cadence = cadence, Follow = follow, On = on,
                    AutoFollow = autoFollow, DamageFrequency = frequency, Imprint = timing });
                if (upgrade != null) yield return (upgrade, original);
            }

            int capacity = request.Level >= 4 ? 2 : 1;
            bool canCompleteFlight = request.Level >= 5 && (hasPattern || affixes.Count == 2) &&
                affixes.Any(id => SpellV4Catalog.IsOpening(id) || SpellV4Catalog.IsFlight(id));
            bool hasRoom = affixes.Count + (hasPattern ? 1 : 0) < capacity;
            string[] options = hasRoom || canCompleteFlight && cadence.HasValue && affixes.Count == 1
                ? allowed.Where(id => request.CanUse(id) && !SpellV4Catalog.IsExpanded(id) && !affixes.Contains(id) && id is not (SpellV4Catalog.DeepGatherForce or SpellV4Catalog.DeepOrbitRelease) &&
                (cadence?.Layout != SpellV4Layout.Ring || !SpellV4Catalog.ConflictsWithRing(id)) &&
                (id != SpellProjectileOptions.Guard || cadence?.Layout == SpellV4Layout.Ring) &&
                (!SpellV4Catalog.IsSource(id) || cadence?.Layout is not (SpellV4Layout.Ring or SpellV4Layout.Route) &&
                    arrangement?.Mode is not (SpellArrangementMode.Ring or SpellArrangementMode.Route)) &&
                SpellV4Catalog.CanAddFlightAffix(affixes, id) && (hasRoom || SpellV4Catalog.IsOpening(id) || SpellV4Catalog.IsFlight(id)) &&
                (id != SpellV4Catalog.GatherForce || !deepGathered)).ToArray() : [];
            var patterns = SpellV4Catalog.Independent(basis) && !hasPattern && (hasRoom || canCompleteFlight && affixes.Any(SpellV4Catalog.IsOpening) &&
                affixes.Any(SpellV4Catalog.IsFlight)) ? SpellV4Catalog.ArrangementOptions(basis)
                .Where(pattern => pattern.Layout != SpellV4Layout.Ring || !affixes.Any(SpellV4Catalog.ConflictsWithRing)).ToArray() : [];
            var routes = previous != null && previous.Affixes.Length > 0
                ? SpellV4Catalog.ResultsOf(original).SelectMany(result => request.Known
                    .Where(next => next != basis && SpellV4Catalog.ResultFollow(next, result) != null)
                    .Select(next => (Spell: next, Result: result)))
                : pairs[basis];
            var availableFollows = routes.Where(pair => pair.Spell != original &&
                (pair.Spell != follow || pair.Result != on)).ToArray();
            bool canAddFollow = request.Level >= 2 && availableFollows.Length > 0;
            bool changeFollow = canAddFollow && (options.Length + patterns.Length == 0 || random.Next(3) == 0);
            if (changeFollow)
            {
                string[] optionsBySpell = availableFollows.Select(pair => pair.Spell).Distinct(StringComparer.Ordinal).ToArray();
                follow = PickSpell(optionsBySpell, request, random, favorControl: false);
                var compatible = availableFollows.Where(pair => pair.Spell == follow).ToArray();
                on = compatible[random.Next(compatible.Length)].Result;
                autoFollow = true;
                timing = ImprintTiming.Default;
                frequency = on == SpellEventKind.Damage ? SpellDamageFrequency.First : SpellDamageFrequency.Legacy;
            }
            if (!changeFollow || previous == null && request.Level >= 3 && random.Next(2) == 0)
            {
                if (patterns.Length > 0 && (options.Length == 0 || random.Next(4) != 0))
                    cadence = SpellV4Catalog.VaryCadence(basis, patterns[random.Next(patterns.Length)], random);
                else if (options.Length > 0)
                    affixes.Add(options[random.Next(options.Length)]);
            }
            if (affixes.Count == 0 && arrangement == null && !cadence.HasValue && follow == null) continue;

            var spell = Build(new SpellV4Design
            {
                Rules = cadence.HasValue ? 3 : 2, Basis = basis,
                Affixes = affixes.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                Arrangement = arrangement, Cadence = cadence, Follow = follow, On = on, AutoFollow = autoFollow,
                DamageFrequency = frequency, Imprint = timing,
            });
            if (spell != null) yield return (spell, original);
        }

        // 已掌握或本次尝试过的结构都无需再登记或装配。
        CompiledSpellV4 Build(SpellV4Design draft)
        {
            string id = draft.Identity();
            return known.Add(id) ? Find(id) ?? TryCompile(draft) : null;
        }
    }

    /// <summary>从已学成品继续推演，保留原来每项约束。阵形、运动与结果分别取样。</summary>
    private static IEnumerable<(SpellV4Design Draft, string Parent)> StageDrafts(SpellV4CreationRequest request,
        System.Random random, string source)
    {
        if (request.Level < 2 || request.Known.Length == 0) yield break;
        if (source != null && !request.Known.Contains(source)) yield break;
        var pool = request.Known.Where(id => SpellV4Catalog.RecipeFor(id) != null).ToArray();
        if (pool.Length == 0) yield break;
        // 先从已经掌握的独立飞行术里找互补的同伴，避免反复抽到地面或身体动作。
        if (request.Level >= 3 && random.Next(2) == 0)
        {
            string[] pilots = pool.Where(id => SpellV4Catalog.Independent(id) && SpellV4Catalog.CanGuide(id)).ToArray();
            if (pilots.Length > 1 && (source == null || pilots.Contains(source)))
            {
                string lead = source ?? PickSpell(pilots, request, random, true);
                var formation = new SpellSwarm
                {
                    From = (SwarmLayout)random.Next((int)SwarmLayout.Arc + 1),
                    To = (SwarmLayout)random.Next((int)SwarmLayout.Arc + 1),
                    Beat = random.Next(85, 155), Window = random.Next(480, 420 + 220 * Mathf.Min(request.Level, 6)),
                    Extent = random.Next(7, 18), Shift = random.Next(300, 711)
                };
                formation.Wave = random.Next(1, formation.Count + 1);
                var draft = new SpellV4Design { Rules = 3, Basis = lead, Swarm = formation };
                DevelopFormation(draft, formation, request, random, SpellV4Catalog.GroupMode.RoutedFlight);
                if (draft.Companions != null) yield return (draft, lead);
            }
        }
        for (int attempt = 0; attempt < 8; attempt++)
        {
            var parent = source ?? PickSpell(pool, request, random, true);
            var recipe = SpellV4Catalog.RecipeFor(parent);
            if (recipe == null || !SpellV4Catalog.TryGet(parent, out var definition)) continue;
            var draft = DesignOf(parent)?.CopyForEdit() ?? new SpellV4Design { Basis = parent, Rules = 3 };
            if (!SpellV4Catalog.TryGet(draft.Basis, out var basis)) continue;
            var original = SpellV4Catalog.RecipeFor(draft.Basis);
            var mode = SpellV4Catalog.GroupFor(basis, original);
            bool canGroup = mode != SpellV4Catalog.GroupMode.None && draft.Cadence == null && draft.Arrangement == null &&
                recipe.Opening.Seconds <= 0 && !draft.Affixes.Contains("sky_fall");
            if (canGroup && (random.Next(2) == 0 || pool.Length == 1))
            {
                int extent = Mathf.Clamp(Mathf.FloorToInt(definition.Range * 1.6f), 4, 28);
                var swarm = draft.Swarm ?? new SpellSwarm
                {
                    From = (SwarmLayout)random.Next((int)SwarmLayout.Arc + 1),
                    Extent = random.Next(4, extent + 1), Beat = random.Next(80, 171),
                    Window = random.Next(460, 460 + 240 * Mathf.Min(6, request.Level)),
                    Distribute = random.Next(2) == 0
                };
                swarm.Window = Math.Min(swarm.Window, (SpellSwarm.MaxParts / original.Count - 1) * swarm.Beat);
                swarm.To = (SwarmLayout)random.Next((int)SwarmLayout.Arc + 1);
                swarm.Wave = random.Next(1, swarm.Count + 1);
                swarm.Spacing = random.Next(90, 251);
                if (mode == SpellV4Catalog.GroupMode.RoutedFlight && request.Level >= 3 && !draft.Affixes.Any(SpellV4Catalog.IsFlight))
                {
                    var path = new List<SpellFlightRoute> { (SpellFlightRoute)random.Next(1, 3) };
                    if (random.Next(2) == 0) path.Add((SpellFlightRoute)random.Next(1, 3));
                    if (random.Next(2) == 0) path.Add(SpellFlightRoute.Return);
                    swarm.Path = path.ToArray();
                }
                if (request.Level >= 3 && SpellV4Catalog.CanJoin(draft.Basis) && recipe.Source == null)
                    DevelopFormation(draft, swarm, request, random, mode);
                draft.Swarm = swarm;
                yield return (draft, parent);
                continue;
            }
            if (draft.Stages?.Length >= Mathf.Min(request.Level, 6)) continue;
            int scope = -1;
            string provider = parent;
            if (draft.Companions != null && random.Next(2) == 0)
            {
                scope = random.Next(draft.Companions.Length + 1);
                provider = scope == 0 ? draft.Basis : draft.Companions[scope - 1];
            }
            var events = SpellV4Catalog.ResultsOf(provider).Append(SpellEventKind.Released).ToArray();
            bool trail = SpellV4Catalog.Independent(SpellV4Catalog.FamilyOf(provider)) && SpellV4Catalog.Travels(SpellV4Catalog.FamilyOf(provider)) && random.Next(3) == 0;
            var trigger = trail ? SpellEventKind.Travelled : events[random.Next(events.Length)];
            var child = PickSpell(pool, request, random, false);
            if (child == parent || child == draft.Follow) continue;
            var stage = new SpellStage { Spell = child, On = trigger, Member = scope };
            if (trail)
                stage.Limit = Mathf.Clamp(Mathf.CeilToInt(recipe.Duration / .16f) * recipe.Count, 1, 6);
            else if (scope < 0 && recipe.Count > 1 && trigger is SpellEventKind.Ground or SpellEventKind.Damage or SpellEventKind.Arrived &&
                random.Next(2) == 0)
                stage.Gather = random.Next(2, recipe.Count + 1);
            else if (request.Level >= 3)
            {
                stage.Delay = random.Next(0, 5) * 80;
                stage.Repeat = random.Next(1, Mathf.Min(4, request.Level));
                if (stage.Repeat > 1) stage.Interval = random.Next(140, 390);
            }
            draft.Stages = [.. draft.Stages ?? [], stage];
            yield return (draft, parent);
        }
    }

    /// <summary>按已学的不同形体、投送资格和成长层次推演编队。最终仍由正常编译检查词条。</summary>
    private static void DevelopFormation(SpellV4Design draft, SpellSwarm swarm, SpellV4CreationRequest request,
        System.Random random, SpellV4Catalog.GroupMode mode)
    {
        bool routed = mode == SpellV4Catalog.GroupMode.RoutedFlight && SpellV4Catalog.CanGuide(draft.Basis) &&
            !draft.Affixes.Any(SpellV4Catalog.IsFlight);
        if (routed && random.Next(4) != 0)
        {
            swarm.Bond = (SwarmBond)random.Next(1, (int)SwarmBond.Wheel + 1);
            swarm.Returns = random.Next(1, Mathf.Clamp(request.Level - 1, 2, 4));
            swarm.Path = [];
            swarm.Distribute = swarm.Bond == SwarmBond.Enclose;
            if (swarm.Bond == SwarmBond.Enclose && draft.Affixes.Length == 0 && random.Next(2) == 0)
                draft.Affixes = [SpellProjectileOptions.Guard];
            if (swarm.Bond == SwarmBond.Train)
            {
                swarm.Wave = Mathf.Max(1, swarm.Count / 6);
                swarm.Spacing = random.Next(75, 141);
            }
        }
        if (draft.Companions != null || random.Next(4) == 0) return;
        var candidates = request.Known.Select(SpellV4Catalog.FamilyOf).Distinct().Where(id =>
            id != draft.Basis && SpellV4Catalog.Independent(id) && SpellV4Catalog.CanJoin(id) &&
            (swarm.Path.Length == 0 || SpellV4Catalog.Independent(id) && SpellV4Catalog.CanGuide(id)) &&
            SpellV4Catalog.TryGet(id, out var candidate) && candidate.Channel.HasFlag(Core.Skills.ActiveAbilities.ActiveAbilityChannel.Combat) &&
            candidate.Role is BasicSpellRole.Attack or BasicSpellRole.Control)
            .ToArray();
        if (candidates.Length == 0) return;
        string first = PickSpell(candidates, request, random, true);
        draft.Companions = [first];
        if (request.Level >= 4 && candidates.Length > 1 && swarm.Count >= 3 && random.Next(2) == 0)
            draft.Companions = [first, PickSpell(candidates.Where(id => id != first).ToArray(), request, random, false)];
        if (random.Next(2) == 0)
            draft.Weights = Enumerable.Range(0, 1 + draft.Companions.Length).Select(_ => random.Next(1, 4)).ToArray();
        if (random.Next(2) == 0)
        {
            int index = random.Next(draft.Companions.Length);
            var local = SpellV4Catalog.AffixOptions(draft.Companions[index])
                .Where(t => SpellV4Catalog.IsMemberTrait(t) && !draft.Affixes.Contains(t)).ToArray();
            if (local.Length != 0)
            {
                draft.MemberTraits = Enumerable.Repeat("", draft.Companions.Length + 1).ToArray();
                draft.MemberTraits[index + 1] = local[random.Next(local.Length)];
            }
        }
        if (draft.Affixes.Length == 0 && random.Next(2) == 0)
        {
            var options = SpellV4Catalog.AffixOptions(draft.Basis).Where(SpellV4Catalog.IsSource)
                .Where(k => request.CanUse(k) && !SpellV4Catalog.IsExpanded(k) && draft.Companions.All(id => SpellV4Catalog.AffixOptions(id).Contains(k)))
                .ToArray();
            if (options.Length != 0) draft.Affixes = [options[random.Next(options.Length)]];
        }
    }

    /// <summary>在已练招式的动作窗口内选择词条，并从共用基础术中尝试实际可接的后招。</summary>
    private static IEnumerable<SpellV4Design> KnightDrafts(SpellV4CreationRequest request, System.Random random)
    {
        if (!KnightTechniqueCatalog.TryGet(request.KnightBasis, out var technique) ||
            !KnightTechniqueCatalog.GetByWeaponGroup(request.WeaponGroup).Contains(technique) ||
            technique.ActiveUse.ConstructionFor(request.WeaponGroup) is not { Body: not null } motion) yield break;
        SpellV4Design previous = DesignOf(request.PracticedVariant);
        if (request.PracticedVariant != null && (previous?.IsKnight != true ||
            previous.Basis != request.KnightBasis || previous.WeaponGroup != request.WeaponGroup)) yield break;
        if (previous?.RefineDamage(request.Level) is { } refined) yield return refined;
        SpellEventKind emitted = KnightSpellV4.Results(technique, motion, out bool lifts);
        var results = SpellV4Catalog.IndividualResults(emitted).ToArray();
        var compatible = request.Known.Concat(SpellV4Catalog.Recipes.Select(entry => entry.Definition.Id)
                .Where(SpellV4Catalog.IsBasis)).Distinct(StringComparer.Ordinal)
            .Select(id => (Id: id, Results: results.Where(result =>
                SpellV4Catalog.ResultFollow(id, result) is { } rule &&
                (!rule.RequireDirection || KnightSpellV4.HasDirection(result))).ToArray()))
            .Where(entry => entry.Results.Length != 0).ToDictionary(entry => entry.Id, entry => entry.Results, StringComparer.Ordinal);
        string[] pool = compatible.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var familiar = new HashSet<string>(request.Known.Select(id => DesignOf(id)?.IsKnight == true
            ? DesignOf(id).Follow : SpellV4Catalog.FamilyOf(id)), StringComparer.Ordinal);
        string[] preferred = pool.Where(familiar.Contains).ToArray();
        SpellV4Cadence? cadence = previous?.Cadence;
        // 高阶练招只从实际动作能产生的结果分流，后招仍取同一批合法候选。
        if (request.Level >= 5 && previous?.Stages == null && random.Next(3) == 0)
        {
            bool guard = (emitted & SpellEventKind.Blocked) != 0;
            var trigger = guard ? SpellEventKind.Blocked : SpellEventKind.Damage;
            if ((guard || lifts) && previous?.On != trigger)
            {
                var candidates = pool.Where(id => compatible[id].Contains(trigger) && id != previous?.Follow)
                    .OrderBy(_ => random.Next()).Take(2).ToArray();
                if (candidates.Length == 2)
                {
                    var variant = previous?.CopyForEdit() ?? Draft(null, null, SpellEventKind.None, false, false);
                    variant.Stages = [
                        new SpellStage { On = trigger, Spell = candidates[0],
                            Condition = guard ? StageCondition.GuardHeld : StageCondition.Lifted },
                        new SpellStage { On = trigger, Spell = candidates[1],
                            Condition = guard ? StageCondition.GuardBroken : StageCondition.Grounded }
                    ];
                    yield return variant;
                }
            }
        }
        var patterns = KnightSpellV4.Cadences(technique, motion, cadence).OrderBy(_ => random.Next()).ToArray();
        if (cadence.HasValue)
        {
            foreach (var upgraded in patterns)
                yield return Draft(upgraded, previous.Follow, previous.On, previous.DirectionalFollow, previous.AutoFollow,
                    previous.DamageFrequency);
        }

        // 地面传导与接招、变拍竞争同一次研习，不能固定抢占所有触地招式的首个候选。
        if (request.Level >= 3 && KnightSpellV4.CanConduct(technique, motion) && random.Next(3) == 0 &&
            previous?.Affixes.Contains(SpellMaterialEffects.ConductionId) != true)
        {
            var grounded = Draft(cadence, previous?.Follow, previous?.On ?? SpellEventKind.None,
                previous?.DirectionalFollow ?? false, previous?.AutoFollow ?? false,
                previous?.DamageFrequency ?? SpellDamageFrequency.Legacy);
            grounded.Affixes = [SpellMaterialEffects.ConductionId];
            yield return grounded;
        }
        bool learnsPattern = patterns.Length > 0 && !cadence.HasValue;
        if (learnsPattern && (previous?.Follow != null || results.Length == 0 || random.Next(3) == 0))
            foreach (var pattern in patterns)
                yield return Draft(pattern, previous?.Follow, previous?.On ?? SpellEventKind.None,
                    previous?.DirectionalFollow ?? false, previous?.AutoFollow ?? false,
                    previous?.DamageFrequency ?? SpellDamageFrequency.Legacy);
        if (results.Length == 0 || pool.Length == 0) yield break;
        for (int attempt = 0; attempt < CandidateLimit; attempt++)
        {
            string next = PickSpell(preferred.Length > 0 && random.Next(4) != 0 ? preferred : pool,
                request, random, favorControl: true);
            var eligible = compatible[next];
            var on = eligible[random.Next(eligible.Length)];
            var frequency = previous?.Follow == next && previous.On == on ? previous.DamageFrequency :
                on == SpellEventKind.Damage ? SpellDamageFrequency.First : SpellDamageFrequency.Legacy;
            yield return Draft(cadence ?? (learnsPattern && request.Level >= 4 && random.Next(2) == 0
                ? patterns[random.Next(patterns.Length)] : null), next, on, false, true, frequency);
        }
        if (learnsPattern && previous == null)
            foreach (var pattern in patterns) yield return Draft(pattern, null, SpellEventKind.None, false, false);

        SpellV4Design Draft(SpellV4Cadence? cadence, string next, SpellEventKind on, bool directional,
            bool autoFollow, SpellDamageFrequency frequency = SpellDamageFrequency.Legacy) => new()
        {
            Rules = 4, Basis = request.KnightBasis, WeaponGroup = request.WeaponGroup,
            Cadence = cadence, Follow = next, On = on, DirectionalFollow = directional, AutoFollow = autoFollow,
            Affixes = previous?.Affixes ?? [], DamageFrequency = frequency, Stages = previous?.Stages,
        };
    }

    /// <summary>自然创法只授予通过正式学习的第一份适合成品。</summary>
    internal static string Create(ActorExtend actor, SpellV4CreationRequest request, int seed)
    {
        request.Validate();
        bool knight = request.Rules == 2;
        if (knight
            ? !actor.HasCultisys<Knight>() || actor.GetCultisys<Knight>().CurrLevel < 3 ||
              !KnightTechniqueSkills.HasLearnedTechnique(actor, request.KnightBasis) ||
              KnightTechniqueSkills.KnownVariants(actor).Count() >= 128
            : !LearnedSpellV4Abilities.Available(actor) || LearnedSpellV4Abilities.KnownRecipes(actor, false).Count >= 128)
            return null;

        foreach (var (spell, source) in Generate(request, seed))
        {
            var skill = LearnCreation(actor, spell, source);
            if (skill.IsNull) continue;
            Knowledge.ResearchService.RecordSpell(actor, skill, true, source, spell.Design.Follow);
            return spell.Id;
        }
        return null;
    }

    /// <summary>领悟与书房推演共用最终登记、掌握、历史与失败回收。</summary>
    internal static Entity LearnCreation(ActorExtend actor, CompiledSpellV4 spell, string source)
    {
        if (!TryRegister(spell, out bool added)) return default;
        Entity skill = spell.Knight != null ? KnightTechniqueSkills.CreateVariant(spell, actor.Base)
            : LearnedSpellV4Abilities.CreateLearnable(spell.Id, actor.Base, false);
        skill.AddComponent(new SpellV4Author { ActorId = actor.Base.id, Source = source });
        if (SkillOwnershipService.Learn(actor, skill) == SkillOwnershipResult.Added)
        {
            ActorChronicle.Add(actor.Base, "Create", spell.Id, skill.HasName ? skill.Name.value : null);
            return skill;
        }
        Discard(skill, spell.Id, added);
        return default;
    }

    /// <summary>保存恢复用正式编译边界重建运行资料。</summary>
    internal static void Restore(SpellV4Design design)
    {
        if (design == null) throw new InvalidDataException("自创术资料为空");
        design.Validate();
        if (!TryRegister(TryCompile(design) ?? throw new InvalidDataException("四代自创术的部件不再适用"), out _))
            throw new InvalidDataException("四代自创术达到世界保存上限");
    }

    /// <summary>成品可共享，未通过筛选的临时草稿由调用方回收。</summary>
    internal static bool TryRegister(CompiledSpellV4 spell, out bool added)
    {
        string id = spell.Id;
        added = false;
        if (designs.ContainsKey(id)) return true;
        if (designs.Count >= MaximumDefinitions) return false;
        if (spell.Knight != null) KnightTechniqueSkills.RegisterVariant(spell);
        else
        {
            spell.FigureSource = HeavenScrolls.FindFigure(spell);
            LearnedSpellV4Abilities.RegisterCreated(spell);
        }
        designs.Add(id, spell);
        added = true;
        return true;
    }

    /// <summary>只回收本次新增且尚无人持有的模板。</summary>
    internal static void Discard(Entity container, string id, bool added)
    {
        SkillBlueprintCompiler.Recycle(container);
        if (!added) return;
        if (designs[id].Knight != null) KnightTechniqueSkills.RemoveVariant(id);
        else LearnedSpellV4Abilities.RemoveCreated([id]);
        designs.Remove(id);
    }

    /// <summary>同一词条集可用于多招，两个词条互相覆盖时本草稿略过。</summary>
    internal static CompiledSpellV4 TryCompile(SpellV4Design draft)
    {
        try { return SpellV4Catalog.CompileDesign(draft); }
        catch (Exception error) when (error is ArgumentException or InvalidDataException) { return null; }
    }

    /// <summary>倾向改变选择概率，仍给其他已掌握术式留下探索机会。</summary>
    private static string PickSpell(string[] ids, SpellV4CreationRequest request, System.Random random, bool favorControl)
    {
        var weights = new float[ids.Length];
        float total = 0f;
        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i];
            var elements = LearnedSpellV4Abilities.ElementOf(id);
            float affinity = 0f;
            for (int element = 0; element < ElementIndex.Count; element++)
                affinity += elements[element] * request.Inspiration.Elements[element];
            SpellV4Catalog.TryGet(id, out var definition);
            float intent = definition?.Role switch
            {
                BasicSpells.BasicSpellRole.Attack => request.Inspiration.Aggression,
                _ => favorControl ? request.Inspiration.Control : 0f,
            };
            weights[i] = 1f + 4f * Mathf.Max(0f, affinity) + intent;
            total += weights[i];
        }
        double roll = random.NextDouble() * total;
        for (int i = 0; i < ids.Length - 1; i++)
        {
            roll -= weights[i];
            if (roll < 0) return ids[i];
        }
        return ids[ids.Length - 1];
    }
}
