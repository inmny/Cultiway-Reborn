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

/// <summary>自带接触查询的投射物可改用云口出手，继续使用原弹道及地面结算。</summary>
internal interface ISpellRemoteFlight { }

/// <summary>沿阵位下落的独立法体保留原下降曲线和水平方向。</summary>
internal interface ISpellRemoteDrop : ISpellRemoteFlight { }

internal static class SpellProjectileOptions
{
    internal const string Guard = "intercept_before_release", Pierce = "pierce_on_damage", Remote = "remote_release";
    internal const float CloudHeight = 6.8f;

    /// <summary>有实际飞行与地面接触的独立法体可以由远端出手。</summary>
    internal static bool CanReleaseRemotely(SpellRecipe recipe) => recipe.Shape is ISpellOverheadStrike ||
        recipe.Shape is not (IWorldSpellBody or IWorldSpellMotion) &&
        recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
        (recipe.Contact.Query & SpellEventKind.Ground) != 0 &&
        (recipe.Shape is ISpellRemoteFlight || recipe.Shape is not (IWorldSpellContacts or IWorldSpellLaunch));

    /// <summary>雷路在上方接通，飞行法体从执行器收到的实际云口离开。</summary>
    internal static Vector3 Outlet(SpellInstance part) => part.Step.Shape is ISpellOverheadStrike
        ? new Vector3(part.Step.Origin.x, part.Step.Origin.y, CloudHeight)
        : part.Step.Origin;

    /// <summary>变更出手点。已有独立下坠曲线的法体保留自己的落势。</summary>
    internal static void ConfigureRemoteRelease(SpellRecipe recipe)
    {
        recipe.Windup = Mathf.Max(recipe.Windup, .64f);
        if (recipe.Shape is ISpellOverheadStrike) return;

        OriginRule original = recipe.Origin;
        bool keepDirection = recipe.Shape is ISpellRemoteDrop;
        recipe.Origin = (in CastAim aim, Vector3 slot) =>
        {
            Vector3 outlet = keepDirection ? original(aim, slot) : slot - (Vector3)aim.Forward * 1.45f;
            outlet.z = Mathf.Max(CloudHeight, outlet.z);
            return outlet;
        };
        if (recipe.Shape is ISpellRemoteFlight) return;
        recipe.Trajectory = SpellTrajectories.ToAim(.72f);
        recipe.Duration = .78f;
    }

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
