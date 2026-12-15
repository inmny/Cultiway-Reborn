using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>随移动形态继承的步法。词条、换阵和后招共用同一套起落与轨迹表现。</summary>
internal enum StepKind { Retreat, Shade, Wind, Void, Grapple, Stone, Thunder, Fish, Wave }

/// <summary>只由实际移动施术者的形态提供。挥击、护体等控制姿态的法术不参与。</summary>
internal interface ICombatTravel
{
    /// <summary>成品保留原来的点选方向、步长和起步条件。</summary>
    CombatTravel Travel { get; }

    /// <summary>脚下留下的痕迹，由移动方式决定。</summary>
    StepKind Step { get; }
}

/// <summary>战术层以实际脚点和法体轨迹估算落脚。距离和费用读成品，完整路线仍交原术复核。</summary>
internal readonly struct CombatTravel(float Minimum = 0, float Fixed = 0, bool Backward = false,
    float Delay = 0, bool Strikes = false)
{
    /// <summary>最短路程、固定步幅和离手后的额外等待。</summary>
    private readonly float minimum = Minimum, distance = Fixed, delay = Delay;
    /// <summary>反向点选和落地打击。</summary>
    private readonly bool backward = Backward, strikes = Strikes;

    /// <summary>先取合法意向，再按第一段的真实时间估计能否脱离，连续路线的终点取最后一段。</summary>
    internal static bool Plan(Actor actor, BasicSpellDefinition spell, SpellRecipe recipe, Vector2 goal,
        CombatExchange window, double now, out CombatStep result)
    {
        result = default;
        if (recipe?.Shape is not ICombatTravel motion || recipe.Count > 1 && recipe.Arrangement?.Mode != SpellArrangementMode.Route)
            return false;
        var travel = motion.Travel;
        Vector2 from = actor.current_position;
        if (travel.strikes && window == null && actor.attack_target is Actor target && target.isAlive() &&
            (target.current_position - from).sqrMagnitude <= spell.Range * spell.Range)
            goal = target.current_position;
        Vector2 direction = (goal - from).normalized;
        if (direction == Vector2.zero) return false;
        float reach = spell.Range - .005f;
        float length = travel.distance > 0f ? travel.distance * recipe.Size.y :
            Mathf.Clamp(Vector2.Distance(from, goal), travel.minimum + .005f, reach);
        Vector2 landing = from + direction * length;
        Vector2 aim = from + direction * (travel.backward ? -1f : Mathf.Min(length, reach));
        if (!spell.CanAim(actor, new ActiveAbilityTarget(null, aim, attackKingdom: actor.kingdom))) return false;
        Vector2 first = landing;
        float extra = 0;
        if (recipe.Arrangement is { Mode: SpellArrangementMode.Route } route)
        {
            var input = new CastAim(from, aim, direction);
            first = route.Aim(input, route.Slots[0]).Target;
            landing = route.Aim(input, route.Slots[route.Slots.Length - 1]).Target;
            extra = route.Slots[route.Slots.Length - 1].Delay * .001f;
        }
        var step = new CastStep(from, first, (first - from).normalized, 0f, 0, shape: recipe.Shape);
        float duration = recipe.DurationByStep?.Invoke(step) ?? recipe.Duration;
        if (window != null)
        {
            float lead = (float)(window.ActiveFrom - now) - recipe.Preparation - travel.delay;
            if (lead <= 0 || window.InPath(landing)) return false;
            float age = duration * Mathf.Clamp01(lead / Mathf.Max(.001f, duration - travel.delay));
            if (window.InPath(recipe.Trajectory(step, age))) return false;
        }
        result = new CombatStep(aim, landing, recipe.Preparation + duration + extra, recipe.AfterTravel,
            recipe.UpfrontCost + recipe.EffectCost, travel.strikes, recipe.Trajectory(step, duration * .5f).z);
        return true;
    }
}
