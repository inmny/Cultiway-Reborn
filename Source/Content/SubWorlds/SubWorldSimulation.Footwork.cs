using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    internal sealed partial class Encounter
    {
        /// <summary>只有同队、同国或结伴者共享支援与接力，旁观者不计入战力。</summary>
        private static bool Partners(Participant a, Participant b) =>
            a != b && b.Body.Alive && a.Body.Allied(b.Body) &&
            (a.Group.OwnerId != 0 && a.Group.Equals(b.Group) ||
             a.Actor.kingdom != null && a.Actor.kingdom == b.Actor.kingdom ||
             CombatWorldService.LinkedAlly?.Invoke(a.Actor, b.Actor) == true);

        /// <summary>收招、定身与强制位移期间不能重新占用身体。</summary>
        private bool Busy(Participant p)
        {
            if (p.Weapon != null || p.Body.Forced || scene.FrozenAt(p.Body) ||
                p.Body.Afflicted(scene.Time) || p.Strike.Target != 0) return true;
            foreach (var entry in spells)
                if (entry is WorldSpellCast spell && spell.Holds(p.Body)) return true;
            return false;
        }

        /// <summary>原意向只在短期内有效。收势、换敌、目标离场和同伴抢先占位均重新检查。</summary>
        private void Walk(Participant p)
        {
            if (p.Pending < 0) return;
            if (p.PendingTarget != p.Target || scene.Time >= p.PendingUntil || TargetOf(p.Local) is not { } target ||
                p.Body.Allied(target) || p.Flight != null || p.Body.Forced)
            {
                p.Pending = -1;
                return;
            }
            if (scene.Time < p.Mind.MovementPausedUntil || CombatControl.BlocksMovement(p.Actor) ||
                p.Weapon != null || p.Strike.Target != 0 || scene.FrozenAt(p.Body) || p.Body.Afflicted(scene.Time) ||
                p.FixedCast != null && p.FixedCast.Holds(p.Body)) return;
            int tile = p.Pending;
            p.Pending = -1;
            if (space.Tasks.Owns(p.Local) || occupied.Contains(tile) || !space.Navigation.IsTerrainPassable(tile) ||
                space.Navigation.BlocksBuilding?.Invoke(tile) == true ||
                !space.Tasks.TryStart(ActorTaskPlan.Roam, p.Local, tile)) return;
            occupied.Add(tile);
            space.Battle.Pursuits++;
        }

        /// <summary>接招与常规出手共用一次正式请求，只有受理成功才改变动作和历史。</summary>
        private bool Use(Participant p, Fighter target, CombatActionCandidate candidate, Fighter help = null)
        {
            return UseHandle(p, target, (ActiveAbilityHandle)candidate.Payload, default, candidate, help);
        }

        /// <summary>协同出手也由当前战场接管招式、动画与冷却。</summary>
        internal bool Combined(Actor actor, Actor enemy, ActiveAbilityHandle handle,
            Core.Skills.Components.SkillCastRuntimeData runtime)
        {
            var target=scene.FindPerson(enemy.id);
            if (target==null || !manager.TryGetVisitor(actor.id,out var world,out var local) ||
                world!=space.InstanceId || !people.TryGetValue(local,out var p) ||
                p.Actor!=actor || Busy(p) || p.Next>scene.Time) return false;
            return UseHandle(p,target,handle,runtime,null,null);
        }

        /// <summary>把能力受理后的动作、收势和下一拍交回当前战场。</summary>
        private bool UseHandle(Participant p, Fighter target, ActiveAbilityHandle handle,
            Core.Skills.Components.SkillCastRuntimeData runtime, CombatActionCandidate candidate,Fighter help)
        {
            var site = new BattleOrder(scene, p.Body, target, manager.EffectOrigin(space.InstanceId)) { Help = help };
            if (!ActiveAbilityService.TryUse(p.Actor.GetExtend(), handle, new ActiveAbilityTarget(site, runtime),
                    ActiveAbilityUseOrigin.Autonomous)) return false;
            p.Follow = site.Follow;
            if (p.Weapon != null && handle.ProviderId == KnightTechniqueAbilityProvider.ProviderId)
            {
                p.Body.WeaponResult = p.Report;
                p.Chain ??= new KnightTechniqueChains.LocalChain();
                p.Chain.Start(p.Actor, handle, target, p.Body.Foot, scene);
            }
            else p.Chain = null;
            p.Next = site.ReadyAt;
            if (candidate!=null)
            {
                p.Mind.Techniques.Record(candidate.Key, scene.Time);
                p.Mind.SpellLastStartedAt[candidate.Key] = scene.Time;
            }
            if (candidate==null || candidate.Profile.MovementMode != CombatActionMovementMode.Mobile || p.Weapon != null)
            {
                p.FixedCast = site.Cast;
                p.Mind.MovementPausedUntil = site.ReadyAt;
                // 给刚归还的脚点留出实际起步时间，不能在重获行动权的同一拍又收回路径。
                if (p.Pending >= 0 && p.Weapon == null) p.Next += .25;
                space.CancelTask(p.Local);
            }
            return true;
        }

        /// <summary>实际受力、躲开和同伴命中才有接招机会，普通出手不会重复消费同一次结果。</summary>
        private bool TryOpening(Participant p, Fighter target, CombatPlan plan)
        {
            var mind = p.Mind;
            double now = scene.Time;
            if (target.Person == null || !CombatWorldService.PrefersTechniques(p.Actor.GetExtend(), target.Person)) return false;
            if (p.Chain != null && p.Chain.Choose(p.Actor, p.Body, target, plan, scene) is { } link)
            {
                if (Use(p, target, link)) return true;
                p.Chain = null;
            }
            var window = mind.Exchange;
            bool counter = window is { Closed: true } && window.Source == target.Person && now < window.Until;
            var slot = target.Opening;
            if (!counter && (now < mind.NextRelay || slot == null || !slot.Available(p.Actor, now) ||
                scene.FindPerson(slot.Id) is not { Alive: true } source || source.Person != slot.Source ||
                (p.Body.Foot - source.Foot).sqrMagnitude > 324 || !scene.ClearPath(p.Body.Foot, source.Foot) ||
                !manager.TryGetVisitor(slot.Id, out var place, out var key) || place != space.InstanceId ||
                !people.TryGetValue(key, out var partner) || !Partners(p, partner))) return false;
            if (!scene.ClearPath(p.Body.Foot, target.Foot)) return false;
            options.Clear();
            foreach (var action in plan.ActionSequence)
                if (action.Use is CombatActionUse.Offense or CombatActionUse.Control &&
                    Vector2.Distance(p.Body.Foot, target.Foot) <= action.Candidate.Profile.MaxRange)
                    options.Add(action.Candidate);
            var chosen = CombatWorldService.TimelyAction(options, target.Person, now, counter ? window.Until : slot.Until);
            if (chosen == null || !Use(p, target, chosen)) return false;
            if (counter)
            {
                mind.Exchange = null;
                CombatWorldService.PublishExchange(window, CombatExchangeKind.CounterStarted, now,
                    chosen.Key.EntryId, target.Foot);
            }
            else slot.Consume(mind, p.Actor, target.Person, chosen.Key.EntryId, now);
            return true;
        }

        /// <summary>起手方向在亮招时冻结，只有仍在攻击范围内且来得及落脚的人才闪避。</summary>
        private bool Respond(Participant p)
        {
            if (p.Flight != null) return AdvanceFlight(p);
            var mind = p.Mind;
            var window = mind.Exchange;
            if (window == null) return false;
            double now = scene.Time;
            if (TargetOf(p.Local) is not { } target || target.Person != window.Source || target.Person?.data?.id != window.SourceId ||
                p.Body.Allied(target) || now >= window.Until || p.Body.Afflicted(now))
            {
                mind.Exchange = null;
                return false;
            }
            if (window.Closed)
            {
                // 回手时限常短于下一次选敌间隔，不要等到重新选位才检查。
                if (now < p.Next || now < window.DecideAt || Busy(p) || mind.Plan is not { } plan ||
                    plan.PrimaryEnemy.Id != p.Target) return false;
                window.DecideAt = now + .08;
                scene.Attacker = p.Body;
                return TryOpening(p, target, plan);
            }
            if (window.ConsideredStep || now >= window.ActiveFrom || now < mind.NextEvadeAt ||
                Busy(p) || now < mind.MovementPausedUntil) return false;
            if (now < window.DecideAt) return true;
            window.ConsideredStep = true;
            return window.InPath(p.Body.Foot) && Step(p, target, default, window);
        }

        /// <summary>先比较短途御空与已学身法。不合资格或未付费时仍可步行。</summary>
        private bool TryManeuver(Participant p, Fighter target, CombatPlan plan)
        {
            if (!CombatWorldService.PrefersTechniques(p.Actor.GetExtend(), target.Person) ||
                scene.Time < p.Mind.NextFootworkAt || scene.Time < p.Mind.MovementPausedUntil ||
                CombatControl.BlocksMovement(p.Actor) || occupied.Contains(p.Pending)) return false;
            Vector2 from = p.Body.Foot, goal = plan.Position.Position;
            float distance = Vector2.Distance(from, goal);
            if (distance < 1.3f || plan.ClosingForStrike && plan.PositioningProfile is { } strike &&
                Vector2.Distance(from, target.Foot) <= strike.MaxRange && fields.CostAt(p.Actor, from) <= 0) return false;
            if (distance >= 5.2f && p.Body.Ride.Companion == 0 && scene.Time >= p.Mind.NextFlightAt && CombatFlight.Eligible(p.Actor))
            {
                var delta = Vector2.ClampMagnitude(goal - from, 11f);
                if (CombatTravel.Open(scene, from, from + delta, StepKind.Wind) &&
                    CombatFlight.BeginLift(p.Actor, delta.magnitude) is { } power)
                {
                    p.Flight = new Flight(from, from + delta, scene.Time, plan, power);
                    space.CancelTask(p.Local);
                    p.Mind.NextFlightAt = scene.Time + 3.5;
                    p.Mind.NextFootworkAt = scene.Time + .85;
                    occupied.Add(scene.Site(from + delta));
                    p.Pending = -1;
                    return true;
                }
            }
            return Step(p, target, goal, null);
        }

        /// <summary>读取人物自己掌握的每一条步法，按实际轨迹、来招时间与地形择一。</summary>
        private bool Step(Participant p, Fighter target, Vector2 goal, CombatExchange window)
        {
            var mind = p.Mind;
            if (scene.Time < mind.NextEvadeAt || CombatControl.BlocksMovement(p.Actor) ||
                !CombatWorldService.ReadRoutes(p.Actor, mind)) return false;
            var owner = p.Actor.GetExtend();
            if (!CombatWorldService.PickRoute(p.Actor, mind, goal, window, scene.Time, scene, p.Body, occupied,
                fields.CostAt, out var selected, out var chosen)) return false;
            var order = new BattleOrder(scene, p.Body, target, manager.EffectOrigin(space.InstanceId)) { Step = chosen };
            if (!ActiveAbilityService.TryUse(owner, selected, new ActiveAbilityTarget(order, default),
                ActiveAbilityUseOrigin.Autonomous)) return false;
            space.CancelTask(p.Local);
            occupied.Add(scene.Site(chosen.Landing));
            p.Pending = -1;
            p.Next = Math.Max(p.Next, Math.Max(order.ReadyAt, scene.Time + chosen.Travel + chosen.Recovery));
            CombatWorldService.RecordStep(mind, selected, chosen, scene.Time, window);
            return true;
        }

        /// <summary>当地时钟上的一段掠行，途中只在首次越过出手点时尝试一次移动施法。</summary>
        private sealed class Flight(Vector2 start, Vector2 goal, double at, CombatPlan plan, CombatFlight.Lift lift)
        {
            internal readonly Vector2 From = start, To = goal;
            internal double Start = at;
            internal readonly CombatFlight.Lift Lift = lift;
            internal float Duration => Lift.Seconds;
            internal readonly CombatPlan Plan = plan;
            internal bool Tried;
        }

        /// <summary>沿途重新检查通路、控制和敌意。失去目标时落回当前格。</summary>
        private bool AdvanceFlight(Participant p)
        {
            var flight = p.Flight;
            var body = p.Body;
            if (scene.FrozenAt(body)) { flight.Start += space.Clock.Profile.fixed_step; return true; }
            float t = Mathf.Clamp01((float)(scene.Time - flight.Start) / flight.Duration);
            Vector3 next = flight.Lift.Point(p.Actor, flight.From, flight.To, t, body.Opponent is { } foe ? (Vector2)foe.Foot : null);
            if (TargetOf(p.Local) is not { } target || body.Allied(target) || body.Forced ||
                CombatControl.BlocksMovement(p.Actor) || !CombatTravel.Open(scene, body.Foot, next, StepKind.Wind))
            {
                p.Flight = null;
                if (flight.Lift.Wings) VigorArt.Land(p.Actor);
                if (!body.Forced) body.Move((Vector2)body.Foot);
                return false;
            }
            body.Move(next);
            if (t >= 1f) p.Flight = null;
            else if (t >= .35f && !flight.Tried)
            {
                flight.Tried = true;
                using var choices = new ListPool<CombatPlannedAction>();
                foreach (var action in flight.Plan.ActionSequence)
                    if (action.Candidate.Profile.MovementMode == CombatActionMovementMode.Mobile &&
                        action.Use is CombatActionUse.Offense or CombatActionUse.Control &&
                        SpellV4Catalog.CanMoveDuringCast(SpellV4Catalog.RecipeFor(action.Candidate.Key.EntryId))) choices.Add(action);
                scene.Attacker = body;
                while (choices.Count > 0)
                    if (Use(p, target, CombatWorldService.NextSpell(p.Mind, choices).Candidate)) break;
            }
            return true;
        }
    }
}
