using Cultiway.Content.Libraries;
using Cultiway.Content.Combat;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.KnightCombat.KnightTechniques;

namespace Cultiway.Content.KnightCombat;

/// <summary>各兵器在真实结果之后选择适合的身位与下一拍。</summary>
internal static class KnightWeaponChains
{
    /// <summary>共用正式受理。每种兵器只关心附近的敌人、真实结果和下一个落脚点。</summary>
    internal static bool Choose(ActorExtend caster, string group, KnightTechniqueChains.Opportunity state,
        ListPool<Actor> enemies, bool linked)
    {
        Actor source = caster.Base;
        Vector2 start = source.current_position;
        int near = 0, threats = 0;
        foreach (Actor enemy in enemies)
        {
            float range = (enemy.current_position - start).sqrMagnitude;
            if (range <= 6.25f) near++;
            if (range <= 12.25f && enemy.attack_target == source) threats++;
        }
        var previous = linked ? state.Technique : null;
        return group switch
        {
            "sword" => Sword(),
            "shield" => Shield(),
            "axe" => Axe(),
            "hammer" => Hammer(),
            _ => Bow()
        };

        bool Sword()
        {
            if (linked && state.Hit && previous != LegendaryFlurry)
            {
                if (near > 0 && previous != SwordCrosscut && Use(SwordCrosscut, .35f, 2.65f, avoidPrevious: true, continues: true)) return true;
                if (near <= 2 && Use(LegendaryFlurry, 0f, 1.7f, same: true, strong: true, continues: true)) return true;
                if (previous != CommittedStrike && Use(CommittedStrike, 0f, 1.6f, continues: true)) return true;
            }
            return Use(SwordSideRiposte, 0f, 2.2f) || threats > 0 && near <= 2 && Use(CounterStance, 0f, 1.55f) ||
                   near > 1 && Use(SwordCrosscut, .35f, 2.65f);
        }

        bool Shield()
        {
            if (linked && state.Blocked && Use(ShieldAdvance, 0f, 2.65f, same: true, continues: true)) return true;
            if (linked && state.Hit && previous == ShieldAdvance && threats > 0 &&
                Use(ShieldCover, 0f, 3.35f, avoidPrevious: true, coming: true, continues: true)) return true;
            if (Use(ShieldCover, 0f, 3.35f, helpsAlly: true)) return true;
            return threats > 0 && (Use(ShieldRiposte, 0f, 2.55f, coming: true) ||
                Use(ShieldCover, 0f, 3.35f, coming: true) || Use(ShieldBrace, 0f, 2.5f, coming: true));
        }

        bool Axe()
        {
            if (linked && state.Hit)
            {
                if (previous == AxeHook && state.MovedTarget && near > 1 && Use(AxeReturn, 0f, 2.35f, continues: true)) return true;
                if (previous != AxeCleave && Use(AxeCleave, 0f, 2.40f, same: previous == AxeHook && state.MovedTarget, continues: true)) return true;
                if (previous != AxeReturn && Use(AxeReturn, 0f, 2.35f, continues: true)) return true;
            }
            return Use(AxeHook, .6f, 2f) || near > 1 && Use(AxeReturn, 0f, 2.35f);
        }

        bool Hammer()
        {
            if (linked && state.Hit && previous == HammerShove)
            {
                if (near > 1 && Use(HammerQuake, 0f, 2.55f, continues: true)) return true;
                if (Use(HammerCrush, 0f, 2.3f, continues: true)) return true;
            }
            if (linked && state.Ground && near > 0 && Use(HammerShove, 0f, 1.65f, continues: true)) return true;
            return Use(HammerShove, 0f, 1.65f) || near > 1 && Use(HammerQuake, 0f, 2.55f);
        }

        bool Bow()
        {
            if (near > 0 && previous != BowRetreat && Use(BowRetreat, 0f, 3.1f)) return true;
            if (linked && state.Hit && previous != BowQuick && Use(BowQuick, 1f, 8.4f, same: true, continues: true)) return true;
            if (enemies.Count > 2 && Use(BowVolley, 4f, 11.8f, cover: true)) return true;
            if (near == 0 && Use(BowCharged, 4.3f, 12.8f)) return true;
            return Use(BowQuick, 1f, 8.4f);
        }

        bool Use(KnightTechniqueAsset technique, float minimum, float range, bool same = false,
            bool avoidPrevious = false, bool coming = false, bool strong = false, bool cover = false,
            bool continues = false, bool helpsAlly = false) =>
            KnightTechniqueChains.TryUse(caster, technique, enemies, enemy =>
            {
                Vector2 delta = enemy.current_position - start;
                float distance = delta.magnitude;
                if (distance < minimum || distance > range || same && enemy.id != state.Target ||
                    coming && enemy.attack_target != source || helpsAlly && !CanCoverAlly(source, enemy) || strong && (enemy.getHealth() < 1.35f * source.stats[strings.S.damage] ||
                        !KnightTechniqueAiRules.IsIsolated(enemy)) ||
                    !KnightTechniqueRuntimeService.IsStraightPathClear(start, enemy.current_position) ||
                    !TryFootworkSide(source, enemy, technique, out _)) return float.NegativeInfinity;
                float score = -distance;
                if (avoidPrevious && enemy.id != state.Target)
                    score += 2f - Vector2.Dot(state.Forward, delta.normalized);
                if (cover)
                {
                    Vector2 forward = delta.normalized;
                    foreach (Actor neighbor in enemies)
                    {
                        Vector2 offset = neighbor.current_position - start;
                        if (Vector2.Dot(forward, offset.normalized) > .88f) score += 2f;
                    }
                }
                return score;
            }, continues);
    }

    /// <summary>友军正在受威胁，且盾手确实能斜步插到对方身前。</summary>
    private static bool CanCoverAlly(Actor source, Actor enemy)
    {
        BaseSimObject ally = enemy.attack_target;
        if (ally.isRekt() || ally == source || !ally.isActor() || !SkillTargetRelationResolver.IsFriendly(source, ally))
            return false;
        Vector2 start = enemy.current_position;
        Vector2 incoming = ally.current_position - start;
        if (incoming.sqrMagnitude < .02f || incoming.sqrMagnitude > 12.25f) return false;
        Vector2 shield = Vector2.MoveTowards(source.current_position, start, .55f * SpatialActorPose.Height(source));
        float along = Vector2.Dot(shield - start, incoming) / incoming.sqrMagnitude;
        return along is > 0f and < 1f && (shield - start - incoming * along).sqrMagnitude < .7f * .7f;
    }

    /// <summary>从原动作读取末步，先试制作方向，被地形挡住再试另一侧。</summary>
    internal static bool TryFootworkSide(Actor actor, Actor target, KnightTechniqueAsset technique, out bool mirror)
    {
        mirror = false;
        if (technique.WeaponGroup == "spear") return true;
        var path = technique.ActiveUse.ConstructionFor(actor.getWeaponAsset()?.group_id)?.Body?.Construction?.Footwork;
        if (path?.Keys is not { Length: > 1 } || path.Keys[path.Keys.Length - 1].Point is not { Length: >= 2 } point)
            return true;
        Vector2 start = actor.current_position;
        Vector2 forward = (target.current_position - start).normalized;
        Vector2 side = new(forward.y, -forward.x);
        float height = SpatialActorPose.Height(actor);
        Vector2 ahead = start + forward * (point[0] * height);
        if (KnightTechniqueRuntimeService.IsStraightPathClear(start, ahead + side * (point[1] * height))) return true;
        mirror = true;
        return point[1] != 0f && KnightTechniqueRuntimeService.IsStraightPathClear(start, ahead - side * (point[1] * height));
    }
}
