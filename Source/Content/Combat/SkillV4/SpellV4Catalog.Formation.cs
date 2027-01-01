using Cultiway.Content.Combat.BasicSpells;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Cultiway.Core.Skills.Spells;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>共用一笔法力的成品不能偷换供力体系。无指定体系的通用术仍可接续。</summary>
    private static void CheckResource(SpellRecipe main, SpellRecipe child)
    {
        if (ArtRoot.For(child) is { } need && need.Source != (ArtRoot.For(main)?.Source ?? ArtSource.Spirit))
            throw new InvalidDataException("成品不能以其他体系的力量代交原术的依托");
    }

    /// <summary>由实际投送和运动判断阵位用途。额外瞄准规则留到本次出手时验证。</summary>
    internal static string FormationRole(string id)
    {
        if (!bases.TryGetValue(id, out var entry)) return "需先解析基础术";
        if (scores.TryGetValue(id,out var score)) return score.Original.Recipe.Shape switch
        {
            BeatShape { Attached:true } => "随身分拍，各拍复核接触",
            PlacedArt { Linked:true } => "逐边布置，可被击断",
            _ => "随实际地格逐拍推进"
        };
        var (definition, recipe) = (entry.Definition, entry.Recipe);
        if (recipe.NeedsMotion || recipe.Shape is IWorldSpellBody) return "本人动作与位移";
        if (definition.PayOnEffect) return "实际生效后付款";
        if (recipe.SingleActivation) return "单次独占";
        if (recipe.WornProtection || recipe.Contact.Barrier > 0f) return "维持真实护面";
        return GroupFor(definition, recipe) switch
        {
            GroupMode.Ground => "固定落区与后续波次",
            GroupMode.NativeFlight => "原生运动与候发改派",
            GroupMode.RoutedFlight when CanGuide(id) => "飞行改道与归阵",
            GroupMode.RoutedFlight => "候发改派与原术收势",
            GroupMode.Surface => "贴地传播与波次投送",
            _ when !AllowsSlots(definition) => "绑定自身或受术者",
            _ => "保留独立作用"
        };
    }

    /// <summary>只有实际移动的法体才能从途中的位置发起后招。</summary>
    internal static bool Travels(string id) => bases.TryGetValue(id, out var entry) &&
        (entry.Recipe.Shape is ICombatTravel || GroupFor(entry.Definition, entry.Recipe) is
            GroupMode.NativeFlight or GroupMode.RoutedFlight or GroupMode.Surface);

    /// <summary>只让独立的接触与材料词条作用于单种法体。改起手、路径与聚势仍由整阵决定。</summary>
    internal static bool IsMemberTrait(string id) => id is not (GatherForce or DeepGatherForce or Division) && !IsOpening(id) && !IsFlight(id);

    /// <summary>整阵能交付任一成员的真实事件，触发仍在该成员的结算回执上进行。</summary>
    private static SpellEventKind FormationEvents(SpellV4Design design, SpellRecipe root)
    {
        var events = RecipeComposer.AvailableEvents(root);
        if (design.Companions != null)
            foreach (string id in design.Companions)
                if (bases.TryGetValue(id, out var entry)) events |= RecipeComposer.AvailableEvents(entry.Recipe);
        if (!Travels(design.Basis) && design.Companions?.Any(Travels) != true) events &= ~SpellEventKind.Travelled;
        return events;
    }

    /// <summary>先独立编译，再按整组分配名额。组内沿原术间隔展开，最后按真实出手时间排序。</summary>
    private static void CompileCompanions(SpellV4Design design, SpellRecipe root, int intrinsicRules,
        float ownCost, ref float cost)
    {
        var swarm = design.Swarm;
        int count = design.Companions.Length + 1;
        if (swarm.Count < count || !CanJoin(design.Basis)) throw new InvalidDataException("整阵不能容纳所有成员");
        if (swarm.Guided && !CanGuide(design.Basis) && !design.Companions.Any(CanGuide))
            throw new InvalidDataException("阵中需要能在飞行时改道的成员");
        var rules = root.Effects.Skip(intrinsicRules).ToArray();
        var accepted = new bool[rules.Length];
        var members = new SpellRecipe[count];
        var widths = new int[count];
        var shares = new int[count];
        var schedule = new List<(int Time, int Group, byte Kind, int Index)>();
        var source = design.Affixes.FirstOrDefault(IsSource);
        if (design.MemberTraits?[0] is { Length: > 0 } firstTrait && design.Affixes.Length == 2 &&
            !design.Affixes.Contains(firstTrait)) throw new InvalidDataException("主术的词条数量超限");
        float longestRange = 0f;
        for (int i = 0; i < count; i++)
        {
            string id = i == 0 ? design.Basis : design.Companions[i - 1];
            if (!CanJoin(id)) throw new InvalidDataException("成员需要独立的阵位");
            var basis = bases[id];
            CheckResource(root, basis.Recipe);
            widths[i] = basis.Recipe.Count;
            if (i == 0) members[i] = root;
            else
            {
                var options = AffixOptions(id);
                if (source != null && !options.Contains(source)) throw new InvalidDataException("该出口无法投送成员");
                var traits = design.Affixes.Where(options.Contains).ToList();
                if (design.MemberTraits?[i] is { Length: > 0 } local) traits.Add(local);
                var motion = swarm.Copy();
                if (!CanGuide(id)) motion.Path = [];
                if (basis.Definition.Role is BasicSpellRole.Guard or BasicSpellRole.Support) motion.Distribute = false;
                var draft = new SpellV4Design { Rules = 3, Basis = id, Swarm = motion,
                    Affixes = traits.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray() };
                members[i] = CompileMember(draft, true).Recipe;
            }
            var member = members[i];
            member.MemberRange = basis.Definition.Range;
            member.FollowPermission = id;
            longestRange = Mathf.Max(longestRange, member.MemberRange);
            var available = RecipeComposer.AvailableEvents(member);
            if (!Travels(id)) available &= ~SpellEventKind.Travelled;
            var effects = i == 0 ? root.Effects.Take(intrinsicRules).ToList() : member.Effects.ToList();
            for (int k = 0; k < rules.Length; k++)
            {
                int stage = k - (rules.Length - (design.Stages?.Length ?? 0));
                int scope = stage < 0 ? -1 : design.Stages[stage].Member;
                if (scope >= 0 && scope != i || (rules[k].Events & available) == 0) continue;
                effects.Add(rules[k]);
                accepted[k] = true;
            }
            member.Effects = effects;
            member.PreparedTraits = RecipeComposer.VisualTraits(member);
        }
        if (accepted.Any(value => !value)) throw new InvalidDataException("所选成员不能交付该后招要求的事件");
        // 每种至少一组，其余按比例分配。只对真正展开的子体收取阵位预算。
        for (int group = 0; group < swarm.Count; group++)
        {
            byte kind = 0;
            for (byte i = 1; i < count; i++)
                if (shares[i] * (design.Weights?[kind] ?? 1) < shares[kind] * (design.Weights?[i] ?? 1)) kind = i;
            shares[kind]++;
            var member = members[kind];
            int gap = Mathf.RoundToInt(member.Interval * 1000f);
            int windup = Mathf.RoundToInt((member.Preparation - root.Preparation) * 1000f);
            for (int j = 0; j < widths[kind]; j++)
            {
                int time = swarm.Delay(group) + Mathf.Max(0, windup) + gap * j;
                if (time > 6000 || schedule.Count >= SpellSwarm.MaxParts) throw new InvalidDataException("混编展开超出阵位或时间上限");
                schedule.Add((time, group, kind, j));
            }
        }
        schedule.Sort();
        var slots = schedule.Select(s => new SpellSlot(0, 0, 0, s.Time)).ToArray();
        var indices = schedule.Select(s => s.Index).ToArray();
        root.CastOrder = schedule.Select(s => s.Kind).ToArray();
        root.Companions = members.Skip(1).ToArray();
        root.Range = longestRange;
        // 同波并锋共用最慢成员的往返时长。原生自导与分批起手仍各自推进。
        if (swarm.Bond == SwarmBond.Converge)
        {
            float duration = members.Where(m => !m.NativeMotion).Select(m => m.Duration).DefaultIfEmpty().Max();
            foreach (var member in members)
                if (!member.NativeMotion) member.Duration = duration;
        }
        float total = 0f;
        for (int i = 0; i < count; i++)
        {
            var member = members[i];
            total += (i == 0 ? ownCost : member.UpfrontCost) * shares[i];
            member.Count = slots.Length;
            member.Arrangement.UseSchedule(slots, indices, widths[i]);
            member.Swarm.PrepareSlots(slots.Length, slots.Length >= 64);
        }
        float premium = Mathf.Ceil(total / swarm.Count) - ownCost;
        cost += premium;
        root.UpfrontCost += premium;
        // 成员专属后招也要占用整次施放的上限，按共用规则对象去重。
        var estimate = root.Copy();
        estimate.Effects = members.SelectMany(m => m.Effects).Distinct().ToArray();
        EstimateParts(estimate);
    }
}
