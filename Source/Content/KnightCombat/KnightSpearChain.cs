using System.Runtime.CompilerServices;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Const;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>高阶枪技各自受理。只有打实过的前招才给后招一次抢拍机会。</summary>
internal static class KnightSpearChain
{
    /// <summary>五项独立战技。挑飞与空中追刺由一次施放的两个接触窗口处理。</summary>
    internal enum Move { Breach, Wheel, Pursuit, Groundbreak, Return }

    /// <summary>只为实际使用这套战技的人物存放短暂机会。对象池换人不会继承旧机会。</summary>
    private static ConditionalWeakTable<ActorData, Opportunity> opportunities = new();

    /// <summary>一次受理所留下的结果和下一次查看附近战况的时间。</summary>
    private sealed class Opportunity
    {
        internal long Cast;
        internal Move Move;
        internal Item Weapon;
        internal Vector2 Forward;
        internal bool Hit, Lifted, Cancelled;
        internal double NextProbe, Finish;
    }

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

    /// <summary>关联正式受理和真实扣血，由战斗循环尝试下一项已学战技。</summary>
    internal static void Init()
    {
        ConstructedAbilityService.CastStarted += Started;
        ConstructedAbilityService.ActionConfirmed += ActionConfirmed;
        ConstructedAbilityService.QueuedDamageConfirmed += Damage;
        ConstructedAbilityService.CastEnded += Ended;
        CombatWorldService.TryLinkedTechnique += TryContinue;
    }

    /// <summary>切换地图时本战的短机会失效。</summary>
    internal static void Clear() => opportunities = new();

    /// <summary>按稳定能力编号识别枪骑自己掌握的招式。</summary>
    private static string Id(Move step) => (step switch
    {
        Move.Breach => KnightTechniques.SpearBreach,
        Move.Wheel => KnightTechniques.SpearWheel,
        Move.Pursuit => KnightTechniques.SpearPursuit,
        Move.Groundbreak => KnightTechniques.SpearGroundbreak,
        _ => KnightTechniques.SpearRidingReturn
    }).id;

    /// <summary>新招占用原有机会。摄取的方向和武器来自已经受理的正式动作。</summary>
    private static void Started(ConstructedCastStarted fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (actor?.data == null) return;
        if (!TryMove(fact.AbilityId, out Move move))
        {
            if (opportunities.TryGetValue(actor.data, out var old)) old.Cancelled = true;
            return;
        }
        if (!ConstructedAbilityService.TryReadHeldStroke(fact.CastId, out _, out _, out Vector2 forward, out _, out _)) return;
        var state = opportunities.GetValue(actor.data, static _ => new Opportunity());
        state.Cast = fact.CastId;
        state.Move = move;
        state.Weapon = actor.getWeapon();
        state.Forward = forward;
        state.Hit = state.Lifted = state.Cancelled = false;
        state.Finish = double.PositiveInfinity;
        KnightSpearStroke.Start(actor, fact, move);
    }

    /// <summary>只在需要时识别五项资料，变式用同一原动作编号。</summary>
    private static bool TryMove(string id, out Move move)
    {
        for (int i = 0; i < Ranges.Length; i++)
            if (id == Id((Move)i)) { move = (Move)i; return true; }
        move = default;
        return false;
    }

    /// <summary>自主后招必须仍有这把枪打出的有效接续窗。玩家可单练一项战技。</summary>
    internal static bool AllowsAutonomousUse(Actor actor, string id)
    {
        if (!TryMove(id, out Move move) || move == Move.Breach) return true;
        return opportunities.TryGetValue(actor.data, out var state) &&
            CanContinue(actor, state, World.world.getCurWorldTime()) &&
            (state.Move, move) is (Move.Breach, Move.Wheel) or (Move.Wheel, Move.Pursuit or Move.Groundbreak)
                or (Move.Pursuit, Move.Groundbreak) or (Move.Groundbreak, Move.Return);
    }

    /// <summary>只有同一武器和上一次已经结束的有效伤害可供接招。</summary>
    private static bool CanContinue(Actor actor, Opportunity state, double now) =>
        !state.Cancelled && state.Hit && state.Weapon == actor.getWeapon() &&
        now >= state.Finish && now - state.Finish <= .85;

    /// <summary>取得当事人物同一次的机会。迟到的旧接触不能推进新招。</summary>
    private static bool Find(long actor, long cast, out Opportunity state)
    {
        ActorData data = World.world.units.get(actor)?.data;
        state = null;
        return data != null && opportunities.TryGetValue(data, out state) && state.Cast == cast && !state.Cancelled;
    }

    /// <summary>真实中断不给后招，正常收招之后才开短接续窗。</summary>
    private static void Ended(ConstructedCastEnded fact)
    {
        if (!Find(fact.SourceId, fact.CastId, out var state)) return;
        state.Cancelled = fact.Cancelled;
        state.Finish = fact.WorldTime;
        state.NextProbe = fact.WorldTime;
    }

    /// <summary>向前招已经在场的画层交回正式着地。阻挡结束不创建落地波。</summary>
    private static void ActionConfirmed(ConstructedActionEvent fact)
    {
        if (fact.Fact.Node < 0 && fact.Fact.Kind == AbilityActionEventKind.Interrupted)
        {
            if (Find(fact.SourceId, fact.CastId, out var interrupted)) interrupted.Cancelled = true;
            return;
        }
        // 根部只有画面的承托点，下层实际震波才报告落地。
        if (fact.Fact.Node <= 0 || fact.Fact.Kind != AbilityActionEventKind.Active ||
            !Find(fact.SourceId, fact.CastId, out var state) || state.Move != Move.Groundbreak) return;
        var actor = World.world.units.get(fact.SourceId);
        if (actor?.isAlive() == true)
            KnightSpearStroke.MarkLanding(actor, fact.CastId, (Vector2)fact.Fact.Point, state.Forward, fact.WorldTime);
    }

    /// <summary>接续以实际扣血为准，挑飞段还必须实际向上施力。</summary>
    private static void Damage(ConstructedQueuedDamage fact)
    {
        if (fact.Damage.HealthLost <= 0 || !Find(fact.SourceId, fact.CastId, out var state)) return;
        if (state.Move != Move.Pursuit) state.Hit = true;
        else if (fact.Stage == 0 && fact.ForceApplied && fact.VelocityChange.z > 0f) state.Lifted = true;
        else if (fact.Stage == 1 && state.Lifted) state.Hit = true;
    }

    /// <summary>在自主战斗中先考虑短机会。每次只查本地小片区域，失败就把控制还给原战斗。</summary>
    private static bool TryContinue(ActorExtend caster)
    {
        Actor actor = caster.Base;
        if (!GeneralSettings.EnableSkillSystems || !caster.HasCultisys<Knight>() || caster.GetCultisys<Knight>().CurrLevel < 7 ||
            actor.getWeaponAsset()?.group_id != "spear" || !KnightTechniqueRuntimeService.CanAct(caster) ||
            actor.position_height > .035f || actor.isInAir()) return false;
        double now = World.world.getCurWorldTime();
        var state = opportunities.GetValue(actor.data, static _ => new Opportunity());
        if (now < state.NextProbe) return false;
        state.NextProbe = now + .16;
        bool linked = CanContinue(actor, state, now) && state.Move != Move.Return;
        if (!linked && (actor.attack_target.isRekt() || !actor.canAttackTarget(actor.attack_target))) return false;
        if (!linked && !KnightTechniqueSkills.HasLearnedTechnique(caster, Id(Move.Breach))) return false;
        using var enemies = new ListPool<Actor>();
        CombatTargeting.ForEachHostile(actor, actor.current_position, linked ? 4.6f : 7.4f, target =>
        {
            if (target.position_height < .10f && !target.isFlying() && target.isAlive()) enemies.Add(target);
        });
        if (linked)
        {
            return state.Move switch
            {
                Move.Breach => TryUse(caster, Move.Wheel, enemies, state.Forward),
                Move.Wheel => TryUse(caster, Move.Pursuit, enemies, state.Forward) ||
                              TryUse(caster, Move.Groundbreak, enemies, state.Forward),
                Move.Pursuit => TryUse(caster, Move.Groundbreak, enemies, state.Forward),
                Move.Groundbreak => TryUse(caster, Move.Return, enemies, state.Forward),
                _ => false
            };
        }
        return enemies.Count >= 3 && TryUse(caster, Move.Breach, enemies, Vector2.zero);
    }

    /// <summary>用打得着的对象开招。没有合适目标时保留原战斗；盾手或残血也可触发普通应战。</summary>
    private static bool TryUse(ActorExtend caster, Move move, ListPool<Actor> enemies, Vector2 previous)
    {
        Actor source = caster.Base;
        string id = Id(move);
        var container = KnightTechniqueSkills.LearnedBaseContainer(caster, id);
        if (container.IsNull) return false;
        var handle = new ActiveAbilityHandle(KnightTechniqueAbilityProvider.ProviderId, container, id);
        if (!ActiveAbilityService.ResolveControlState(caster, handle).CanUse) return false;
        Actor best = null;
        float bestScore = float.NegativeInfinity;
        Vector2 start = source.current_position;
        foreach (Actor candidate in enemies)
        {
            if (!Valid(caster, move, candidate)) continue;
            Vector2 delta = candidate.current_position - start;
            float distance = delta.magnitude;
            Vector2 forward = delta.normalized;
            float score = -distance;
            if (move == Move.Return) score -= 3f * Vector2.Dot(previous, forward);
            if (move == Move.Pursuit)
            {
                if (distance > 1.83f) continue;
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
            if (score <= bestScore) continue;
            best = candidate;
            bestScore = score;
        }
        if (best == null || !ActiveAbilityService.TryUse(caster, handle,
                new ActiveAbilityTarget(best, best.GetSimPos(), attackKingdom: source.kingdom), ActiveAbilityUseOrigin.Autonomous)) return false;
        source.setAttackTarget(best);
        CombatWorldService.RecordTechnique(source, new CombatActionKey(handle.ProviderId, container.Pid, id));
        return true;
    }
}
