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
    /// <summary>用原术的出手点规则判断地面位置是否随阵位改变。</summary>
    private static bool UsesSlot(SpellRecipe recipe)
    {
        var aim = new CastAim(Vector3.zero, Vector3.right * 5f, Vector2.right);
        return (Vector2)(recipe.Origin(aim, aim.Target + Vector3.up) - recipe.Origin(aim, aim.Target)) == Vector2.up;
    }

    /// <summary>锁定一个人或物的术保留原有受术者，允许点地的术可以布独立阵位。</summary>
    private static bool AllowsSlots(BasicSpellDefinition definition) =>
        definition.TargetMode is ActiveAbilityTargetMode.Point or ActiveAbilityTargetMode.ObjectOrPoint &&
        definition.PrepareTarget == null && !definition.PrepareWithAim;

    /// <summary>以离手后的实际接触判断哪些飞行术可以有不同的弹道方向。</summary>
    private static bool Launches(SpellRecipe recipe) =>
        recipe.Shape is not (IWorldSpellBody or IWorldSpellMotion) &&
        recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
        (recipe.Contact.Stop & (SpellEventKind.Actor | SpellEventKind.Ground | SpellEventKind.Obstacle)) != 0;

    /// <summary>可在移动中完成起手的离身法体，依赖人物持续操作或本体碰撞的动作保留原有限制。</summary>
    internal static bool CanMoveDuringCast(SpellRecipe recipe) => recipe != null && !recipe.NeedsMotion &&
        !recipe.SelfTarget && !recipe.WornProtection && recipe.Contact.Barrier <= 0f && recipe.Shape is not IWorldSpellBody &&
        (Launches(recipe) || recipe.Shape is ISpellOverheadStrike or GroundAreaV4.AreaShape || recipe.Source?.DeliversProjectile == true);

    /// <summary>正式受理预检编排出的分段路线，行进开始后再从实际脚点核对。</summary>
    private static bool CanPlanRoute(Actor caster, ActiveAbilityTarget target, SpellRecipe recipe, string ability)
    {
        if (caster == null || target.Object != null || recipe.Shape is not IWorldSpellRoute route) return false;
        Vector2 origin = caster.current_position;
        var aim = new CastAim(origin, target.Position, (Vector2)target.Position - origin);
        Vector2 from = origin;
        foreach (SpellSlot slot in recipe.Arrangement.Slots)
        {
            Vector3 goal = recipe.Arrangement.Aim(aim, slot).Target;
            if (!route.CanTraverse(caster, from, new ActiveAbilityTarget(null, goal, worldScope: target.WorldScope), ability))
                return false;
            from = goal;
        }
        return true;
    }

    /// <summary>第二版存档直接记录阵位。核对旧版约定后沿原样恢复。</summary>
    private static SpellRecipe ApplySavedArrangement(string basis, SpellRecipe recipe, SpellArrangement arrangement)
    {
        if (arrangement.Slots == null || arrangement.Slots.Length > 3 ||
            !ArrangementOptions(basis).Any(option => option.Mode == arrangement.Mode &&
                IsIndependent(bases[basis].Recipe, option.Layout) == arrangement.Independent) ||
            !ValidSavedSlots(recipe, arrangement))
            throw new InvalidDataException("阵位、节拍或人物路线与原术不符");

        recipe.Windup += arrangement.Preparation * .001f;
        if (arrangement.Mode == SpellArrangementMode.Tempo) return recipe;
        recipe.Arrangement = arrangement;
        recipe.Count = arrangement.Slots.Length;
        if (arrangement.Mode == SpellArrangementMode.Route)
            recipe.Interval = arrangement.Slots[1].Delay * .001f;
        return recipe;
    }

    /// <summary>只校验第二版存档的固定阵位和时点。</summary>
    private static bool ValidSavedSlots(SpellRecipe recipe, SpellArrangement arrangement)
    {
        SpellSlot[] slots = arrangement.Slots;
        if (arrangement.Mode == SpellArrangementMode.Tempo)
            return slots.Length == 0 && arrangement.Preparation is >= -150 and <= -20 &&
                recipe.Windup + arrangement.Preparation * .001f >= .043f;

        if (arrangement.Preparation != 0 || slots.Length < 2 || slots[0].Delay != 0)
            return false;
        int previous = 0;
        foreach (SpellSlot slot in slots)
        {
            if (slot.Delay < previous || slot.Delay > 5000) return false;
            if (!arrangement.Independent && slot.Delay != previous && (slot.Delay - previous) * .001f < recipe.Windup)
                return false;
            previous = slot.Delay;
        }

        return arrangement.Mode switch
        {
            SpellArrangementMode.Spread => slots.Length == 3 && slots.All(slot =>
                slot.Power == 100 && slot.Turn is >= -25 and <= 25 && slot.Side is >= -24 and <= 24 &&
                slot.Forward is >= -24 and <= 24) &&
                slots.Select(slot => (slot.Forward, slot.Side, slot.Turn)).Distinct().Count() == slots.Length,
            SpellArrangementMode.Pulse => slots.Length == 2 && slots.All(slot =>
                slot.Forward == 0 && slot.Side == 0 && slot.Turn == 0 && slot.Power is >= 10 and <= 90) &&
                slots.Sum(slot => slot.Power) == 100 && slots[1].Delay > 0,
            SpellArrangementMode.Route => slots.Length == 2 && slots[0].Forward is >= 350 and <= 650 &&
                slots[0].Side is >= -4 and <= 4 && slots[1].Forward == 1000 && slots[1].Side == 0 &&
                slots.All(slot => slot.Turn == 0 && slot.Power == 100) &&
                slots[1].Delay * .001f >= recipe.Windup + recipe.Duration + recipe.AfterTravel + .025f,
            _ => false,
        };
    }
}
