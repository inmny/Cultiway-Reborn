using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Catalog
{
    /// <summary>首批能改变实际执行的词条，按形态开放。</summary>
    private static readonly Dictionary<string, SpellAffix> creativeAffixes = new(StringComparer.Ordinal)
    {
        ["two_beats"] = new() { Count = 2, Spacing = 0f, Interval = .30f },
        ["three_beats"] = new() { Count = 3, Spacing = 0f, Interval = .48f },
        ["row_three"] = new() { Layout = SpellLayout.Line, Count = 3, Spacing = 3.4f, Interval = .23f },
        ["column_three"] = new() { Layout = SpellLayout.Column, Count = 3, Spacing = 1.6f, Interval = .20f },
        ["arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.54f, 2.6f), Duration = .60f },
        ["low_arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.39f, .80f), Duration = .42f },
        ["sky_fall"] = new() { Origin = SpellOrigins.AboveSlot(5.5f), Trajectory = SpellTrajectories.ToAim(.72f), Duration = .78f },
        ["wave_line"] = new() { Trajectory = SpellTrajectories.ToAim(.48f), Duration = .54f },
    };

    /// <summary>接受共用编排和运动的术式，以及无需原施术者重新行动的落地后招。</summary>
    private static readonly IReadOnlyDictionary<string, string[]> creativeStyles = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["v4.fireball"] = ["row_three", "column_three", "arc", "low_arc", "sky_fall"],
        ["v4.water_orb"] = ["row_three", "column_three", "sky_fall"],
        ["v4.hail_fall"] = ["row_three", "column_three", "sky_fall"],
        ["v4.ice_screen"] = ["row_three", "column_three"],
        ["v4.water_veil"] = ["row_three", "column_three"],
        ["v4.venom_mist"] = ["row_three", "column_three"],
        ["v4.healing_rain"] = ["row_three", "column_three"],
        ["v4.flame_ring"] = ["two_beats", "three_beats"],
        ["v4.spring_heal"] = ["two_beats", "three_beats"],
        ["v4.wave_stride"] = ["wave_line"],
        ["v4.lightning"] = [],
        ["v4.poison_pool"] = ["row_three", "column_three"],
        ["v4.fire_pillar"] = [],
        ["v4.frost_bank"] = ["row_three", "column_three"],
        ["v4.lightning_lane"] = [],
    };

    /// <summary>独立地表效果可在结果位置产生，不接管人物控制或另行支付。</summary>
    private static readonly HashSet<string> groundFollows = new(StringComparer.Ordinal)
    {
        "v4.poison_pool", "v4.fire_pillar", "v4.ice_screen", "v4.water_veil", "v4.frost_bank",
        "v4.lightning", "v4.lightning_lane", "v4.spring_ring",
    };

    /// <summary>能向地面后招交接真实位置的效果，顺序用于稳定选取。</summary>
    private static readonly SpellEventKind[] followResults =
        [SpellEventKind.Damage, SpellEventKind.Intercepted, SpellEventKind.Arrived, SpellEventKind.Ground, SpellEventKind.Healed];

    /// <summary>大部分基础术依照自身的默认配置进入学习候选。</summary>
    internal static bool IsBasis(string id) => id != null && bases.ContainsKey(id);

    /// <summary>从已开放部件读取可选词条。</summary>
    internal static string[] AffixOptions(string basis) => creativeStyles.TryGetValue(basis, out var options) ? options : [];

    /// <summary>以基础术实际产生的结果作为接续候选。</summary>
    internal static IEnumerable<SpellEventKind> FollowResults(string basis)
    {
        if (!creativeStyles.ContainsKey(basis) || !bases.TryGetValue(basis, out var main) || main.Definition.PayOnEffect)
            yield break;
        SpellEventKind emitted = RecipeComposer.AvailableEvents(main.Recipe);
        foreach (SpellEventKind result in followResults)
            if ((emitted & result) != 0) yield return result;
    }

    /// <summary>后招须能脱离人物独立执行。</summary>
    internal static bool IsGroundFollow(string basis) => basis != null && groundFollows.Contains(basis);

    /// <summary>验证选定部件并一次性组成正式施放资料，临时草稿无需登记。</summary>
    internal static CompiledSpellV4 CompileDesign(SpellV4Design design)
    {
        design.Validate();
        if (!bases.TryGetValue(design.Basis, out var main) || main.Definition.PayOnEffect ||
            !creativeStyles.TryGetValue(design.Basis, out var allowed))
            throw new InvalidDataException("主术尚未开放自行变式");

        var affixes = new List<SpellAffix>(3);
        foreach (string affixId in design.Affixes)
        {
            if (!allowed.Contains(affixId)) throw new InvalidDataException("主术不支持词条「" + affixId + "」");
            affixes.Add(creativeAffixes[affixId]);
        }

        float followCost = 0f;
        if (design.Follow != null)
        {
            if (design.Follow == design.Basis || !IsGroundFollow(design.Follow) ||
                !bases.TryGetValue(design.Follow, out var follow) || follow.Definition.PayOnEffect ||
                follow.Definition.TargetMode is not (ActiveAbilityTargetMode.Point or ActiveAbilityTargetMode.ObjectOrPoint) ||
                !FollowResults(design.Basis).Contains(design.On))
                throw new InvalidDataException("前一招的实际结果无法交给这门后招");
            affixes.Add(SpellV4Follow.AtGround(design.Follow, design.On).Build(follow.Recipe, follow.Definition, oncePerCast: true));
            followCost = follow.Definition.Cost;
        }

        SpellRecipe recipe = RecipeComposer.Compose(main.Recipe, affixes.ToArray());
        if (recipe.Shape is IWorldSpellBody body && !body.CanSchedule(recipe))
            throw new InvalidDataException("人物只能沿可通行的实际路线施法");
        float spread = Mathf.Max(0, recipe.Count - main.Recipe.Count) * .65f;
        float cost = Mathf.Ceil(main.Definition.Cost * (1f + spread + .15f * design.Affixes.Length) + followCost);
        string id = design.Identity();
        var definition = WithRecipe(id, main.Definition, recipe, main.Definition.Label, cost: cost,
            basisId: design.Basis, follow: design.Follow);
        return new CompiledSpellV4(design, definition, recipe);
    }
}
