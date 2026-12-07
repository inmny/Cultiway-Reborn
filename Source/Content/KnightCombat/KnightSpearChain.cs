using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>长枪动作资料和真实起手距离。</summary>
internal static class KnightSpearChain
{
    /// <summary>挑飞与空中追刺由一次施放的两个接触窗口处理。</summary>
    internal enum Move { Breach, Wheel, Pursuit, Groundbreak, Return }

    /// <summary>同一份范围用于正常受理和自主选择。</summary>
    private static readonly float[] Ranges = [7f, 2.7f, 2.7f, 3.3f, 4f];
    /// <summary>落地震枪的地面影响半径。</summary>
    internal const float GroundRadius = 2.34f;

    /// <summary>用骑士的正常学习、斗气和武器入口登记各招。</summary>
    internal static KnightTechniqueActiveUseProfile Create(Move move)
    {
        var motion = BodyActionCatalog.Load(move switch
        {
            Move.Breach => "knight-spear-breach",
            Move.Wheel => "knight-spear-wheel",
            Move.Pursuit => "knight-spear-pursuit",
            Move.Groundbreak => "knight-spear-groundbreak",
            _ => "knight-spear-riding-return"
        });
        float range = Ranges[(int)move];
        bool area = move is Move.Wheel or Move.Groundbreak;
        float radius = area ? move == Move.Wheel ? 1.55f : GroundRadius : .55f;
        return new KnightTechniqueActiveUseProfile
        {
            Maneuver = new KnightManeuverUse(move switch
            {
                Move.Breach => KnightManeuver.Charge, Move.Wheel => KnightManeuver.Sweep,
                Move.Pursuit => KnightManeuver.Lift, Move.Groundbreak => KnightManeuver.Ground,
                _ => KnightManeuver.Turn
            }, move == Move.Breach ? 2.4f : 0f, range),
            CastMobility = ActiveAbilityCastMobility.BriefStop,
            TargetRelation = SkillUseTargetRelation.Hostile,
            Construction = motion,
            UseCondition = context => Valid(context.Caster, move, context.Target),
            ResolveRange = _ => range,
            ResolveEffectRadius = _ => radius,
            ResolveAiWeight = context => move == Move.Breach && KnightTechniqueAiRules.CountGroundHostiles(context.Caster.Base, 7f) >= 3 ? 10 : 0,
            ResolveTacticalProfile = _ => new ActiveAbilityTacticalProfile(2.1f, 0f, 0f, 1.1f, 1.6f, 12f,
                area || move == Move.Breach ? 3f : 1f, area ? SkillImpactKind.Wave : SkillImpactKind.Piercing)
        };
    }

    /// <summary>战技只追仍可攻击、并且到作用一侧有通路的真实目标。</summary>
    private static bool Valid(ActorExtend caster, Move move, BaseSimObject target) =>
        target is Actor && KnightTechniqueRuntimeService.IsValidGroundTarget(caster, target,
            move == Move.Breach ? 2.4f : 0f, Ranges[(int)move]) &&
        KnightTechniqueRuntimeService.IsStraightPathClear(caster.Base.current_position, target.current_position);

}
