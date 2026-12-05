using System;
using System.Runtime.CompilerServices;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using PixelFx;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.KnightCombat;

/// <summary>各兵器共用的短接续、正式受理和真实结果。</summary>
internal static class KnightTechniqueChains
{
    /// <summary>只为符合高阶条件的人物记录最近一次动作。人物对象被重用时不沿用旧动作。</summary>
    private static ConditionalWeakTable<ActorData, Opportunity> opportunities = new();

    /// <summary>从正式施放到收势保存真实结果。仅当前施放可更改这份机会。</summary>
    internal sealed class Opportunity
    {
        internal long Cast, Target;
        internal KnightTechniqueAsset Technique;
        internal Item Weapon;
        internal Vector2 Forward;
        internal bool Hit, Lifted, MovedTarget, Blocked, Ground, Arrived, Cancelled;
        internal double NextProbe, Finish, ResultAt;
    }

    /// <summary>各种兵器只订阅一次战斗生命周期。</summary>
    internal static void Init()
    {
        ConstructedAbilityService.CastStarted += Started;
        ConstructedAbilityService.ActionConfirmed += Action;
        ConstructedAbilityService.ContactConfirmed += Contact;
        ConstructedAbilityService.QueuedDamageConfirmed += Damage;
        ConstructedAbilityService.CastEnded += Ended;
        CombatWorldService.TryLinkedTechnique += TryContinue;
    }

    /// <summary>换世界时清掉所有还没兑现的机会。</summary>
    internal static void Clear() => opportunities = new();

    /// <summary>低境界由普通战斗继续处理。</summary>
    private static bool HighKnight(ActorExtend actor) => GeneralSettings.EnableSkillSystems && actor != null &&
        actor.HasCultisys<Knight>() && actor.GetCultisys<Knight>().CurrLevel >= 7;

    /// <summary>底招和领悟变式通过相同动作编号确认。剑的真实架势反击也可留下机会。</summary>
    private static void Started(ConstructedCastStarted fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (actor?.data == null) return;
        var technique = fact.AbilityId == BodyActionCatalog.KnightCounterRiposte.Id ? KnightTechniques.CounterStance :
            KnightTechniqueCatalog.TryGet(fact.AbilityId, out var known) ? known : null;
        bool track = technique != null && actor.TryGetExtend(out var owner) && HighKnight(owner);
        if (!track)
        {
            if (opportunities.TryGetValue(actor.data, out var previous)) previous.Cancelled = true;
            return;
        }
        var state = opportunities.GetValue(actor.data, static _ => new Opportunity());
        state.Cast = fact.CastId;
        state.Technique = technique;
        state.Weapon = actor.getWeapon();
        state.Forward = KnightTechniqueRuntimeService.ResolveDirection(actor);
        state.Hit = state.Lifted = state.MovedTarget = state.Blocked = state.Ground = state.Arrived = state.Cancelled = false;
        state.Finish = double.PositiveInfinity;
        state.ResultAt = double.NegativeInfinity;
        state.Target = 0;
        if (KnightSpearChain.TryMove(technique.id, out var move) &&
            ConstructedAbilityService.TryReadHeldStroke(fact.CastId, out _, out _, out Vector2 forward, out _, out _))
        {
            state.Forward = forward;
            KnightWeaponStroke.Start(actor, fact, technique, move);
        }
        else KnightWeaponStroke.Start(actor, fact, technique);
    }

    /// <summary>记下已经受理的施放编号，供晚到的箭矢和格挡回报核对。</summary>
    internal static long CurrentCast(Actor actor, KnightTechniqueAsset technique) =>
        actor.data != null && opportunities.TryGetValue(actor.data, out var state) && state.Technique == technique
            ? state.Cast : 0;

    /// <summary>只让当事人当前这次施放改变后招机会。</summary>
    private static bool Find(Actor actor, long cast, out Opportunity state)
    {
        state = null;
        return actor?.data != null && cast > 0 && opportunities.TryGetValue(actor.data, out state) &&
            state.Cast == cast && !state.Cancelled && ReferenceEquals(state.Weapon, actor.getWeapon());
    }

    /// <summary>结束时人物已交还。取消动作不会开放机会。</summary>
    private static void Ended(ConstructedCastEnded fact)
    {
        if (!Find(World.world.units.get(fact.SourceId), fact.CastId, out var state)) return;
        state.Cancelled = fact.Cancelled;
        state.Finish = state.NextProbe = fact.WorldTime;
    }

    /// <summary>钩斧可在伤害出队之前确认牵引，保留已实际受力的目标。</summary>
    private static void Contact(ConstructedContact fact)
    {
        if (!fact.ForceApplied || fact.AbilityId != KnightTechniques.AxeHook.id ||
            ((Vector2)fact.VelocityChange).sqrMagnitude <= .01f ||
            !Find(World.world.units.get(fact.SourceId), fact.CastId, out var state)) return;
        state.MovedTarget = true;
        state.Target = fact.TargetId;
    }

    /// <summary>接实才记命中。枪若挑不起来则不把第二次伤害当成追空。</summary>
    private static void Damage(ConstructedQueuedDamage fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (fact.Damage.HealthLost <= 0f || !Find(actor, fact.CastId, out var state)) return;
        KnightWeaponStroke.Contact(actor, fact.CastId, ConstructedAbilityService.RelativeContact(fact.Position), state.Forward, fact.WorldTime, false);
        if (state.Technique == KnightTechniques.SpearPursuit)
        {
            if (fact.Stage == 0 && fact.ForceApplied && fact.VelocityChange.z > 0f) state.Lifted = true;
            if (fact.Stage != 1 || !state.Lifted) return;
        }
        state.Hit = true;
        if (!state.MovedTarget || fact.ForceApplied) state.Target = fact.TargetId;
        state.MovedTarget |= fact.ForceApplied && ((Vector2)fact.VelocityChange).sqrMagnitude > .01f;
        state.ResultAt = fact.WorldTime;
    }

    /// <summary>把真实结束、受阻和枪势落地交给对应的机会和画层。</summary>
    private static void Action(ConstructedActionEvent fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (!Find(actor, fact.CastId, out var state)) return;
        if (fact.Fact.Node < 0 && fact.Fact.Kind == AbilityActionEventKind.Interrupted) state.Cancelled = true;
        if (fact.Fact.Node > 0 && fact.Fact.Kind == AbilityActionEventKind.Active &&
            state.Technique == KnightTechniques.SpearGroundbreak && actor.isAlive())
            KnightWeaponStroke.Ground(actor, fact.CastId, fact.Fact.Point, state.Forward, fact.WorldTime, spear: true);
    }

    /// <summary>从共用施放回报读取盾面、离手箭矢、地面和完整移动。</summary>
    internal static void Observe(Actor actor, long cast, in SpellEvent fact)
    {
        if (!Find(actor, cast, out var state) || !actor.isAlive()) return;
        double time = World.world.getCurWorldTime();
        switch (fact.Kind)
        {
            case SpellEventKind.Released:
                state.Forward = fact.DirectionOr(state.Forward);
                return;
            case SpellEventKind.Blocked:
                bool ready = ConstructedAbilityService.HasGuardCapacity(cast);
                state.Blocked = ready;
                if (fact.Subject == SpellSubject.Actor) state.Target = fact.Target;
                state.Forward = fact.DirectionOr(state.Forward);
                KnightWeaponStroke.Contact(actor, cast, fact.Point, state.Forward, time, true);
                break;
            case SpellEventKind.Ground when state.Technique == KnightTechniques.HammerQuake && !state.Ground:
                state.Ground = true;
                KnightHammerImpact.Release(actor, cast, fact.Point, state.Forward, time);
                break;
            case SpellEventKind.Arrived:
                state.Arrived = true;
                break;
            case SpellEventKind.Damage when state.Technique.WeaponGroup == "bow" && time <= state.Finish + 1.6:
                state.Hit = true;
                state.Target = fact.Target;
                KnightWeaponStroke.ArrowContact(fact.Point, fact.DirectionOr(state.Forward));
                RecordResult(actor.id, cast, state.Technique.id, fact.Target, fact.Point, fact.Amount, "ArrowHit");
                break;
            default:
                return;
        }
        state.ResultAt = time;
    }

    /// <summary>给实机录像附上离手箭或触地震波的正式扣血结果。</summary>
    internal static void RecordResult(long source, long cast, string technique, long target, Vector3 point,
        float healthLost, string marker)
    {
        if (!PixelFxExport.Recording) return;
        var note = new EffectEvent(EffectEventKind.Damage, World.world.getCurWorldTime(),
            new Point(point.x, point.y, point.z), Point.Zero, healthLost, -1, 0, source, target, marker);
        PixelFxExport.Note(technique, cast, note);
    }

    /// <summary>短窗口内只允许同一武器继续行动。离手箭矢可以在收势后交回本次结果。</summary>
    private static bool CanContinue(Actor actor, Opportunity state, double now) =>
        !state.Cancelled && state.Weapon == actor.getWeapon() && now >= state.Finish &&
        now - Math.Max(state.ResultAt, state.Finish) <= .85 && (state.Hit || state.Blocked || state.Ground || state.Arrived);

    /// <summary>枪的独立后招受窗口约束，其他既有招式仍可单独受理。</summary>
    internal static bool AllowsAutonomousUse(Actor actor, string id)
    {
        if (!KnightSpearChain.TryMove(id, out var move) || move == KnightSpearChain.Move.Breach) return true;
        return opportunities.TryGetValue(actor.data, out var state) && state.Hit &&
            CanContinue(actor, state, World.world.getCurWorldTime()) &&
            KnightSpearChain.TryMove(state.Technique.id, out var before) && KnightSpearChain.Allows(before, move);
    }

    /// <summary>只在战斗实际执行时查询附近一小片地面，由兵器按自己的用途选招。</summary>
    private static bool TryContinue(ActorExtend caster)
    {
        Actor actor = caster.Base;
        if (!HighKnight(caster)) return false;
        string group = actor.getWeaponAsset()?.group_id;
        if (group is not ("spear" or "sword" or "shield" or "axe" or "hammer" or "bow") ||
            !KnightTechniqueRuntimeService.CanAct(caster) || actor.position_height > .035f || actor.isInAir()) return false;
        double now = World.world.getCurWorldTime();
        var state = opportunities.GetValue(actor.data, static _ => new Opportunity());
        if (now < state.NextProbe) return false;
        state.NextProbe = now + .16;
        bool linked = CanContinue(actor, state, now);
        if (group == "spear")
        {
            linked = linked && state.Hit && state.Technique != KnightTechniques.SpearRidingReturn;
            if (!linked && !KnightTechniqueSkills.HasLearnedTechnique(caster, KnightTechniques.SpearBreach.id)) return false;
        }
        if (!linked && (actor.attack_target.isRekt() || !actor.canAttackTarget(actor.attack_target))) return false;
        using var enemies = new ListPool<Actor>();
        float radius = group == "spear" ? linked ? 4.6f : 7.4f : group == "bow" ? 13.5f : 5f;
        CombatTargeting.ForEachHostile(actor, actor.current_position, radius, target =>
        {
            if (target.position_height < .10f && !target.isFlying() && target.isAlive()) enemies.Add(target);
        });
        if (enemies.Count == 0) return false;
        return group == "spear" ? KnightSpearChain.Choose(caster, state, enemies, linked) :
            KnightWeaponChains.Choose(caster, group, state, enemies, linked);
    }

    /// <summary>选出真实可达的对象后，优先尝试已学变式，再沿原入口尝试底招。</summary>
    internal static bool TryUse(ActorExtend caster, KnightTechniqueAsset technique, ListPool<Actor> enemies,
        Func<Actor, float> score, bool continues = false)
    {
        var container = KnightTechniqueSkills.LearnedBaseContainer(caster, technique.id);
        if (container.IsNull) return false;
        var basis = new ActiveAbilityHandle(KnightTechniqueAbilityProvider.ProviderId, container, technique.id);
        if (!ActiveAbilityService.ResolveControlState(caster, basis).CanUse) return false;
        Actor best = null;
        float bestScore = float.NegativeInfinity;
        foreach (Actor candidate in enemies)
        {
            float value = score(candidate);
            if (value <= bestScore) continue;
            best = candidate;
            bestScore = value;
        }
        if (best == null) return false;
        if (!KnightWeaponChains.TryFootworkSide(caster.Base, best, technique, out bool mirror)) return false;
        var runtime = new SkillCastRuntimeData { MirrorFootwork = mirror };
        var target = new ActiveAbilityTarget(best, best.GetSimPos(), attackKingdom: caster.Base.kingdom, runtimeData: runtime);
        opportunities.TryGetValue(caster.Base.data, out var previous);
        string prior = continues ? previous?.Technique?.id : null;
        foreach (var learned in caster.GetLearnedSkillsInOrder())
        {
            if (learned.IsNull || !learned.TryGetComponent(out SpecializedActiveAbility item) ||
                item.ProviderId != basis.ProviderId || item.EntryId == technique.id ||
                SpellV4Creations.Find(item.EntryId)?.Knight?.Technique != technique) continue;
            var variant = new ActiveAbilityHandle(basis.ProviderId, learned, item.EntryId);
            if (Use(variant)) return true;
        }
        return Use(basis);

        bool Use(ActiveAbilityHandle handle)
        {
            if (!ActiveAbilityService.TryUse(caster, handle, target, ActiveAbilityUseOrigin.Autonomous)) return false;
            caster.Base.setAttackTarget(best);
            CombatWorldService.RecordTechnique(caster.Base, new CombatActionKey(handle.ProviderId, handle.Source.Pid, handle.EntryId));
            if (prior != null && PixelFxExport.Recording)
            {
                Vector2 root = caster.Base.current_position;
                Vector2 heading = (best.current_position - root).normalized;
                var note = new EffectEvent(EffectEventKind.Marker, World.world.getCurWorldTime(),
                    new Point(root.x, root.y, caster.Base.position_height), new Point(heading.x, heading.y, 0f),
                    1f, -1, 0, caster.Base.id, best.id, "KnightLink " + prior);
                PixelFxExport.Note(technique.id, CurrentCast(caster.Base, technique), note);
            }
            return true;
        }
    }
}
