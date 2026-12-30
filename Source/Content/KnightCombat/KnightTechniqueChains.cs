using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Cultiway.Core.SubWorlds.Runtime;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.KnightCombat;

/// <summary>六类兵器共用施放回报、已学招式和临场接续。</summary>
internal static class KnightTechniqueChains
{
    /// <summary>读真实结算，不用动作播到第几帧推断打中了什么。</summary>
    [Flags]
    internal enum Result { None = 0, Hit = 1, Moved = 2, Lifted = 4, Guard = 8, Ground = 16, Arrived = 32, Arrow = 64, Stagger = 128 }

    /// <summary>只为能自主接招的骑士保留一次机会，人物对象重用时不会沿用。</summary>
    private static ConditionalWeakTable<ActorData, Opportunity> opportunities = new();

    /// <summary>当前招式、实际收势和少量受击目标。已学清单只在装备或学习记录改变时更新。</summary>
    private sealed class Opportunity
    {
        /// <summary>正在跟踪的施放、底招和那一刻的真实兵器。</summary>
        internal long Cast;
        internal Actor Performer;
        internal string LocalVariant;
        internal KnightTechniqueAsset Technique;
        internal Item Weapon;
        /// <summary>起手脚点、出手方向和收势时确认的步法方向。</summary>
        internal Vector2 Start, Forward, Travel;
        /// <summary>已确认的结果和中断状态。</summary>
        internal Result Results;
        internal bool Cancelled;
        /// <summary>已经接出的步数和下一次正式受理将写入的步数。</summary>
        internal int Links, SelectedDepth;
        /// <summary>下一次查询、归还控制和最近战果的时点。</summary>
        internal double NextProbe, Finish, ResultAt;
        /// <summary>整理已学清单时采用的装备分组和学习记录。</summary>
        internal string Group;
        internal uint Revision;
        internal readonly List<Choice> Learned = new();
        /// <summary>有限个真实接触对象，优先保留正式推拉、挑起或挡实的对象。</summary>
        internal readonly List<(long Target, Result Facts)> Touched = new(8);
        internal long Primary;
        /// <summary>收势时只保留意向。正式发动仍按最新脚点和资格重算。</summary>
        internal bool LookedAhead;
        internal long NextTarget;
        internal KnightTechniqueAsset NextMove;
    }

    /// <summary>候选为真实拥有的原招或四代变式。</summary>
    private readonly struct Choice(KnightTechniqueAsset technique, ActiveAbilityHandle handle, bool variant)
    {
        internal readonly KnightTechniqueAsset Technique = technique;
        internal readonly ActiveAbilityHandle Handle = handle;
        internal readonly bool Variant = variant;
    }

    /// <summary>本次采集附近所见的一个目标。</summary>
    private readonly struct Target(Actor actor, Vector2 direction, float distance, bool incoming, bool windingUp,
        int cluster, int lane, int right, int left, bool clear)
    {
        internal readonly Actor Actor = actor;
        internal readonly Vector2 Direction = direction;
        internal readonly float Distance = distance;
        internal readonly bool Incoming = incoming;
        internal readonly bool WindingUp = windingUp;
        internal readonly bool Clear = clear;
        internal readonly int Cluster = cluster, Lane = lane;
        /// <summary>近身两侧受到的压力和较空的一侧。</summary>
        internal readonly bool SplitPressure = right > 0 && left > 0;
        internal readonly int OpenSide = right.CompareTo(left) * -1;
    }

    /// <summary>已经核过作用距离及落脚的候选。</summary>
    private readonly struct Option(Choice choice, Actor target, SkillCastRuntimeData runtime, float score)
    {
        internal readonly Choice Choice = choice;
        internal readonly Actor Target = target;
        internal readonly SkillCastRuntimeData Runtime = runtime;
        internal readonly float Score = score;
    }

    /// <summary>所有兵器只订阅一次正式施放生命周期。</summary>
    internal static void Init()
    {
        ActionSimulation.CastStarted += Started;
        ActionSimulation.ActionConfirmed += Action;
        ActionSimulation.ContactConfirmed += Contact;
        ActionSimulation.ClashConfirmed += Clash;
        ActionSimulation.QueuedDamageConfirmed += Damage;
        ActionSimulation.CastEnded += Ended;
        CombatWorldService.TryLinkedTechnique += TryContinue;
        CombatWorldService.WeaponDistance = FightingRange;
        ActionSimulation.Recovering += Anticipate;
        ControlledCultivatorSkillControls.ReadLinks = PreviewLinks;
    }

    /// <summary>只在主线程读取装备与已学招式，规划线程只接收数字。</summary>
    private static float FightingRange(ActorExtend owner)
    {
        if (!HighKnight(owner) || !owner.Base.hasWeapon()) return 0f;
        string group = owner.Base.getWeaponAsset()?.group_id;
        if (string.IsNullOrEmpty(group)) return 0f;
        var state = opportunities.GetValue(owner.Base.data, static _ => new Opportunity());
        RefreshLearned(owner, state, group);
        return state.Learned.Count == 0 ? 0f : WeaponCombatProfile.For(group).FightingRange;
    }

    /// <summary>换世界时一并丢弃旧的施放和选招资料。</summary>
    internal static void Clear() => opportunities = new();

    /// <summary>七级及以上走这套主动接续。</summary>
    private static bool HighKnight(ActorExtend actor) => GeneralSettings.EnableSkillSystems && actor != null &&
        actor.HasCultisys<Knight>() && actor.GetCultisys<Knight>().CurrLevel >= 7;

    /// <summary>已学变式与原招共享实际动作类别。</summary>
    private static KnightTechniqueAsset Resolve(string id) =>
        KnightTechniqueCatalog.TryGet(id, out var technique) ? technique : SpellV4Creations.Find(id)?.Knight?.Technique;

    /// <summary>开始后只为这一招接收结果，保留正式选招已经确定的连段数。</summary>
    private static void Started(ConstructedCastStarted fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (actor?.data == null) return;
        var technique = Resolve(fact.AbilityId);
        if (technique == null || !actor.TryGetExtend(out var owner) ||
            !GeneralSettings.EnableSkillSystems || !owner.HasCultisys<Knight>())
        {
            if (opportunities.TryGetValue(actor.data, out var previous)) previous.Cancelled = true;
            return;
        }
        var state = opportunities.GetValue(actor.data, static _ => new Opportunity());
        CloseObservation(state);
        state.Cast = fact.CastId;
        state.Performer = actor;
        state.Technique = technique;
        state.Weapon = actor.getWeapon();
        state.Start = actor.current_position;
        state.Forward = KnightTechniqueRuntimeService.ResolveDirection(actor);
        if (ActionSimulation.TryReadHeldStroke(fact.CastId, out _, out _, out Vector2 forward, out _, out _, out _))
            state.Forward = forward;
        state.Travel = default;
        state.Links = state.SelectedDepth;
        state.Results = Result.None;
        state.Cancelled = false;
        state.Finish = double.PositiveInfinity;
        state.ResultAt = double.NegativeInfinity;
        state.Primary = 0;
        state.LookedAhead = false;
        state.NextTarget = 0;
        state.NextMove = null;
        state.Touched.Clear();
        KnightWeaponStroke.Start(actor, fact, technique);
    }

    /// <summary>记下正式施放编号，供箭矢、盾和四代回报核对来源。</summary>
    internal static long CurrentCast(Actor actor, KnightTechniqueAsset technique) =>
        actor.data != null && opportunities.TryGetValue(actor.data, out var state) && state.Technique == technique
            ? state.Cast : 0;

    /// <summary>同一人物的同一招且装备仍在，才能更改接续。</summary>
    private static bool Find(Actor actor, long cast, out Opportunity state)
    {
        state = null;
        return actor?.data != null && actor.isAlive() && cast > 0 && opportunities.TryGetValue(actor.data, out state) &&
            state.Cast == cast && !state.Cancelled && ReferenceEquals(state.Weapon, actor.getWeapon());
    }

    /// <summary>保存实际落脚和来势。完成通知可能先于独立形体的结束。</summary>
    private static void Finish(Actor actor, Opportunity state, double time)
    {
        if (!double.IsPositiveInfinity(state.Finish)) return;
        state.Finish = state.NextProbe = time;
        KnightWeaponStroke.StopTracking(state.Cast);
        Vector2 steps = actor.current_position - state.Start;
        state.Travel = steps.sqrMagnitude > .04f ? steps.normalized : state.Forward;
        if (!state.Cancelled && state.Technique.ActiveUse.Maneuver.Motion == KnightManeuver.Withdraw &&
            steps.sqrMagnitude >= .16f)
            Confirm(state, Result.Arrived, 0, time);
    }

    /// <summary>正式中断立即清掉机会。</summary>
    private static void Ended(ConstructedCastEnded fact)
    {
        KnightWeaponStroke.StopTracking(fact.CastId);
        Actor actor = World.world.units.get(fact.SourceId);
        if (!Find(actor, fact.CastId, out var state)) return;
        state.Cancelled = fact.Cancelled;
        Finish(actor, state, fact.WorldTime);
    }

    private const Result Decisive = Result.Guard | Result.Hit | Result.Stagger | Result.Moved | Result.Arrived;

    /// <summary>下一次出手封存前一招。等迟到的弹道回执，未见效的后招也进入分母。</summary>
    private static void CloseObservation(Opportunity state)
    {
        if (state.Technique == null || state.Performer?.isAlive() != true || !state.Performer.TryGetExtend(out var owner)) return;
        if (state.Cancelled) Lineage.Depart(state.Performer);
        else if ((state.Results & Decisive) == 0) Lineage.Stroke(owner, state.Technique, 0);
    }

    /// <summary>一个结果可影响几个目标。保留少量实际对象，供追击或换敌时使用。</summary>
    private static void Confirm(Opportunity state, Result result, long target, double time)
    {
        // 一次整招只认第一处真正击中或挡实。纯位移、后续段和演武中的空架势不借力。
        const Result contact = Result.Hit | Result.Guard;
        if ((result & contact) != 0 && (state.Results & contact) == 0 &&
            state.Technique is { VigorCost: > 0 } && state.Performer?.isAlive() == true &&
            ReferenceEquals(state.Performer.getWeapon(), state.Weapon) && state.Performer.TryReadExtend(out var user))
            Ways.FollowThrough(user, Cultisyses.Knight, state.Technique.id);
        const Result decisive = Decisive;
        if ((state.Results & decisive) == 0 && (result & decisive) != 0 &&
            state.Performer?.isAlive() == true && state.Performer.TryGetExtend(out var owner) && state.Technique != null)
        {
            if ((result & Result.Guard) != 0 && owner.HasCultisys<Knight>())
                owner.GetCultisys<Knight>().oath.Witness(Commitment.Duty.Protect);
            Experience.Confirm(owner, state.Technique);
            Lineage.Stroke(owner, state.Technique, (int)(result & decisive));
            if (state.LocalVariant != null && state.Performer.getWeaponAsset() is { } weapon &&
                ReferenceEquals(state.Performer.getWeapon(), state.Weapon))
                SkillStudy.NotifyKnightPractice(owner, state.Technique, weapon.group_id, SpellV4Creations.Find(state.LocalVariant));
        }
        state.Results |= result;
        state.ResultAt = Math.Max(state.ResultAt, time);
        if (target <= 0) return;
        if (state.Primary == 0 || (result & (Result.Moved | Result.Lifted | Result.Guard)) != 0) state.Primary = target;
        for (int i = 0; i < state.Touched.Count; i++)
        {
            var old = state.Touched[i];
            if (old.Target != target) continue;
            state.Touched[i] = (target, old.Facts | result);
            return;
        }
        if (state.Touched.Count < 8) state.Touched.Add((target, result));
    }

    /// <summary>只认真实受力或已经扣血的即时接触。排队伤害由出队通知回报。</summary>
    private static void Contact(ConstructedContact fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (!Find(actor, fact.CastId, out var state)) return;
        ConfirmForce(state, fact.TargetId, fact.ForceApplied, fact.VelocityChange, fact.WorldTime);
        if (fact.StaggerSeconds > 0f && (fact.Damage.HealthLost > 0 || fact.ForceApplied))
            Confirm(state, Result.Stagger, fact.TargetId, fact.WorldTime);
        if (fact.Damage.HealthLost > 0f)
            ConfirmHit(actor, state, fact.TargetId, fact.Position, fact.Normal, fact.WorldTime, fact.Stage,
                fact.ForceApplied ? fact.VelocityChange : Vector3.zero);
        else if (fact.Result is ApplyAttackState.Block or ApplyAttackState.Deflect)
            KnightWeaponStroke.Contact(actor, state.Cast, ActionSimulation.RelativeContact(fact.Position),
                (Vector2)fact.Normal, fact.WorldTime, true, opposed: true);
    }

    /// <summary>原队列真正扣血后再把这次伤害记给正确的施放。</summary>
    private static void Damage(ConstructedQueuedDamage fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (fact.Damage.HealthLost <= 0f || !Find(actor, fact.CastId, out var state)) return;
        ConfirmForce(state, fact.TargetId, fact.ForceApplied, fact.VelocityChange, fact.WorldTime);
        ConfirmHit(actor, state, fact.TargetId, fact.Position, fact.Normal, fact.WorldTime, fact.Stage,
            fact.ForceApplied ? fact.VelocityChange : Vector3.zero);
    }

    /// <summary>记录锤头在真实敌方挡面上的碰点，承力的挡实仍归防守者。</summary>
    private static void Clash(ConstructedClash fact)
    {
        if (fact.GuardShape < 0 || fact.LeftSpent <= 0f) return;
        Actor source = World.world.units.get(fact.LeftSource);
        if (!Find(source, fact.LeftCast, out var state) || !WeaponCombatProfile.For(state.Technique.WeaponGroup).Impact) return;
        KnightWeaponStroke.HammerBlocked(source, fact.LeftCast, ActionSimulation.RelativeContact(fact.Position),
            (Vector2)fact.Normal, fact.WorldTime, fact.LeftRemaining <= 0f);
    }

    /// <summary>实际上挑或推拉才提供相应的选择依据。</summary>
    private static void ConfirmForce(Opportunity state, long target, bool applied, Vector3 change, double time)
    {
        if (!applied) return;
        if (((Vector2)change).sqrMagnitude > .01f) Confirm(state, Result.Moved, target, time);
        if (change.z > .04f) Confirm(state, Result.Lifted, target, time);
    }

    /// <summary>划痕和命中反馈取已结算的触点。</summary>
    private static void ConfirmHit(Actor actor, Opportunity state, long target, Vector3 point, Vector3 normal,
        double time, int stage, Vector3 velocity)
    {
        Confirm(state, Result.Hit, target, time);
        Vector2 direction = (Vector2)normal;
        if (direction.sqrMagnitude < .01f) direction = state.Forward;
        KnightWeaponStroke.Contact(actor, state.Cast, ActionSimulation.RelativeContact(point),
            direction.normalized, time, false, stage, target, velocity: velocity);
    }

    /// <summary>只在人物动作已经交还控制时开接续，实际落地部位沿独立事件继续。</summary>
    private static void Action(ConstructedActionEvent fact)
    {
        Actor actor = World.world.units.get(fact.SourceId);
        if (!Find(actor, fact.CastId, out var state)) return;
        if (fact.Fact.Node < 0)
        {
            if (fact.Fact.Kind == AbilityActionEventKind.Interrupted)
            {
                state.Cancelled = true;
                KnightWeaponStroke.StopTracking(state.Cast);
            }
            if (fact.Fact.Kind == AbilityActionEventKind.Completed) Finish(actor, state, fact.WorldTime);
            return;
        }
        if (state.Technique.ActiveUse.Maneuver.Motion is KnightManeuver.Ground or KnightManeuver.Skyfall &&
            WeaponCombatProfile.For(state.Weapon?.getAsset()?.group_id).Art == "spear" && fact.Fact.Node > 0 &&
            fact.Fact.Kind == AbilityActionEventKind.Active)
        {
            Confirm(state, Result.Ground, 0, fact.WorldTime);
            KnightWeaponStroke.Ground(actor, fact.CastId, fact.Fact.Point, state.Forward, fact.WorldTime, hasWorldFootprint: false);
        }
    }

    /// <summary>盾面、箭矢、锤面和真实步法从原有回报提供接招条件。</summary>
    internal static void Observe(Actor actor, long cast, in SpellEvent fact)
    {
        if (!Find(actor, cast, out var state)) return;
        double time = World.world.getCurWorldTime();
        switch (fact.Kind)
        {
            case SpellEventKind.Released:
                state.Forward = fact.DirectionOr(state.Forward);
                break;
            case SpellEventKind.Blocked when fact.GuardHeld.HasValue:
                if (fact.GuardHeld.Value)
                    Confirm(state, Result.Guard, fact.Subject == SpellSubject.Actor ? fact.Target : 0, time);
                else
                {
                    state.Results &= ~Result.Guard;
                    for (int i = 0; i < state.Touched.Count; i++)
                        state.Touched[i] = (state.Touched[i].Target, state.Touched[i].Facts & ~Result.Guard);
                }
                state.Forward = fact.DirectionOr(state.Forward);
                KnightWeaponStroke.Contact(actor, cast, fact.Point, state.Forward, time, true, exhausted: !fact.GuardHeld.Value);
                break;
            case SpellEventKind.Ground when state.Technique.ActiveUse.GroundImpact != null && (state.Results & Result.Ground) == 0:
                Confirm(state, Result.Ground, 0, time);
                KnightWeaponStroke.Ground(actor, cast, fact.Point, fact.DirectionOr(state.Forward), time, hasWorldFootprint: true);
                break;
            case SpellEventKind.Obstacle when WeaponCombatProfile.For(state.Technique.WeaponGroup).Impact:
                KnightWeaponStroke.HammerBlocked(actor, cast, fact.Point, fact.DirectionOr(state.Forward), time, true);
                break;
            case SpellEventKind.Arrived:
                Confirm(state, Result.Arrived, 0, time);
                break;
            case SpellEventKind.Damage when WeaponCombatProfile.For(state.Technique.WeaponGroup).Projectile && fact.Amount > 0f && time <= state.Finish + 1.6:
                Confirm(state, Result.Arrow | Result.Hit, fact.Target, time);
                RecordResult(actor.id, cast, state.Technique.id, fact.Target, fact.Point, fact.Amount, "ArrowHit");
                break;
            case SpellEventKind.Travelled when WeaponCombatProfile.For(state.Technique.WeaponGroup).Projectile && time <= state.Finish + 1.6:
                Confirm(state, Result.Moved, fact.Target, time);
                break;
        }
    }

    /// <summary>地震独立的结算明确指出实际被推走的那个人。</summary>
    internal static void GroundSlide(Actor actor, long cast, long target)
    {
        if (Find(actor, cast, out var state)) Confirm(state, Result.Moved, target, World.world.getCurWorldTime());
    }

    /// <summary>实际地波扣血加入同一招的接续资料，与直接锤击分别记录。</summary>
    internal static void GroundDamage(Actor actor, long cast, in SpellEvent hit)
    {
        if (hit.Amount <= 0f || !Find(actor, cast, out var state)) return;
        Confirm(state, Result.Hit, hit.Target, World.world.getCurWorldTime());
        RecordResult(actor.id, cast, state.Technique.id, hit.Target, hit.Point, hit.Amount, "GroundImpact");
    }

    /// <summary>给实录附上已结算的离手物或震波伤害。</summary>
    internal static void RecordResult(long source, long cast, string technique, long target, Vector3 point,
        float healthLost, string marker)
    {
        if (!PixelFxExport.Recording) return;
        var note = new EffectEvent(EffectEventKind.Damage, World.world.getCurWorldTime(),
            new Point(point.x, point.y, point.z), Point.Zero, healthLost, -1, 0, source, target, marker);
        PixelFxExport.Note(technique, cast, note);
    }

    /// <summary>同一兵器、真实结果和短机会。纯出手或挥空时不能抢下一拍。</summary>
    private static bool CanContinue(Actor actor, Opportunity state, double now) =>
        !state.Cancelled && state.Links < 5 && ReferenceEquals(state.Weapon, actor.getWeapon()) && now >= state.Finish &&
        now - Math.Max(state.ResultAt, state.Finish) <= .85 &&
        ((state.Results & ~Result.Arrived) != 0 ||
         state.Technique?.ActiveUse.Maneuver.Motion is KnightManeuver.Cover or KnightManeuver.Withdraw &&
         (state.Results & Result.Arrived) != 0);

    /// <summary>只读取已经发生的战果。预览不消费机会、不改下次决策时间，也不替玩家发招。</summary>
    private static void PreviewLinks(ActorExtend caster, HashSet<ActiveAbilityHandle> choices)
    {
        Actor actor = caster.Base;
        if (!HighKnight(caster) || !opportunities.TryGetValue(actor.data, out var state) ||
            !CanContinue(actor, state, World.world.getCurWorldTime())) return;
        Evaluate(caster, state, choices);
    }

    /// <summary>较高阶骑士在正常战斗时从同一份已学清单寻找开局或兑现刚取得的接续。</summary>
    private static bool TryContinue(ActorExtend caster)
    {
        if (!HighKnight(caster)) return false;
        Actor actor = caster.Base;
        var state = opportunities.GetValue(actor.data, static _ => new Opportunity());
        return Evaluate(caster, state, null);
    }

    /// <summary>真实作用已经发生时，在收势中预选一次。只读取战场，绝不在命中回调里重入施放。</summary>
    private static void Anticipate(Actor actor, long cast)
    {
        if (!Find(actor, cast, out var state) || state.LookedAhead || ControllableUnit.isControllingUnit(actor) ||
            state.Links >= 5 || state.Results == Result.None || !double.IsPositiveInfinity(state.Finish) ||
            !actor.TryGetExtend(out var owner) || !HighKnight(owner)) return;
        state.LookedAhead = true;
        Vector2 step = actor.current_position - state.Start;
        state.Travel = step.sqrMagnitude > .04f ? step.normalized : state.Forward;
        if (!Evaluate(owner, state, null, anticipating: true) || !PixelFxExport.Recording) return;
        Vector2 foot = actor.current_position;
        PixelFxExport.Note(state.NextMove.id, cast, new EffectEvent(EffectEventKind.Marker, World.world.getCurWorldTime(),
            new Point(foot.x, foot.y, actor.position_height), Point.Zero, 0, -1, 0, actor.id, state.NextTarget, "KnightIntent"));
    }

    /// <summary>仅在旧动作的收势中提供预选朝向，受力、中断与换装立即作废。</summary>
    internal static bool TryFollowDirection(Actor actor, out Vector2 direction)
    {
        direction = default;
        if (!opportunities.TryGetValue(actor.data, out var state) || state.Cancelled || state.NextTarget == 0 ||
            !double.IsPositiveInfinity(state.Finish) || actor.under_forces ||
            !ReferenceEquals(state.Weapon, actor.getWeapon())) return false;
        var target = World.world.units.get(state.NextTarget);
        if (target == null || !target.isAlive()) return false;
        direction = (target.current_position - actor.current_position).normalized;
        return direction != Vector2.zero;
    }

    /// <summary>自动战斗和附体提示共用站位、受力与可达性判断。</summary>
    private static bool Evaluate(ActorExtend caster, Opportunity state, HashSet<ActiveAbilityHandle> preview,
        bool anticipating = false)
    {
        Actor actor = caster.Base;
        string group = actor.getWeaponAsset()?.group_id;
        if (string.IsNullOrEmpty(group) || !KnightTechniqueRuntimeService.CanAct(caster, anticipating) ||
            actor.under_forces || actor.position_height > .045f || actor.isInAir()) return false;
        double now = World.world.getCurWorldTime();
        bool execute = preview == null && !anticipating;
        if (execute && now < state.NextProbe) return false;
        bool linked = anticipating || CanContinue(actor, state, now);
        if (execute) state.NextProbe = now + (linked ? .095 : .20);
        // 受力期间原目标可能已经失效。只要仍在交战，就从已有空间索引重新观察身边敌人。
        if (!linked && !CombatWorldService.IsEngaged(actor) &&
            (actor.attack_target.isRekt() || !actor.canAttackTarget(actor.attack_target)) &&
            (state.Cancelled || state.Cast == 0 || now - state.Finish > .85)) return false;
        RefreshLearned(caster, state, group);
        if (state.Learned.Count == 0)
        {
            if (execute) CombatControl.Trace(actor, null, "NoUsableWeapon", 0);
            return false;
        }

        using var enemies = new ListPool<Actor>();
        var profile = WeaponCombatProfile.For(group);
        float radius = profile.Reach;
        bool readsWindup = profile.Intercept;
        foreach (var choice in state.Learned)
        {
            var use = choice.Technique.ActiveUse.Maneuver;
            if (use.Range > radius) radius = use.Range + .50f;
            readsWindup |= use.ReadsWindup;
        }
        Vector2 start = actor.current_position;
        CombatTargeting.ForEachHostile(actor, start, radius, target =>
        {
            if (target.isAlive() && !target.isFlying() && target.position_height < .12f)
                enemies.Add(target);
        });
        if (enemies.Count == 0) return false;
        // 密阵保留最近八人，再沿距离分层观察后排，避免突进总是只看见过近的敌人。
        enemies.Sort((left, right) => ((left.current_position - start).sqrMagnitude)
            .CompareTo((right.current_position - start).sqrMagnitude));
        using var targets = new ListPool<Target>();
        int limit = Math.Min(16, enemies.Count), near = 0;
        if (enemies.Count > limit)
            for (int i = 8; i < limit; i++)
                enemies[i] = enemies[8 + (i - 8) * (enemies.Count - 9) / 7];
        for (int i = 0; i < limit; i++)
        {
            Actor enemy = enemies[i];
            Vector2 delta = enemy.current_position - start;
            if (delta.sqrMagnitude < 5.76f) near++;
            bool clear = KnightTechniqueRuntimeService.IsStraightPathClear(start, enemy.current_position);
            if (!profile.Projectile && !clear) continue;
            Vector2 heading = delta.normalized;
            float distance = delta.magnitude;
            int cluster = 0, lane = 0, right = 0, left = 0;
            Vector2 side = new(heading.y, -heading.x);
            for (int j = 0; j < limit; j++)
            {
                Vector2 offset = enemies[j].current_position - start;
                if ((offset - delta).sqrMagnitude < 2.65f) cluster++;
                float along = Vector2.Dot(heading, offset);
                if (along > .1f && along < distance + .78f && (offset - heading * along).sqrMagnitude < .63f) lane++;
                if (offset.sqrMagnitude > 6.25f) continue;
                float lateral = Vector2.Dot(offset, side);
                if (lateral > .35f) right++;
                if (lateral < -.35f) left++;
            }
            targets.Add(new Target(enemy, heading, distance, enemy.attack_target == actor,
                readsWindup && CombatWorldService.SeesIncomingStrike(actor, enemy, now), cluster, lane, right, left, clear));
        }
        if (Choose(caster, state, targets, near, linked, preview, anticipating, profile)) return true;
        if (execute) CombatControl.Trace(actor, null, "NoTechniqueInReach", targets.Count);
        if (!execute || targets.Count == 0 || actor.attack_timer > 0 || !actor.isAttackPossible()) return false;

        // 失去原目标或斗气耗尽时，尝试眼前实际可达的敌人。仍由战术入口决定用随身能力还是基础动作。
        foreach (var target in targets)
        {
            if (!target.Clear || !target.Incoming && target.Actor != actor.attack_target) continue;
            if (target.Distance > actor.getAttackRange() + target.Actor.stats[strings.S.size]) break;
            if (!CombatWorldService.TryExecuteImmediate(caster, target.Actor, null, 0f, true)) return false;
            actor.setAttackTarget(target.Actor);
            return true;
        }
        return false;
    }

    /// <summary>人物换装、领悟、遗忘或替换时重读；平时只检查已学且当前武器可用的招式。</summary>
    private static void RefreshLearned(ActorExtend caster, Opportunity state, string group)
    {
        if (state.Group == group && state.Revision == caster.LearnedSkillRevision) return;
        state.Group = group;
        state.Revision = caster.LearnedSkillRevision;
        state.Learned.Clear();
        var available = KnightTechniqueCatalog.GetByWeaponGroup(group);
        foreach (var skill in caster.GetLearnedSkillsInOrder())
        {
            if (skill.IsNull || !skill.TryGetComponent(out SpecializedActiveAbility entry) ||
                entry.ProviderId != KnightTechniqueAbilityProvider.ProviderId) continue;
            var technique = Resolve(entry.EntryId);
            if (technique == null || technique.ActiveUse.Maneuver.Motion == KnightManeuver.None) continue;
            for (int i = 0; i < available.Count; i++)
            {
                if (available[i] != technique) continue;
                state.Learned.Add(new Choice(technique, new ActiveAbilityHandle(entry.ProviderId, skill, entry.EntryId),
                    entry.EntryId != technique.id));
                break;
            }
        }
    }

    /// <summary>依真实距离、来向、前招结果选出少量可尝试的动作，再用正式入口受理。</summary>
    private static bool Choose(ActorExtend caster, Opportunity state, ListPool<Target> targets, int near, bool linked,
        HashSet<ActiveAbilityHandle> preview, bool anticipating, WeaponCombatProfile profile)
    {
        Actor actor = caster.Base;
        float balance = CombatControl.Remaining(actor) / CombatControl.Capacity(actor);
        using var options = new ListPool<Option>();
        foreach (Choice choice in state.Learned)
        {
            var use = choice.Technique.ActiveUse.Maneuver;
            if (!KnightTechniqueAbilityProvider.Readiness(caster, choice.Handle, anticipating).CanUse ||
                linked && choice.Technique == state.Technique) continue;
            float range = use.Range > 0f ? use.Range : KnightTechniqueRuntimeService.ResolveMeleeRange(actor);
            Option best = default;
            float bestScore = 0f;
            foreach (Target target in targets)
            {
                if (target.Distance < use.Min || target.Distance > range + (linked ? .50f : .10f)) continue;
                float score = Score(actor, state, target, near, use, linked) + (choice.Variant ? .09f : 0f);
                if (linked && score > 0) score += Lineage.Prefer(caster, state.Technique.id, (int)state.Results, choice.Technique.id);
                if (score <= 0f) continue;
                // 只在原来合法的候选中调权。受压时向空侧脱身，敌人真失衡时争取追击。
                if (balance < .45f && use.Motion is KnightManeuver.Withdraw or KnightManeuver.Guard or
                    KnightManeuver.Retreat or KnightManeuver.Cover or KnightManeuver.VaultShot)
                    score += (.45f - balance) * 10f;
                if (CombatControl.Incapacitated(target.Actor) && use.Motion is KnightManeuver.Heavy or
                    KnightManeuver.Charge or KnightManeuver.Point or KnightManeuver.PursuitShot)
                    score += 2.1f;
                if (linked && state.NextMove == choice.Technique && target.Actor.id == state.NextTarget)
                    score += .65f;
                bool chooseSide = use.ChoosesOpenSide || use.Motion == KnightManeuver.Cover ||
                    profile.Intercept && use.Motion == KnightManeuver.Sweep ||
                    profile.Flank &&
                    use.Motion is KnightManeuver.Point or KnightManeuver.Guard or KnightManeuver.Sweep or KnightManeuver.Withdraw;
                int openSide = chooseSide ? target.OpenSide : 0;
                if (score <= bestScore || !KnightFootwork.TryPlan(actor, target.Actor, choice.Technique, use, linked,
                        state.Travel, openSide, out bool mirror, out Vector2 lead, out Vector2 landing)) continue;
                if (profile.Projectile && use.Motion != KnightManeuver.RainShot &&
                    !(use.Motion is KnightManeuver.StrafeShot or KnightManeuver.VaultShot or KnightManeuver.PursuitShot
                        ? KnightTechniqueRuntimeService.IsStraightPathClear(Vector2.Lerp(actor.current_position, landing, .72f),
                            target.Actor.current_position)
                        : target.Clear)) continue;
                if (profile.Intercept &&
                    use.Motion is KnightManeuver.Cover or KnightManeuver.Withdraw or KnightManeuver.Sweep)
                {
                    // 从长步的实际方向估算下一拍还能接近谁。离开包围可以拉开，空地上绕远则少选。
                    float gap = (target.Actor.current_position - landing).sqrMagnitude;
                    foreach (Target other in targets)
                        gap = Mathf.Min(gap, (other.Actor.current_position - landing).sqrMagnitude);
                    score -= Mathf.Max(0f, Mathf.Sqrt(gap) - 2.65f) * 2.35f;
                    if (score <= bestScore) continue;
                }
                if (use.ChoosesOpenSide && !profile.Projectile)
                {
                    float nearest = float.PositiveInfinity;
                    foreach (Target other in targets)
                        nearest = Mathf.Min(nearest, (other.Actor.current_position - landing).sqrMagnitude);
                    float gap = Mathf.Sqrt(nearest);
                    // 长横步落点也要能续战。主动退出时则看有没有真正拉开。
                    score += use.Motion == KnightManeuver.Withdraw
                        ? Mathf.Clamp(gap - target.Distance, -.75f, .85f)
                        : -Mathf.Max(0f, gap - 2.45f) * 1.1f;
                    if (score <= bestScore) continue;
                }
                var runtime = new SkillCastRuntimeData { MirrorFootwork = mirror, FootworkLead = lead };
                var targetInfo = new ActiveAbilityTarget(target.Actor, target.Actor.GetSimPos(), attackKingdom: actor.kingdom, runtimeData: runtime);
                if (!anticipating && !ActiveAbilityService.CanUse(caster, choice.Handle, targetInfo)) continue;
                best = new Option(choice, target.Actor, runtime, score);
                bestScore = score;
            }
            if (bestScore > 0f) options.Add(best);
        }
        if (preview != null)
        {
            foreach (var option in options) preview.Add(option.Choice.Handle);
            return options.Count > 0;
        }
        if (options.Count == 0) return false;
        options.Sort((left, right) => right.Score.CompareTo(left.Score));
        if (anticipating)
        {
            state.NextTarget = options[0].Target.id;
            state.NextMove = options[0].Choice.Technique;
            return true;
        }
        string prior = linked ? state.Technique.id : null;
        Result results = state.Results;
        Vector2 foot = actor.current_position;
        foreach (var option in options)
        {
            var target = new ActiveAbilityTarget(option.Target, option.Target.GetSimPos(), attackKingdom: actor.kingdom,
                runtimeData: option.Runtime);
            state.SelectedDepth = linked ? state.Links + 1 : 0;
            bool used;
            try { used = ActiveAbilityService.TryUse(caster, option.Choice.Handle, target, ActiveAbilityUseOrigin.Autonomous); }
            finally { state.SelectedDepth = 0; }
            if (!used) continue;
            var handle = option.Choice.Handle;
            actor.setAttackTarget(option.Target);
            CombatWorldService.RecordTechnique(actor, new CombatActionKey(handle.ProviderId, handle.Source.Pid, handle.EntryId));
            if (prior != null) RecordLink(actor, state.Cast, option, prior, results, foot);
            return true;
        }
        return false;
    }

    /// <summary>在场兵器的真实命中、挡实与落地回报。只持有本次交战的资料。</summary>
    internal sealed class LocalChain
    {
        private readonly Opportunity state = new();
        private SubWorldCombat scene;
        private bool linked;

        /// <summary>正式受理后才计入接续层数。</summary>
        internal void Start(Actor actor, ActiveAbilityHandle handle, Fighter target, Vector2 from, SubWorldCombat arena)
        {
            scene = arena;
            state.Links = linked ? state.Links + 1 : 0;
            linked = false;
            state.Weapon = actor.getWeapon();
            CloseObservation(state);
            state.Technique = Resolve(handle.EntryId);
            state.Performer = actor;
            state.LocalVariant = handle.EntryId;
            state.Finish = double.PositiveInfinity;
            state.Start = from;
            state.Travel = ((Vector2)target.Foot - from).normalized;
            state.Touched.Clear();
            state.Primary = 0;
            state.Results = Result.None;
        }

        /// <summary>场内编号只在本地解析，记录真实受术者。</summary>
        internal void Report(SpellEvent result)
        {
            var target = scene.Find(result.Target);
            var fact = result.Kind switch
            {
                SpellEventKind.Damage when result.Amount > 0 => Result.Hit,
                SpellEventKind.Blocked when result.Amount > 0 => Result.Guard,
                SpellEventKind.Ground => Result.Ground,
                SpellEventKind.Arrived when result.Amount >= .4f => Result.Arrived,
                _ => Result.None
            };
            if (target?.Forced == true) fact |= Result.Moved;
            if (fact != Result.None) Confirm(state, fact, target?.Person?.data?.id ?? 0, scene.Time);
        }

        /// <summary>收势后按实际移动方向重新计算下一招。</summary>
        internal void Finish(Vector2 foot)
        {
            state.Finish = scene.Time;
            if ((foot - state.Start).sqrMagnitude > .04f) state.Travel = (foot - state.Start).normalized;
        }

        /// <summary>用和主图相同的接续资格、夹击和出招评分，只从已学候选中选择。</summary>
        internal CombatActionCandidate Choose(Actor actor, Fighter body, Fighter target, CombatPlan plan, SubWorldCombat arena)
        {
            linked = false;
            if (!HighKnight(actor.GetExtend()) || !CanContinue(actor, state, arena.Time)) return null;
            Vector2 delta = target.Foot - body.Foot;
            Vector2 direction = delta.normalized, side = new(direction.y, -direction.x);
            int cluster = 0, lane = 0, left = 0, right = 0, near = 0;
            foreach (var enemy in arena.Fighters)
            {
                if (!enemy.Alive || body.Allied(enemy)) continue;
                Vector2 offset = enemy.Foot - body.Foot;
                if (offset.sqrMagnitude < 5.76f) near++;
                if ((offset - delta).sqrMagnitude < 2.65f) cluster++;
                float along = Vector2.Dot(direction, offset), lateral = Vector2.Dot(offset, side);
                if (along > .1f && along < delta.magnitude + .78f && lateral * lateral < .63f) lane++;
                if (offset.sqrMagnitude > 6.25f) continue;
                if (lateral > .35f) right++;
                if (lateral < -.35f) left++;
            }
            if (!arena.ClearPath(body.Foot, target.Foot)) return null;
            var current = new Target(target.Person, direction, delta.magnitude, target.Opponent == body,
                body.Tactics.Exchange is { Closed: false }, cluster, lane, right, left, true);
            float best = 0;
            CombatActionCandidate selected = null;
            foreach (var action in plan.ActionSequence)
            {
                var key = action.Candidate.Key;
                if (key.ProviderId != KnightTechniqueAbilityProvider.ProviderId ||
                    Resolve(key.EntryId) is not { } technique || technique == state.Technique) continue;
                var use = technique.ActiveUse.Maneuver;
                if (current.Distance < use.Min || current.Distance > use.Range) continue;
                float score = Score(actor, state, current, near, use, true, target.Opponent != null && target.Opponent != body);
                if (score > 0) score += Lineage.Prefer(actor.GetExtend(), state.Technique.id, (int)state.Results, technique.id);
                if (score <= best) continue;
                best = score;
                selected = action.Candidate;
            }
            linked = selected != null;
            return selected;
        }
    }

    /// <summary>不同招式按其作用对战况评分。同一条件可对数个已学招式成立。</summary>
    private static float Score(Actor source, Opportunity state, in Target target, int near, KnightManeuverUse use, bool linked, bool? cover = null)
    {
        KnightManeuver move = use.Motion;
        float distance = target.Distance;
        float turn = linked ? Vector2.Dot(state.Travel, target.Direction) : 1f;
        Result result = Result.None;
        if (linked)
            foreach (var touch in state.Touched)
                if (touch.Target == target.Actor.id) { result = touch.Facts; break; }
        bool touched = result != Result.None, same = touched && target.Actor.id == state.Primary;
        bool guard = (result & Result.Guard) != 0, moved = (result & Result.Moved) != 0;
        bool impact = linked && (state.Results & (Result.Hit | Result.Ground | Result.Moved | Result.Lifted | Result.Arrow)) != 0;
        bool withdrew = linked && state.Technique.ActiveUse.Maneuver.Motion == KnightManeuver.Withdraw &&
                        (state.Results & Result.Arrived) != 0;
        var profile = WeaponCombatProfile.For(source.getWeaponAsset()?.group_id);
        bool shield = profile.Intercept;
        bool hammer = profile.Impact;
        float score = move switch
        {
            KnightManeuver.Point => 3.7f + (same ? 1.5f : 0f) + (target.Incoming ? .55f : 0f) + (guard ? 2.2f : 0f),
            KnightManeuver.Flurry when near <= 2 && target.Actor.getHealth() > 1.35f * source.stats[strings.S.damage] =>
                4.15f + (same ? 1.6f : 0f),
            KnightManeuver.Sweep => 1.35f + 1.08f * near + (linked && !touched ? 1.95f - turn : 0f) +
                (shield && target.SplitPressure ? 1.65f : 0f),
            KnightManeuver.Split when near >= 2 && (target.SplitPressure || use.ChoosesOpenSide && target.Cluster >= 2) =>
                4.6f + .85f * Math.Min(near, 5) + (linked && !touched ? .5f : 0f),
            KnightManeuver.Whirl when near >= 2 && target.SplitPressure =>
                5.2f + .92f * Math.Min(near, 5) + (linked && !touched ? .85f : 0f) - .28f * distance,
            KnightManeuver.Advance when distance >= 1.3f =>
                3.5f + (moved && same ? 2.6f : 0f) + (withdrew ? 1.4f : 0f) + (near <= 1 ? 1.05f : 0f),
            KnightManeuver.Charge when target.Lane >= 2 => 2.9f + 1.12f * target.Lane + .31f * distance,
            KnightManeuver.Charge when near == 0 && distance > 3f => 3.6f + .34f * distance,
            KnightManeuver.RushStop when target.Lane <= 2 => 4.15f + (target.Incoming ? .9f : 0f) + (touched ? 1.0f : 0f),
            KnightManeuver.CloseSweep when distance < 1.6f => 4.3f + 1.3f * (1.6f - distance) + (target.Incoming ? .65f : 0f),
            KnightManeuver.Lift when (impact || use.ChoosesOpenSide && target.Incoming) &&
                distance < (use.ChoosesOpenSide ? 2.1f : 1.9f) && target.Actor.getHealth() > .46f * source.stats[strings.S.damage] =>
                3.8f + (same ? 1f : 0f) + (target.Cluster <= 2 ? 1.75f : 0f) + (guard ? 1.25f : 0f),
            KnightManeuver.Ground when impact || target.Cluster >= 2 =>
                1.35f + 1.28f * target.Cluster + ((result & Result.Lifted) != 0 ? 1.4f : 0f) + (moved ? .65f : 0f),
            KnightManeuver.Skyfall when hammer && (target.Cluster >= 2 || moved && same) =>
                2.35f + 1.32f * target.Cluster + (moved && same ? 1.35f : 0f),
            KnightManeuver.Skyfall when target.Cluster >= 3 => 1.35f + .88f * target.Cluster + (linked ? .6f : 0f),
            KnightManeuver.Skyfall when near == 0 && distance > 4.5f => 2.8f + .4f * distance,
            KnightManeuver.Turn when (impact || withdrew) && turn < .26f && (target.Incoming || touched) =>
                5.9f - 2.6f * turn + (target.Incoming ? .75f : 0f),
            KnightManeuver.Guard when target.Incoming => 3.7f + (distance < 1.45f ? .95f : 0f) +
                (shield ? (target.WindingUp ? 1.65f : 0f) + (target.Lane >= 2 ? 1.1f : 0f) : 0f) +
                (use.ReadsWindup && target.WindingUp ? 2.85f : 0f),
            KnightManeuver.Cover when target.Incoming || (cover ?? KnightFootwork.CanCoverAlly(source, target.Actor)) =>
                3.5f + (linked && !same ? 1.45f - .75f * turn : 0f) + (target.Incoming ? 0f : 2.3f) +
                (shield && target.SplitPressure ? 1.25f : 0f),
            KnightManeuver.Counter => 3.6f + (target.WindingUp ? 4.0f : target.Incoming ? .75f : 0f) +
                (guard ? 2.4f : 0f) + (distance < 1.2f ? .9f : 0f),
            KnightManeuver.Bash => 2.9f + (guard && (same || target.Incoming) ? 4.2f : 0f) +
                (distance < 1.65f ? 1.2f : 0f) + (shield ? (moved ? 1.2f : 0f) + .83f * target.Lane +
                (withdrew ? Mathf.Clamp(distance - 1.5f, 0f, 2.6f) : 0f) : 0f),
            KnightManeuver.Pull => 4.2f + (!touched ? .75f : 0f) + (near <= 2 ? 1f : 0f),
            KnightManeuver.Heavy => 2.9f + (same ? 1.85f : 0f) + (moved && same ? 1.1f : 0f) +
                (target.Cluster <= 1 ? 1.1f : 0f),
            KnightManeuver.Retreat when distance <= 3.25f => 7.1f + (target.Incoming ? 1f : 0f),
            KnightManeuver.Withdraw when near >= 3 && distance < 1.35f =>
                4.0f + .50f * Math.Min(near, 6) + (linked ? .65f : 0f) +
                ((shield || use.ChoosesOpenSide) && target.SplitPressure ? 1.8f : 0f),
            KnightManeuver.CheckAdvance when target.Incoming && distance < 1.85f =>
                3.9f + (linked && !touched ? 1.4f : 0f) + (near >= 2 ? .6f : 0f),
            KnightManeuver.Intercept when target.Incoming && target.Lane <= 1 && near <= 2 && distance >= 1.55f =>
                4.6f + (linked ? .55f : 0f),
            KnightManeuver.Shot => 3.2f + (same && (result & Result.Arrow) != 0 ? 2.0f : 0f),
            KnightManeuver.Fan when target.Cluster >= 2 => 3.3f + .92f * target.Cluster,
            KnightManeuver.LongShot when near == 0 => 4.0f + (same ? 1.0f : 0f) + .14f * distance,
            KnightManeuver.StrafeShot => 4.1f + (target.SplitPressure ? 2.9f : 0f) + (!target.Clear ? 2f : 0f) +
                (linked && !same ? 1.15f : 0f) + (target.Incoming ? .6f : 0f) - .16f * distance,
            KnightManeuver.PursuitShot when near == 0 => 3.85f + (moved && same ? 2.1f : 0f) +
                (same && (result & Result.Arrow) != 0 ? 1.1f : 0f) - .12f * distance,
            KnightManeuver.PulseShot when near <= 2 => 4.15f + (same && (result & Result.Arrow) != 0 ? 2.2f : 0f),
            KnightManeuver.LaneShot when target.Lane >= 2 => 4.45f + 1.1f * target.Lane,
            KnightManeuver.VaultShot => 3.3f + (target.SplitPressure ? 4.7f : 0f) + (near >= 2 ? 1f : 0f) +
                (!target.Clear ? 2.4f : 0f),
            KnightManeuver.RainShot when target.Cluster >= 3 && near <= 1 =>
                3.35f + 1.18f * target.Cluster + (!target.Clear ? 1.1f : 0f),
            _ => -20f
        };
        return score - distance * (move is KnightManeuver.LongShot or KnightManeuver.Fan or KnightManeuver.Charge or
            KnightManeuver.PursuitShot or KnightManeuver.LaneShot or KnightManeuver.RainShot ? .14f : .42f);
    }

    /// <summary>实录同时记所接前招和真正打开机会的结果。</summary>
    private static void RecordLink(Actor actor, long cast, in Option option, string prior, Result results, Vector2 foot)
    {
        if (!PixelFxExport.Recording) return;
        Vector2 heading = (option.Target.current_position - foot).normalized;
        var point = new Point(foot.x, foot.y, actor.position_height);
        var direction = new Point(heading.x, heading.y, 0f);
        double time = World.world.getCurWorldTime();
        PixelFxExport.Note(option.Choice.Technique.id, cast, new EffectEvent(EffectEventKind.Marker, time,
            point, direction, 1f, -1, 0, actor.id, option.Target.id, "KnightLink " + prior));
        PixelFxExport.Note(option.Choice.Technique.id, cast, new EffectEvent(EffectEventKind.Marker, time,
            point, direction, option.Runtime.FootworkLead.magnitude, -1, 0, actor.id, option.Target.id, "KnightOpening " + results));
    }
}
