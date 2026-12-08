using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>聚势由可放大实际柱脚的地面术领悟，也能在原来的词条上精进。</summary>
    internal const string GatherForce = "gather_force", DeepGatherForce = "gather_force_deep";

    /// <summary>已保存的旧词条及通用的飞行轨迹。</summary>
    private static readonly Dictionary<string, SpellAffix> affixRules = new(StringComparer.Ordinal)
    {
        ["two_beats"] = new() { Count = 2, Spacing = 0f, Interval = .30f },
        ["three_beats"] = new() { Count = 3, Spacing = 0f, Interval = .48f },
        ["row_three"] = new() { Layout = SpellLayout.Line, Count = 3, Spacing = 3.4f, Interval = .23f },
        ["column_three"] = new() { Layout = SpellLayout.Column, Count = 3, Spacing = 1.6f, Interval = .20f },
        ["arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.54f, 2.6f), Duration = .60f },
        ["low_arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.39f, .80f), Duration = .42f },
        ["sky_fall"] = new() { Origin = SpellOrigins.AboveSlot(5.5f), Trajectory = SpellTrajectories.ToAim(.72f), Duration = .78f },
        [GatherForce] = new() { SizeMultiplier = new Vector3(2.8f, 2.8f, 3.1f) },
        [DeepGatherForce] = new() { SizeMultiplier = new Vector3(4.2f, 4.2f, 4.6f) },
        ["wave_line"] = new() { Trajectory = SpellTrajectories.ToAim(.48f), Duration = .54f },
    };

    /// <summary>能向地面后招交接真实位置的效果，顺序用于稳定选取。</summary>
    private static readonly SpellEventKind[] followResults =
        [SpellEventKind.Damage, SpellEventKind.Intercepted, SpellEventKind.Arrived, SpellEventKind.Ground, SpellEventKind.Healed];

    /// <summary>大部分基础术依照自身的默认配置进入学习候选。</summary>
    internal static bool IsBasis(string id) => id != null && bases.ContainsKey(id);

    /// <summary>按实际运动与柱脚大小提供可用词条。</summary>
    internal static string[] AffixOptions(string basis)
    {
        if (!bases.TryGetValue(basis, out var entry) || entry.Definition.PayOnEffect || !AllowsSlots(entry.Definition)) return [];
        var recipe = entry.Recipe;
        if (recipe.Count != 1 || recipe.SingleActivation) return [];
        if (recipe.Shape is IWorldSpellGroundBurst) return [GatherForce, DeepGatherForce];
        if (Launches(recipe) && recipe.Shape is not (IWorldSpellLaunch or IWorldSpellContacts) && recipe.DurationByStep == null)
            return ["arc", "low_arc", "sky_fall"];
        return [];
    }

    /// <summary>一个主位才能聚势，已有缩短起手的词条仍可并用。</summary>
    internal static bool CanGather(SpellV4Design design) => design?.Arrangement == null &&
        (design?.Cadence == null || design.Cadence.Value.Layout == SpellV4Layout.Tempo);

    /// <summary>以基础术实际产生的结果作为接续候选。</summary>
    internal static IEnumerable<SpellEventKind> FollowResults(string basis)
    {
        if (!bases.TryGetValue(basis, out var main) || main.Definition.PayOnEffect)
            yield break;
        SpellEventKind emitted = RecipeComposer.AvailableEvents(main.Recipe);
        foreach (SpellEventKind result in followResults)
            if ((emitted & result) != 0) yield return result;
    }

    /// <summary>后招须能脱离人物独立执行。</summary>
    internal static bool IsGroundFollow(string basis) =>
        basis != null && bases.TryGetValue(basis, out var entry) && SupportsGroundFollow(entry.Definition, entry.Recipe);

    /// <summary>地面交接沿用修士的规则，能从触点独立飞行的术也可按真实方向接出。</summary>
    internal static SpellV4Follow ContactFollow(string basis, SpellEventKind on, bool directional)
    {
        if (!TryGet(basis, out var definition) || definition.PayOnEffect) return null;
        var recipe = RecipeFor(basis);
        if (!directional)
            return SupportsGroundFollow(definition, recipe) ? SpellV4Follow.AtGround(basis, on) : null;
        if (!AllowsSlots(definition) || recipe.Count != 1 && recipe.Arrangement?.Mode != SpellArrangementMode.Spread ||
            recipe.SingleActivation || recipe.Shape is IWorldSpellLaunch or IWorldSpellContacts or IWorldSpellBody or IWorldSpellMotion)
            return null;
        bool travels = Launches(recipe);
        bool groundedFan = recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still &&
            recipe.Origin == (OriginRule)SpellOrigins.AtSource &&
            (RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Actor) != 0;
        if (!travels && !groundedFan) return null;
        return new SpellV4Follow
        {
            Spell = basis, On = on, Origin = groundedFan ? FollowPoint.Ground : FollowPoint.Result, Aim = FollowPoint.Forward,
            Direction = FollowDirection.Result, Distance = definition.Range,
        };
    }

    /// <summary>常规后招由落点和运动方式判定。专有形体可以声明自己也能在触点独立运作。</summary>
    /// <param name="definition">后招的目标和支付规则。</param>
    /// <param name="recipe">后招实际使用的形体和运动资料。</param>
    /// <param name="savedFirstRules">是否按第一版约定读取已保存的接续。</param>
    private static bool SupportsGroundFollow(BasicSpellDefinition definition, SpellRecipe recipe, bool savedFirstRules = false)
    {
        if (definition.PayOnEffect || definition.TargetMode == ActiveAbilityTargetMode.Object) return false;
        if (recipe.Shape is IWorldSpellContactFollow) return true;
        if (savedFirstRules)
            return definition.TargetMode is ActiveAbilityTargetMode.Point or ActiveAbilityTargetMode.ObjectOrPoint;
        return AllowsSlots(definition) && !recipe.SingleActivation &&
            recipe.Shape is not (IWorldSpellBody or IWorldSpellLaunch or IWorldSpellMotion) &&
            recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still && UsesSlot(recipe);
    }

    /// <summary>验证选定部件并一次性组成正式施放资料，临时草稿无需登记。</summary>
    internal static CompiledSpellV4 CompileDesign(SpellV4Design design)
    {
        design.Validate();
        if (design.IsKnight) return KnightCombat.KnightSpellV4.Compile(design);
        if (!bases.TryGetValue(design.Basis, out var main) || main.Definition.PayOnEffect)
            throw new InvalidDataException("主术尚未开放自行变式");

        bool gathered = design.Affixes.Contains(GatherForce), deepGathered = design.Affixes.Contains(DeepGatherForce);
        if ((gathered || deepGathered) && (!CanGather(design) || gathered && deepGathered ||
            main.Recipe.Shape is not IWorldSpellGroundBurst))
            throw new InvalidDataException("聚势需要可独立放大的地面主位");
        var affixes = new List<SpellAffix>(3);
        foreach (string affixId in design.Affixes)
        {
            if (!affixRules.TryGetValue(affixId, out var affix) ||
                design.Rules != 1 && !AffixOptions(design.Basis).Contains(affixId))
                throw new InvalidDataException("主术不支持词条「" + affixId + "」");
            affixes.Add(affix);
        }

        float followCost = 0f;
        if (design.Follow != null)
        {
            if (design.Follow == design.Basis || !bases.TryGetValue(design.Follow, out var follow) ||
                !SupportsGroundFollow(follow.Definition, follow.Recipe, design.Rules == 1) ||
                !FollowResults(design.Basis).Contains(design.On))
                throw new InvalidDataException("前一招的实际结果无法交给这门后招");
            bool onFinalArrival = (design.Cadence?.Mode ?? design.Arrangement?.Mode) == SpellArrangementMode.Route &&
                design.On == SpellEventKind.Arrived;
            affixes.Add(SpellV4Follow.AtGround(design.Follow, design.On).Build(follow.Recipe, follow.Definition,
                oncePerCast: true, finalRoutePart: onFinalArrival));
            followCost = follow.Definition.Cost;
        }

        SpellRecipe recipe = RecipeComposer.Compose(main.Recipe, affixes.ToArray());
        if (design.Arrangement != null) recipe = ApplySavedArrangement(design.Basis, recipe, design.Arrangement);
        if (design.Cadence is { } cadence) recipe = ApplyCadence(design.Basis, recipe, cadence);
        if (recipe.Shape is IWorldSpellBody body && !body.CanSchedule(recipe))
            throw new InvalidDataException("人物只能沿可通行的实际路线施法");
        float spread = recipe.Arrangement?.Mode == SpellArrangementMode.Pulse ? 0f :
            Mathf.Max(0, recipe.Count - main.Recipe.Count) * .65f;
        int components = design.Affixes.Length + (design.Arrangement != null || design.Cadence.HasValue ? 1 : 0);
        float concentration = deepGathered ? 1.25f : gathered ? .65f : 0f;
        float cost = Mathf.Ceil(main.Definition.Cost * (1f + spread + .15f * components + concentration) + followCost);
        string id = design.Identity();
        var definition = WithRecipe(id, main.Definition, recipe, main.Definition.Label, cost: cost,
            basisId: design.Basis, follow: design.Follow);
        return new CompiledSpellV4(design, definition, recipe);
    }
}
