using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using strings;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>同一空间中的访客和居民都可发起交锋。只有实际交战者暂停原任务。</summary>
    internal static void MeetResidents(SubWorldManager manager, SubWorldRuntime space)
    {
        if (space.Clock.IsPaused || space.Combat != null || space.Layer.NextEncounter > space.Clock.LocalTime) return;
        var people = manager.GetVisitors(space).Where(p => p.Actor.isAlive()).ToArray();
        space.Layer.NextEncounter = space.Clock.LocalTime + .35;
        bool start = space.Layer.Effects.Count > 0 && people.Any(p => space.Layer.Effects.ContainsKey(p.Actor.id));
        for (int i = 0; i < people.Length; i++)
        for (int j = i + 1; j < people.Length; j++)
        {
            var one = people[i];
            var two = people[j];
            if (!space.TryGetActor(one.Local, out var a) || !space.TryGetActor(two.Local, out var b)) continue;
            float distance = (a.GetComponent<Position>().value - b.GetComponent<Position>().value).sqrMagnitude;
            if (distance > 144) continue;
            if (SkillTargetRelationResolver.HasHostileRelation(one.Actor, two.Actor) ||
                SkillTargetRelationResolver.HasHostileRelation(two.Actor, one.Actor)) { start = true; continue; }
            if (space.Animals.ContainsKey(one.Local)) (one, two) = (two, one);
            if (space.Animals.ContainsKey(two.Local) && SpiritBond.BindNearby(one.Actor, two.Actor, distance))
            {
                space.Animals.Remove(two.Local);
                space.TryWithdraw(two.Local);
                space.Layer.Bonds++;
            }
        }
        if (!start) return;
        var battle = new Encounter(manager, space);
        space.Combat = battle;
        space.AfterStep = battle.Update;
        space.OnRetire = battle.Close;
        battle.Update();
    }

    /// <summary>每个空间共用一个动作队列、一张法域表和一组真实目标。局部序号从不跨场查询。</summary>
    internal sealed class Encounter : ISubWorldEncounter
    {
        private readonly SubWorldManager manager;
        private readonly SubWorldRuntime space;
        private readonly SubWorldCombat scene;
        private readonly PathWorldKey generation;
        private readonly SpellFieldIndex fields = new();
        private readonly List<WorldSpellCast> spells = new();
        private readonly Dictionary<long, Participant> people = new();
        private readonly List<CombatantSnapshot> enemies = new();
        private double nextPlan;

        private sealed class Participant(long local, Fighter body)
        {
            internal readonly long Local = local;
            internal readonly Fighter Body = body;
            internal long Target;
            internal double Next;
            internal int Choice;
            internal KnightDuel Weapon;
            internal Fighter Opponent;
            internal WorldSpellCast Follow;
            internal void Report(SpellEvent result)
            {
                if (result.Kind != SpellEventKind.None) Follow?.SubmitExternal(result);
            }
            internal Actor Actor => Body.Person;
        }

        internal Encounter(SubWorldManager manager, SubWorldRuntime space)
        {
            this.manager = manager;
            this.space = space;
            generation = space.WorldKey;
            scene = new SubWorldCombat(space) { ConfirmHit = Hit };
        }

        /// <summary>离境使旧格网中的人体失效。只有选择了同一目标的追兵才前往这道门。</summary>
        public void Depart(long local, SubWorldPassage door, SubWorldRuntime destination)
        {
            if (!people.TryGetValue(local, out var target)) return;
            target.Body.Active = false;
            target.Target = 0;
            target.Body.OnMove = null;
            target.Weapon?.Dispose();
            target.Weapon = null;
            target.Body.SaveEffects(destination.Layer, scene.Time, destination.Clock.LocalTime);
            if (target.Next > scene.Time)
                destination.Layer.Recovery[target.Actor.id] = destination.Clock.LocalTime + target.Next - scene.Time;
            foreach (var p in people.Values)
            {
                if (p.Target != local || !p.Body.Alive || p.Body.Afflicted(scene.Time) ||
                    !destination.AllowsMember(p.Actor)) continue;
                p.Target = 0;
                space.CancelTask(p.Local);
                if (!space.Tasks.TryStart(Core.ActorAI.ActorTaskPlan.Roam, p.Local, door.Tile)) continue;
                space.Layer.Following[p.Actor.id] = new SubWorldLayer.Pursuit
                {
                    Tile = door.Tile, Target = target.Actor.id, Destination = destination.InstanceId,
                    Until = scene.Time + 12
                };
                // 被追者先离开门槛，避免自动返程与追兵在同一帧反向穿门。
                if (destination.Layer.Arrival.ContainsKey(target.Actor.id)) continue;
                destination.Layer.Arrival[target.Actor.id] = destination.Clock.LocalTime + 10;
                if (!manager.TryGetVisitor(target.Actor.id, out _, out long arrived)) continue;
                var exits = destination.ReachableGround(door.Arrival, 4);
                if (exits.Count > 1) destination.Tasks.TryStart(Core.ActorAI.ActorTaskPlan.Roam, arrived, exits[^1]);
            }
        }

        public bool Engaged(long local) => people.TryGetValue(local, out var p) && p.Target != 0;

        private void Join()
        {
            foreach (var (actor, local) in manager.GetVisitors(space))
            {
                if (people.ContainsKey(local) || !actor.isAlive() || !space.TryGetActor(local, out var entity)) continue;
                var body = scene.Add(entity.GetComponent<Position>().value, !space.Animals.ContainsKey(local),
                    actor.asset.id, actor.getMaxHealth());
                body.Person = actor;
                body.RestoreEffects(space.Layer, scene.Time);
                var owner = actor.GetExtend();
                body.ScaleCapacity = BattleSpellScale.Capacity(owner);
                body.Power = owner.GetPowerLevel();
                body.Health = actor.data.health;
                body.OnMove = position =>
                {
                    if (entity.IsNull || !scene.Contains(position)) return;
                    int cell = scene.Site(position);
                    if (!space.Navigation.IsTerrainPassable(cell)) return;
                    space.CancelTask(local);
                    entity.GetComponent<SubWorldMovement>().CurrentTileIndex = cell;
                    entity.GetComponent<Position>().value = position;
                    body.Sync(position);
                };
                var participant = new Participant(local, body);
                if (space.Layer.Recovery.TryGetValue(actor.id, out var recovery))
                {
                    participant.Next = recovery;
                    space.Layer.Recovery.Remove(actor.id);
                }
                people.Add(local, participant);
            }
        }

        private DamageSettlement Hit(Fighter source, Fighter victim, float damage, ElementComposition element, Vector3? point)
        {
            if (!victim.Active || victim.Person?.data == null || !victim.Person.isAlive()) return default;
            var actor = victim.Person;
            float guard = CombatDamageEffects.AbsorbDamage(ref damage, ref victim.Shield);
            var result = actor.GetExtend().ResolveHit(damage, ref element, source?.Person, AttackType.Other, false, null,
                contactOwnsFeedback: true);
            victim.Health = actor.data?.health ?? 0;
            victim.LastHit = scene.Time;
            var layer = space.Layer;
            layer.Battles++;
            layer.LastImpact = scene.Time;
            layer.ImpactAt = actor.id;
            layer.LastDamage = damage;
            layer.Absorbed += result.ShieldAbsorbed + guard;
            layer.Wounds += result.HealthLost;
            if (result.HealthLost > 0 && source?.Person != null)
                Assault(space, source.Person, actor, victim.Foot, result.HealthLost);
            if (result.HealthLost > 0 && victim.Health == 0 && source?.Person?.data != null &&
                manager.TryGetVisitor(source.Person.id, out long instance, out long local) && instance == space.InstanceId &&
                space.Animals.TryGetValue(local, out var winner) &&
                manager.TryGetVisitor(actor.id, out _, out long defeated) && space.Animals.ContainsKey(defeated))
            {
                winner.Home = scene.Site(victim.Foot);
                winner.NextAt = scene.Time;
                layer.Territories++;
            }
            return new DamageSettlement(result.HealthLost, result.ShieldAbsorbed + guard);
        }

        /// <summary>同步真实移动和支付，再按本地时钟推进全部正在作用的法体。多人共享一次回执队列。</summary>
        internal void Update()
        {
            if (scene.Closed) return;
            bool planning = scene.Time >= nextPlan;
            if (planning) Join();
            foreach (var p in people.Values)
            {
                var body = p.Body;
                if (!body.Active) continue;
                if (p.Actor.data == null || !space.Owns(generation, p.Local, p.Actor.id) || !p.Actor.isAlive())
                {
                    body.Active = false;
                    body.OnMove = null;
                    p.Weapon?.Dispose();
                    p.Weapon = null;
                    continue;
                }
                space.TryGetActor(p.Local, out var entity);
                body.Sync(entity.GetComponent<Position>().value);
                body.Health = p.Actor.data.health;
                var owner = p.Actor.GetExtend();
                if (owner.HasCultisys<Xian>()) body.Resource = owner.GetCultisys<Xian>().wakan;
                scene.Attacker = null;
                WorldSpellCast.Pulse(scene, body, "burn", ElementComposition.Static.Fire);
                WorldSpellCast.Pulse(scene, body, "poison", ElementComposition.Static.Poison);
            }
            scene.Flush();
            bool busy = false;
            foreach (var p in people.Values)
            {
                if (!p.Body.Alive) continue;
                if (planning) Plan(p);
                if (p.Weapon != null)
                {
                    scene.Attacker = p.Body;
                    if (p.Opponent.Alive) p.Weapon.Step(scene, p.Report);
                    if (!p.Opponent.Alive || p.Weapon.Finished)
                    {
                        p.Weapon.Dispose();
                        p.Weapon = null;
                        p.Follow = null;
                    }
                }
                busy |= p.Target != 0 || p.Weapon != null || p.Body.PendingPulse(scene.Time) || p.Body.HasEffects(scene.Time);
            }
            if (planning) nextPlan = scene.Time + .18;
            space.Layer.ConcurrentCasts = Math.Max(space.Layer.ConcurrentCasts, spells.Count);
            for (int i = spells.Count - 1; i >= 0; i--)
            {
                var cast = spells[i];
                scene.Attacker = cast.LocalCaster;
                if (cast.LocalCaster.Active) cast.StepLocal();
                if (cast.LocalCaster.Active && (!cast.Settled || scene.Pending ||
                    people.Values.Any(p => p.Weapon != null && p.Follow == cast))) continue;
                cast.Cancel();
                spells.RemoveAt(i);
            }
            scene.Attacker = null;
            foreach (var p in people.Values)
            {
                if (!p.Body.Active || p.Body.Alive) continue;
                p.Body.Active = false;
                p.Weapon?.Dispose();
                p.Weapon = null;
                space.Layer.Victories++;
                if (p.Actor.data != null) manager.ReleaseFallen(p.Actor.id);
            }
            if (!busy && spells.Count == 0 && !scene.Pending) Close();
        }

        private void Plan(Participant p)
        {
            var actor = p.Actor;
            var body = p.Body;
            enemies.Clear();
            foreach (var other in people.Values)
            {
                var enemy = other.Body;
                if (!enemy.Alive || body.Allied(enemy) || (body.Foot - enemy.Foot).sqrMagnitude > 400) continue;
                enemies.Add(new CombatantSnapshot(other.Actor, enemies.Count, other.Local, enemy.Foot,
                    other.Actor.getHealthRatio(), Mathf.Max(1, enemy.Power), 1f, 1f, true, other.Actor.isFlying(),
                    false, other.Target == p.Local, true));
            }
            if (space.Layer.Following.ContainsKey(p.Actor.id) || enemies.Count == 0)
            {
                if (p.Target != 0) space.CancelTask(p.Local);
                p.Target = 0;
                return;
            }
            var input = new CombatPlanningSnapshot
            {
                ActorId = p.Local, HealthRatio = actor.getHealthRatio(), SelfPower = Mathf.Max(1, body.Power),
                CurrentTargetId = p.Target, Position = body.Foot, Enemies = enemies.ToArray(),
                StaminaRatio = 1, ManaRatio = body.Resource > 0 ? 1 : 0, Morale = 1, WeaponDistance = 2,
                CanReachAirborneTarget = body.Resource > 0 || actor.isFlying()
            };
            if (!CombatPlanner.TrySelectPrimaryEnemy(input, out var picked)) { p.Target = 0; return; }
            if (p.Target == 0)
            {
                if (space.Tasks.IsRunning(p.Local, Core.ActorAI.ActorTaskPlan.Gather))
                {
                    var task = space.Tasks.Capture(p.Local, scene.Time);
                    space.Layer.InterruptedHarvest[p.Actor.id] = (int)task.Target;
                }
                space.CancelTask(p.Local);
            }
            p.Target = picked.Id;
            if (p.Weapon != null || body.Afflicted(scene.Time) || scene.Time < p.Next) return;
            var target = people[p.Target].Body;
            var offset = target.Foot - body.Foot;
            float distance = offset.magnitude;
            body.FacingRight = offset.x > 0;
            p.Next = scene.Time + .7;
            scene.Attacker = body;
            if (TryWeapon(p, target, distance) || Cast(p, target, distance)) return;
            if (distance <= 1.7f)
            {
                Hit(body, target, Mathf.Max(1, actor.stats[S.damage]), ElementComposition.Static.Earth, target.Foot);
                return;
            }
            if (!space.Tasks.Owns(p.Local) && space.Tasks.TryStart(Core.ActorAI.ActorTaskPlan.Roam, p.Local, scene.Site(target.Foot)))
                space.Layer.Pursuits++;
        }

        private bool Cast(Participant p, Fighter target, float distance)
        {
            var owner = p.Actor.GetExtend();
            if (!owner.HasCultisys<Xian>() || CombatControl.BlocksCast(p.Actor)) return false;
            var known = LearnedSpellV4Abilities.KnownRecipes(owner, false).ToArray();
            for (int n = 0; n < known.Length; n++)
            {
                int index = (p.Choice + n) % known.Length;
                string id = known[index];
                if (LearnedSpellV4Abilities.AttackShape(id) == null) continue;
                var recipe = SpellV4Catalog.RecipeFor(id);
                if (recipe == null || recipe.UpfrontCost > p.Body.Resource || distance > recipe.Range) continue;
                if (recipe.Source?.Kind == SpellSourceKind.Artifact && !SpellSourceRuntime.CanBorrow(p.Actor)) continue;
                var aim = new CastAim(p.Body.Foot, target.Foot, ((Vector2)(target.Foot - p.Body.Foot)).normalized, target.Id);
                var models = new LocalSpellModels { Actor = Visuals.PixelFx.ActorProjection.Read(p.Actor).Body, StrikeTier = WorldSpellCast.StrikeTier(owner) };
                if (recipe.Source?.Kind == SpellSourceKind.Artifact) models.Snapshot(p.Actor);
                var cast = WorldSpellCast.StartLocal(scene, p.Body, manager.EffectOrigin(space.InstanceId), recipe, aim, id, fields, models: models);
                if (cast == null) continue;
                if (!WakanResourceService.TrySpend(owner, recipe.UpfrontCost)) { cast.Cancel(); return false; }
                cast.Concurrent = spells;
                spells.Add(cast);
                p.Choice = index + 1;
                p.Next = scene.Time + Mathf.Max(.85f, recipe.Windup + .4f);
                space.Layer.Releases++;
                return true;
            }
            return false;
        }

        private bool TryWeapon(Participant p, Fighter enemy, float distance)
        {
            var owner = p.Actor.GetExtend();
            if (!owner.HasCultisys<Knight>()) return false;
            foreach (var skill in owner.GetLearnedSkillsInOrder())
            {
                if (skill.IsNull || !skill.TryGetComponent(out SpecializedActiveAbility entry) ||
                    entry.ProviderId != KnightTechniqueAbilityProvider.ProviderId) continue;
                var variant = SpellV4Creations.Find(entry.EntryId);
                if (!KnightTechniqueCatalog.TryGet(entry.EntryId, out var technique)) technique = variant?.Knight?.Technique;
                if (technique?.ActiveUse == null || !KnightTechniqueAccessService.TryResolveCurrentWeapon(owner, technique, out _, out _)) continue;
                var use = technique.ActiveUse;
                string group = technique.WeaponGroup;
                var motion = variant?.Knight?.Motion ?? use.ConstructionFor(group);
                if (motion?.Body == null || distance > use.Maneuver.Range || distance < use.Maneuver.Min) continue;
                float cost = variant?.Knight?.Cost ?? technique.VigorCost;
                ref var knight = ref owner.GetCultisys<Knight>();
                if (knight.vigor < cost) continue;
                var plan = AbilityCompiler.Compile(motion);
                if (plan.Body.Guard.Enabled) continue;
                using var payment = Skills.ConstructionResources.TryBegin(owner, "vigor", cost);
                if (payment == null) continue;
                var weapon = new KnightDuel(technique, group, plan, manager.EffectOrigin(space.InstanceId), variant?.Design.Cadence);
                weapon.Strength = Mathf.Max(1, p.Actor.stats[S.damage]);
                weapon.Start(scene, false, p.Body, enemy);
                if (variant?.Recipe != null)
                {
                    p.Follow = WorldSpellCast.ExternalLocal(scene, manager.EffectOrigin(space.InstanceId),
                        variant.Recipe, new LocalSpellModels(), p.Body, enemy, fields);
                    p.Follow.Concurrent = spells;
                    spells.Add(p.Follow);
                }
                p.Weapon = weapon;
                p.Opponent = enemy;
                payment.Commit();
                space.Layer.WeaponUses++;
                p.Next = scene.Time + technique.Cooldown;
                return true;
            }
            return false;
        }

        public void Capture()
        {
            foreach (var p in people.Values)
            {
                if (!p.Body.Alive || p.Actor.data == null || !space.Owns(generation, p.Local, p.Actor.id)) continue;
                p.Body.SaveEffects(space.Layer, scene.Time, scene.Time);
                if (p.Next > scene.Time) space.Layer.Recovery[p.Actor.id] = p.Next;
                else space.Layer.Recovery.Remove(p.Actor.id);
            }
        }

        internal void Close()
        {
            if (scene.Closed) return;
            Capture();
            foreach (var cast in spells) cast.Cancel();
            foreach (var p in people.Values) p.Weapon?.Dispose();
            scene.Close();
            space.AfterStep = space.OnRetire = null;
            space.Combat = null;
        }
    }
}
