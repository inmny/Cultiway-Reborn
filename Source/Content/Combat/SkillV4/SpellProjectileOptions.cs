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

    /// <summary>有实际飞行与地面接触的独立法体可以由远端出手。</summary>
    internal static bool CanReleaseRemotely(SpellRecipe recipe) => recipe.Shape is ISpellOverheadStrike ||
        recipe.Shape is not (IWorldSpellContacts or IWorldSpellLaunch or IWorldSpellBody) &&
        recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
        (recipe.Contact.Query & SpellEventKind.Ground) != 0;

    internal static Vector3 Outlet(Vector3 slot, Vector2 heading, bool overhead) => overhead
        ? new Vector3(slot.x, slot.y, CloudHeight)
        : new Vector3(slot.x - heading.x * 1.45f, slot.y - heading.y * 1.45f, CloudHeight);

    internal static readonly OriginRule Origin = (in CastAim aim, Vector3 slot) => Outlet(slot, aim.Forward, false);

    internal static bool CanPierce(SpellRecipe recipe) =>
        (recipe.Contact.Stop & SpellEventKind.Actor) != 0 &&
        recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
        (recipe.Shape is ISpellPenetratingProjectile || recipe.Shape is not (IWorldSpellContacts or IWorldSpellBody or IWorldSpellMotion)) &&
        recipe.Effects.Any(rule => rule.ConfirmsDirectHit);

    internal static void AddNaming(SkillNamingContext context, SpellV4Design design)
    {
        foreach (string id in design.Affixes)
        {
            if (id is not (Guard or Pierce or Remote or SpellMaterialEffects.ConductionId)) continue;
            context.Modifiers.Add(new SkillNamingModifier
            {
                Id = id, Kind = "Interaction", ValueTier = 1, Rarity = SkillModifierRarity.Rare,
                LocalizedName = LMTools.GetOrKey("Cultiway.SkillV4.Interaction." + id),
            });
        }
    }
}
