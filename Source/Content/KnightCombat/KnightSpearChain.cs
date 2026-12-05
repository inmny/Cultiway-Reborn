using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>长枪的动作资料、接续顺序与贯阵选位。</summary>
internal static class KnightSpearChain
{
    /// <summary>挑飞与空中追刺由一次施放的两个接触窗口处理。</summary>
    internal enum Move { Breach, Wheel, Pursuit, Groundbreak, Return }

    /// <summary>同一份范围用于正常受理和自主选择。</summary>
    private static readonly float[] Ranges = [7f, 2.7f, 2.7f, 3.3f, 4f];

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
        float radius = area ? move == Move.Wheel ? 1.55f : 2.34f : .55f;
        return new KnightTechniqueActiveUseProfile
        {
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

    /// <summary>按稳定能力编号识别枪骑自己掌握的招式。</summary>
    internal static string Id(Move step) => (step switch
    {
        Move.Breach => KnightTechniques.SpearBreach,
        Move.Wheel => KnightTechniques.SpearWheel,
        Move.Pursuit => KnightTechniques.SpearPursuit,
        Move.Groundbreak => KnightTechniques.SpearGroundbreak,
        _ => KnightTechniques.SpearRidingReturn
    }).id;

    /// <summary>用实际招式编号辨别同一份底招，词条变式保留底招的动作编号。</summary>
    internal static bool TryMove(string id, out Move move)
    {
        for (int i = 0; i < Ranges.Length; i++)
            if (id == Id((Move)i)) { move = (Move)i; return true; }
        move = default;
        return false;
    }

    /// <summary>枪的高阶后招只能在相符的抢拍窗口中自主施放。</summary>
    internal static bool Allows(Move before, Move after) => (before, after) is (Move.Breach, Move.Wheel)
        or (Move.Wheel, Move.Pursuit or Move.Groundbreak) or (Move.Pursuit, Move.Groundbreak)
        or (Move.Groundbreak, Move.Return);

    /// <summary>按原来的枪势与距离接招，共用入口管理动作和费用。</summary>
    internal static bool Choose(ActorExtend caster, KnightTechniqueChains.Opportunity state, ListPool<Actor> enemies, bool linked)
    {
        if (!linked) return enemies.Count >= 3 && Use(Move.Breach);
        if (!TryMove(state.Technique.id, out Move previous)) return false;
        return previous switch
        {
            Move.Breach => Use(Move.Wheel),
            Move.Wheel => Use(Move.Pursuit) || Use(Move.Groundbreak),
            Move.Pursuit => Use(Move.Groundbreak),
            Move.Groundbreak => Use(Move.Return),
            _ => false
        };

        bool Use(Move move) => KnightTechniqueChains.TryUse(caster, KnightTechniqueCatalog.Get(Id(move)), enemies,
            candidate => Valid(caster, move, candidate) ? Score(caster.Base, move, candidate, enemies, state.Forward)
                : float.NegativeInfinity, continues: linked);
    }

    /// <summary>贯阵、扫击和震枪看实际覆盖，回马枪择身后，挑飞优先可追上的活目标。</summary>
    private static float Score(Actor source, Move move, Actor candidate, ListPool<Actor> enemies, Vector2 previous)
    {
        Vector2 start = source.current_position;
        Vector2 delta = candidate.current_position - start;
        float distance = delta.magnitude;
        Vector2 forward = delta.normalized;
        float score = -distance;
        if (move == Move.Return) score -= 3f * Vector2.Dot(previous, forward);
        if (move == Move.Pursuit)
        {
            if (distance > 1.83f) return float.NegativeInfinity;
            // 太脆弱的目标很可能在挑飞时就已倒下。优先找仍能承受第一下的对手。
            score += Mathf.Min(candidate.getHealth() / Mathf.Max(1f, source.stats[strings.S.damage]), 1.35f);
            score -= candidate.getWeaponAsset()?.group_id == "shield" ? 2f : 0f;
        }
        if (move is Move.Breach or Move.Wheel or Move.Groundbreak)
            foreach (Actor near in enemies)
            {
                Vector2 offset = near.current_position - start;
                float along = Vector2.Dot(forward, offset);
                float side = Mathf.Abs(forward.x * offset.y - forward.y * offset.x);
                bool reaches = move switch
                {
                    Move.Breach => along > .22f && along < distance + .85f && side < .80f,
                    Move.Wheel => offset.sqrMagnitude <= 7.3f && along > -.10f,
                    _ => (offset - delta * .55f).sqrMagnitude <= 4.5f
                };
                if (reaches) score += 3.0f;
            }
        return score;
    }
}
