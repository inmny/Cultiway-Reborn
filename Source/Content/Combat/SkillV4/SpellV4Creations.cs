using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>受理时冻结的四代创法输入，和旧构造共用人物队列。</summary>
internal sealed class SpellV4CreationRequest
{
    /// <summary>冻结本次请求使用的生成规则。</summary>
    public int Rules = 1;
    /// <summary>受理时的修炼等级。</summary>
    public int Level;
    /// <summary>受理时的元素和性格倾向。</summary>
    public ConstructionInspiration Inspiration;
    /// <summary>受理时按稳定顺序记录的已学术式编号。</summary>
    public string[] Known;

    /// <summary>只读取有界、可复现的当时输入。</summary>
    internal void Validate()
    {
        if (Rules != 1 || Level < 0 || Inspiration == null || Known == null || Known.Length > 128 ||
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

    /// <summary>当前世界已登记的完整成品。</summary>
    internal static CompiledSpellV4 Find(string id) => id != null && designs.TryGetValue(id, out var design) ? design : null;
    /// <summary>得到用于存档和推演的部件描述。</summary>
    internal static SpellV4Design DesignOf(string id) => Find(id)?.Design;
    /// <summary>按稳定顺序保存世界已经出现的成品。</summary>
    internal static SpellV4Design[] CaptureDefinitions() => designs.OrderBy(pair => pair.Key, StringComparer.Ordinal)
        .Select(pair => pair.Value.Design).ToArray();
    /// <summary>换世界时释放已经离开的模板和执行资料。</summary>
    internal static void Clear()
    {
        if (designs.Count == 0) return;
        LearnedSpellV4Abilities.RemoveCreated(designs.Keys);
        designs.Clear();
    }

    /// <summary>读取真实人物的倾向和当前掌握方式，固定排队所需的长期编号。</summary>
    internal static SpellV4CreationRequest Capture(ActorExtend actor, int level, bool mana = false) => new()
    {
        Level = level,
        Inspiration = ConstructedAbilityService.ReadSpellInspiration(actor),
        Known = LearnedSpellV4Abilities.KnownRecipes(actor, mana).OrderBy(id => id, StringComparer.Ordinal).Take(128).ToArray(),
    };

    /// <summary>确认人物已经认识至少一种可组合的主术。</summary>
    internal static bool CanCompose(SpellV4CreationRequest request) => request.Known.Any(id =>
        CanChange(SpellV4Catalog.FamilyOf(id)) ||
        request.Known.Any(SpellV4Catalog.IsGroundFollow) && SpellV4Catalog.FollowResults(SpellV4Catalog.FamilyOf(id)).Any());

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
        string[] followSpells = request.Known.Where(SpellV4Catalog.IsGroundFollow).ToArray();
        string[] roots = request.Known.Where(id =>
        {
            string basis = SpellV4Catalog.FamilyOf(id);
            return CanChange(basis) || request.Level >= 2 && followSpells.Any(next => next != basis) &&
                SpellV4Catalog.FollowResults(basis).Any();
        }).ToArray();
        if (source != null && !roots.Contains(source)) yield break;
        if (roots.Length == 0) yield break;

        // 学过的成品也能成为创法起点。每种原术先尝试原有编排的各个升级方向。
        var developed = roots.Where(id => DesignOf(id) is { } design &&
            (design.Cadence.HasValue || design.Arrangement != null)).ToArray();
        var explored = new HashSet<string>(StringComparer.Ordinal);
        for (int attempt = 0; attempt < CandidateLimit; attempt++)
        {
            string original = source ?? PickSpell(developed.Length > 0 && random.Next(3) != 0 ? developed : roots,
                request, random, favorControl: true);
            string basis = SpellV4Catalog.FamilyOf(original);
            SpellV4Design previous = DesignOf(original);
            string[] allowed = SpellV4Catalog.AffixOptions(basis);
            var affixes = new List<string>((previous?.Affixes ?? []).Where(allowed.Contains));
            SpellArrangement arrangement = previous?.Arrangement;
            SpellV4Cadence? cadence = previous?.Cadence;
            bool hasPattern = arrangement != null || cadence.HasValue;
            string follow = previous?.Follow;
            SpellEventKind on = previous?.On ?? SpellEventKind.None;
            if (follow != null && !SpellV4Catalog.IsGroundFollow(follow))
            {
                follow = null;
                on = SpellEventKind.None;
            }

            if (hasPattern && explored.Add(original))
            {
                foreach (var upgrade in SpellV4Catalog.ImproveCadence(previous).OrderBy(_ => random.Next()))
                {
                    var candidate = Build(new SpellV4Design { Rules = 3, Basis = basis, Affixes = previous.Affixes,
                        Cadence = upgrade, Follow = previous.Follow, On = previous.On });
                    if (candidate != null) yield return (candidate, original);
                }
            }

            int capacity = request.Level >= 4 ? 2 : 1;
            bool hasRoom = affixes.Count + (hasPattern ? 1 : 0) < capacity;
            string[] options = hasRoom ? allowed.Where(id => !affixes.Contains(id)).ToArray() : [];
            var patterns = hasRoom && !hasPattern ? SpellV4Catalog.ArrangementOptions(basis).ToArray() : [];
            SpellEventKind[] results = SpellV4Catalog.FollowResults(basis).ToArray();
            string[] availableFollows = followSpells.Where(id => id != basis && id != follow).ToArray();
            bool canAddFollow = request.Level >= 2 && results.Length > 0 && availableFollows.Length > 0;
            bool changeFollow = canAddFollow && (options.Length + patterns.Length == 0 || random.Next(3) == 0);
            if (changeFollow)
            {
                follow = PickSpell(availableFollows, request, random, favorControl: false);
                on = results[random.Next(results.Length)];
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
                Arrangement = arrangement, Cadence = cadence, Follow = follow, On = on,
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

    /// <summary>自然创法只授予通过正式学习的第一份适合成品。</summary>
    internal static string Create(ActorExtend actor, SpellV4CreationRequest request, int seed)
    {
        if (!LearnedSpellV4Abilities.Available(actor) || LearnedSpellV4Abilities.KnownRecipes(actor, false).Count >= 128)
            return null;

        foreach (var (spell, source) in Generate(request, seed))
        {
            if (!TryRegister(spell, out bool added)) return null;
            Entity skill = LearnedSpellV4Abilities.CreateLearnable(spell.Definition.Id, actor.Base, false);
            skill.AddComponent(new SpellV4Author { ActorId = actor.Base.id, Source = source });
            if (SkillOwnershipService.Learn(actor, skill) == SkillOwnershipResult.Added) return spell.Definition.Id;
            Discard(skill, spell.Definition.Id, added);
        }
        return null;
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
        string id = spell.Definition.Id;
        added = false;
        if (designs.ContainsKey(id)) return true;
        if (designs.Count >= MaximumDefinitions) return false;
        LearnedSpellV4Abilities.RegisterCreated(spell);
        designs.Add(id, spell);
        added = true;
        return true;
    }

    /// <summary>只回收本次新增且尚无人持有的模板。</summary>
    internal static void Discard(Entity container, string id, bool added)
    {
        SkillBlueprintCompiler.Recycle(container);
        if (!added) return;
        designs.Remove(id);
        LearnedSpellV4Abilities.RemoveCreated([id]);
    }

    /// <summary>同一词条集可用于多招，两个词条互相覆盖时本草稿略过。</summary>
    private static CompiledSpellV4 TryCompile(SpellV4Design draft)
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
