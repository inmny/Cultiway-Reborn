using System.Linq;
using Cultiway.Core;
using Cultiway.Core.AIGCLib;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>自定义找触点的法体能排除已经碰过的人，便可使用共用续行。</summary>
internal interface ISpellPenetratingProjectile { }

/// <summary>沿竖直通路从云层出手的形体，实际结算仍使用地面阵位。</summary>
internal interface ISpellOverheadStrike { }

internal static class SpellProjectileOptions
{
    internal const string Guard = "intercept_before_release", Pierce = "pierce_on_damage", Remote = "remote_release";
    internal const float CloudHeight = 6.8f;

    internal static bool CanPierce(SpellRecipe recipe) =>
        (recipe.Contact.Stop & SpellEventKind.Actor) != 0 &&
        recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
        (recipe.Shape is ISpellPenetratingProjectile || recipe.Shape is not (IWorldSpellContacts or IWorldSpellBody or IWorldSpellMotion)) &&
        recipe.Effects.Any(rule => rule.ConfirmsDirectHit);

    internal static void AddNaming(SkillNamingContext context, SpellV4Design design)
    {
        foreach (string id in design.Affixes)
        {
            if (id is not (Guard or Pierce or SpellMaterialEffects.ConductionId) && !SpellV4Catalog.IsSource(id)) continue;
            context.Modifiers.Add(new SkillNamingModifier
            {
                Id = id, Kind = "Interaction", ValueTier = id.EndsWith("_master") ? 3 : SpellV4Catalog.IsExpanded(id) ? 2 : 1, Rarity = SkillModifierRarity.Rare,
                LocalizedName = LMTools.GetOrKey("Cultiway.SkillV4.Interaction." + id),
            });
        }
    }
}
