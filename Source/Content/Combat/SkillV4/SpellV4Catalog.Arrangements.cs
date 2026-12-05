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

    /// <summary>全目录从原术的作用方式得到相容的候选。固定能力无需在此逐项登记。</summary>
    internal static IEnumerable<SpellArrangement> ArrangementOptions(string basis)
    {
        if (!bases.TryGetValue(basis, out var entry)) yield break;
        var (definition, recipe) = entry;
        if (definition.PayOnEffect || recipe.SingleActivation) yield break;

        if (recipe.Shape is IWorldSpellBody body)
        {
            if (body is IWorldSpellRoute { ContinuesFromArrival: true })
            {
                int gap = Mathf.CeilToInt((recipe.Windup + recipe.Duration + recipe.AfterTravel + .09f) * 1000f);
                yield return new SpellArrangement { Mode = SpellArrangementMode.Route,
                    Slots = [new(500, 3, 0, 0), new(1000, 0, 0, gap)] };
                yield return new SpellArrangement { Mode = SpellArrangementMode.Route,
                    Slots = [new(500, -3, 0, 0), new(1000, 0, 0, gap)] };
            }
            yield break;
        }

        if (recipe.Windup >= .065f)
        {
            int saved = Mathf.Clamp(Mathf.RoundToInt(recipe.Windup * 310f), 20, 150);
            yield return new SpellArrangement { Mode = SpellArrangementMode.Tempo, Preparation = -saved };
        }
        if (recipe.Count != 1) yield break;

        if (recipe.SharesEffect)
        {
            int recoveryBeat = Mathf.Max(430, Mathf.CeilToInt(recipe.Windup * 1000f) + 100);
            yield return new SpellArrangement { Mode = SpellArrangementMode.Pulse,
                Slots = [new(0, 0, 0, 0, 68), new(0, 0, 0, recoveryBeat, 32)] };
        }

        if (!AllowsSlots(definition) || definition.Range < 2.2f) yield break;
        bool positioned = UsesSlot(recipe);
        bool flying = Launches(recipe);
        if (!positioned && !flying) yield break;

        int baseWidth = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(definition.Range * .55f, definition.Radius * 2.8f)), 4, 16);
        if (recipe.Contact.Barrier > 0f)
        {
            var frame = new SpellFrame(Vector3.zero, Vector2.right, recipe.Size, 0f, 0f, 0);
            int barrierWidth = Mathf.RoundToInt(recipe.Shape.Measure(frame).Half.x * 5f);
            baseWidth = Mathf.Clamp(Mathf.Max(baseWidth, barrierWidth), 4, Mathf.Clamp((int)(definition.Range * 2.8f), 4, 19));
        }
        int baseBeat = positioned && !flying ? 300 : Mathf.Max(340, Mathf.CeilToInt(recipe.Windup * 1000f) + 100);
        for (int setting = 0; setting < 2; setting++)
        {
            int width = baseWidth + setting * 3;
            int beat = baseBeat + setting * 120;
            int angle = flying && !positioned ? 13 + setting * 8 : 0;
            int lateral = angle == 0 ? width : 0;
            bool independent = positioned && !flying;
            yield return new SpellArrangement
            {
                Mode = SpellArrangementMode.Spread, Independent = independent,
                Slots = [new(0, 0, 0, 0), new(0, -lateral, -angle, 0), new(0, lateral, angle, 0)],
            };
            yield return new SpellArrangement
            {
                Mode = SpellArrangementMode.Spread, Independent = independent,
                Slots = [new(0, 0, 0, 0), new(0, -lateral, -angle, beat), new(0, lateral, angle, beat)],
            };
            yield return new SpellArrangement
            {
                Mode = SpellArrangementMode.Spread, Independent = independent,
                Slots = [new(-width / 2, 0, 0, 0), new(0, 0, 0, beat), new(width / 2, 0, 0, beat * 2 + 90)],
            };
            if (positioned)
                yield return new SpellArrangement
                {
                    Mode = SpellArrangementMode.Spread, Independent = independent,
                    Slots = [new(-2, -width, -12, 0), new(2, 0, 0, beat),
                        new(-2, width, 12, beat + (independent ? 145 : Mathf.Max(145, beat - 60)))],
                };
        }
    }

    /// <summary>验证存档里的完整编排仍符合该术真实约束，再交给共用排程。</summary>
    private static SpellRecipe ApplyArrangement(string basis, SpellRecipe recipe, SpellArrangement arrangement)
    {
        if (arrangement.Slots == null || arrangement.Slots.Length > 3 ||
            !ArrangementOptions(basis).Any(option => option.Mode == arrangement.Mode && option.Independent == arrangement.Independent) ||
            !ValidSlots(recipe, arrangement))
            throw new InvalidDataException("阵位、节拍或人物路线与原术不符");

        recipe.Windup += arrangement.Preparation * .001f;
        if (arrangement.Mode == SpellArrangementMode.Tempo) return recipe;
        recipe.Arrangement = arrangement;
        recipe.Count = arrangement.Slots.Length;
        if (arrangement.Mode == SpellArrangementMode.Route)
            recipe.Interval = arrangement.Slots[1].Delay * .001f;
        return recipe;
    }

    /// <summary>按实际作用和数值范围校验已选参数，读档沿用存下来的阵位。</summary>
    private static bool ValidSlots(SpellRecipe recipe, SpellArrangement arrangement)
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
