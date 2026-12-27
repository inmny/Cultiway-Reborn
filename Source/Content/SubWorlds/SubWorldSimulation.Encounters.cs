using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.ActorAI;
using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Visuals.ActorActions;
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
        if (space.Clock.IsPaused || space.Combat != null || space.Battle.NextEncounter > space.Clock.LocalTime) return;
        var people = manager.GetVisitors(space).Where(p => p.Actor.isAlive() && p.Actor.hasHealth()).ToArray();
        space.Battle.NextEncounter = space.Clock.LocalTime + .35;
        foreach (var (hunter, local) in people)
        {
            if (!Wildlife.HungryHunter(hunter) || !space.TryGetActor(local, out var body)) continue;
            var origin = body.GetComponent<Position>().value;
            Actor prey = null;
            float nearest = 144f;
            foreach (var (other, id) in people)
            {
                if (!Wildlife.Edible(hunter, other) || !space.TryGetActor(id, out var target)) continue;
                float distance = (target.GetComponent<Position>().value - origin).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                prey = other;
            }
            if (prey == null) continue;
            Wildlife.Pursue(hunter, prey);
            foreach (var (ally, id) in people)
                if (Wildlife.PackMate(hunter, ally) && space.TryGetActor(id, out var mate) &&
                    (mate.GetComponent<Position>().value - origin).sqrMagnitude <= 36) Wildlife.Pursue(ally, prey);
        }
        bool start = space.Battle.Engagements.Count > 0 || space.Battle.Flights.Count > 0 || space.Battle.Effects.Count > 0 && people.Any(p => space.Battle.Effects.ContainsKey(p.Actor.id));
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
                if (space.Layer != null) space.Layer.Bonds++;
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
    internal sealed partial class Encounter : ISubWorldEncounter
    {
        private readonly SubWorldManager manager;
        private readonly SubWorldRuntime space;
        private readonly SubWorldCombat scene;
        public SubWorldCombat Scene => scene;
        private readonly PathWorldKey generation;
        private SpellFieldIndex fields => scene.Casts.Fields;
        private List<PixelWorldCast> spells => scene.Casts.Active;
        private readonly Dictionary<long, Participant> people = new();
        private readonly List<CombatantSnapshot> enemies = new(), allies = new();
        /// <summary>按当前空间的在场目标建立数值输入，规划阶段不查询原地图。</summary>
        private readonly List<CombatPlanningSnapshot> requests = new();
        private CombatPlan[] results = Array.Empty<CombatPlan>();
        private double nextPlan;
        private bool joined;
        private readonly HashSet<int> occupied = new();
        private readonly HashSet<int> proposals = new();
        private readonly List<CombatPositionCandidate> positions = new();

        private sealed class Participant(long local, Fighter body)
        {
            internal readonly long Local = local;
            internal readonly Fighter Body = body;
            internal long Target;
            internal double Next, NextDevice;
            /// <summary>普通近战在动作出手时复验原方向和实际遮挡。</summary>
            internal SceneMelee Strike;
            /// <summary>每次入场单独记忆，不复用主世界停放人物的交锋状态。</summary>
            internal CombatActorRuntime Mind => Body.Tactics;
            /// <summary>当前场地的队伍、短途飞行和上一招收势后保留的站位。</summary>
            internal CombatGroupKey Group;
            internal CombatDirective Directive;
            internal Flight Flight;
            /// <summary>定身施法到最后一个依赖身体的作用段结束才松开脚步。</summary>
            internal WorldSpellCast FixedCast;
            internal int Pending = -1;
            internal long PendingTarget;
            internal double PendingUntil;
            internal KnightTechniqueChains.LocalChain Chain;
            internal bool Reacting;
            internal int Revision;
            internal readonly Dictionary<string, double> Cooldowns = new();
            internal KnightDuel Weapon => Body.Weapon;
            /// <summary>活跃、休战与换层使用同一份剩余时间转换。</summary>
            internal void Save(SubWorldBattle layer, double now, double arrival)
            {
                long id = Actor.id;
                Body.SaveEffects(layer, now, arrival);
                layer.Balance[id] = Body.Balance.Shift(arrival - now);
                if (Body.Shield > 0 && Body.OnAbsorb == null) layer.Shields[id] = Body.Shield;
                else layer.Shields.Remove(id);
                if (Next > now) layer.Recovery[id] = arrival + Next - now;
                else layer.Recovery.Remove(id);
                layer.Cooldowns.Remove(id);
                foreach (var entry in Cooldowns)
                {
                    if (entry.Value <= now) continue;
                    if (!layer.Cooldowns.TryGetValue(id, out var timers)) layer.Cooldowns[id] = timers = new();
                    timers[entry.Key] = arrival + entry.Value - now;
                }
            }
            internal WorldSpellCast Follow;
            internal bool Mounted;
            internal void Report(SpellEvent result)
            {
                Chain?.Report(result);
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
            if (!people.TryGetValue(local, out var target) || !target.Body.Active) return;
            // 在旧层保存离手时的敌对目标，避免离场后继续读取本人新位置和攻击对象。
            if (spells.Any(entry => entry is WorldSpellCast cast && cast.LocalCaster == target.Body && cast.HasReleased))
                target.Body.DepartedEnemies = new HashSet<long>(people.Values.Where(other => other.Body.Alive && !target.Body.Allied(other.Body))
                    .Select(other => other.Actor.id));
            target.Body.Depart();
            target.Target = 0;
            target.Body.OnMove = null;
            target.Follow?.FinishExternal();
            target.Weapon?.Dispose();
            target.Body.Weapon = null;
            if (destination == null) return;
            target.Save(destination.Battle, scene.Time, destination.Clock.LocalTime);
            foreach (var p in people.Values)
            {
                if (p.Target != local || !p.Body.Alive || p.Body.Afflicted(scene.Time) ||
                    !destination.AllowsMember(p.Actor)) continue;
                p.Target = 0;
                space.CancelTask(p.Local);
                if (!space.Tasks.TryStart(Core.ActorAI.ActorTaskPlan.Roam, p.Local, door.Tile)) continue;
                space.Battle.Following[p.Actor.id] = new SubWorldConnections.Pursuit
                {
                    Tile = door.Tile, Target = target.Actor.id, Destination = destination.InstanceId,
                    Until = scene.Time + 12
                };
                // 被追者先离开门槛，避免自动返程与追兵在同一帧反向穿门。
                if (destination.Battle.Arrival.ContainsKey(target.Actor.id)) continue;
                destination.Battle.Arrival[target.Actor.id] = destination.Clock.LocalTime + 10;
                if (!manager.TryGetVisitor(target.Actor.id, out _, out long arrived)) continue;
                var exits = destination.ReachableGround(door.Arrival, 4);
                if (exits.Count > 1) destination.Tasks.TryStart(Core.ActorAI.ActorTaskPlan.Roam, arrived, exits[^1]);
            }
        }

        // 常驻人物以空间编号寻址，临时单位用负的场内编号，退出本场即失效。
        private Fighter Opponent(long key) => key < 0 ? scene.Find(-key) : ReadBody(key);

        public Fighter TargetOf(long local) => people.TryGetValue(local, out var p) && p.Body.Alive &&
            Opponent(p.Target) is { Alive: true } target ? target : null;

        /// <summary>以动画跨过的原始攻击掩模选区，改变当地地表，伤害与其他攻击共用一次结算。</summary>
        public void Strike(long local, AerialAction animation, bool right)
        {
            var body = ReadBody(local);
            if (body is not { Alive: true } || !animation.Vertical && WorldLawLibrary.world_law_peaceful_monsters.isEnabled()) return;
            var contact = new WorldInfluence.SurfaceContact(space, scene);
            bool acid = body.Person.hasTrait("zombie");
            Vector2Int origin = Vector2Int.FloorToInt(body.Foot);
            foreach (var delta in animation.Coverage(right))
            {
                var cell = origin + delta;
                if (!space.Grid.Contains(cell.x, cell.y)) continue;
                int tile = space.Grid.GetIndex(cell.x, cell.y);
                contact.Apply(tile, 2.5f, animation.Material, !animation.Vertical);
            }
            contact.Publish();
            foreach (var target in scene.Fighters)
            {
                if (!target.Alive || body.Allied(target) || !animation.Covers(Vector2Int.FloorToInt(target.Foot) - origin, right)) continue;
                float force = animation.Force(body.Person);
                WorldSpellCast.ResolveLocal(scene, target, force, animation.Element, body.Power, target.Foot, body);
                if (target.Alive && !animation.Vertical && target.Person != null && !target.Person.hasTrait(acid ? "poison_immune" : "fire_proof"))
                    target.Apply(acid ? "poison" : "burn", scene.Time, 3, force * .05f);
            }
        }

        public Fighter ReadBody(long local) => people.TryGetValue(local, out var p) && p.Body.Active ? p.Body : null;

        public bool Engaged(long local) => people.TryGetValue(local, out var p) && p.Body.Alive &&
            (p.Target != 0 || p.Strike.Target != 0 || p.Weapon != null || p.Body.Afflicted(scene.Time));

        private void Join()
        {
            foreach (var (actor, local) in manager.GetVisitors(space))
            {
                if (people.ContainsKey(local) || !actor.isAlive() || !actor.hasHealth() || !space.TryGetActor(local, out var entity)) continue;
                var body = scene.Add(entity.GetComponent<Position>().value, !space.Animals.ContainsKey(local),
                    actor.asset.id, actor.getMaxHealth());
                body.Person = actor;
                body.Tactics = new CombatActorRuntime();
                body.Protection = actor.GetExtend().Protection?.Available(scene.Time);
                body.Height = SpatialActorPose.Height(actor);
                body.FacingRight = entity.GetComponent<SubWorldMovement>().FacingRight;
                body.RestoreEffects(space.Battle, scene.Time);
                if (space.Battle.Balance.Remove(actor.id, out var balance)) body.Balance = balance;
                var owner = actor.GetExtend();
                body.Balance = owner.Balance ??= body.Balance;
                body.ScaleCapacity = BattleSpellScale.Capacity(owner);
                body.Power = owner.GetPowerLevel();
                body.Health = actor.data.health;
                body.OnMove = position =>
                {
                    if (!space.Owns(generation, local, actor.id) || !scene.Contains(position) ||
                        !scene.ClearPath(body.Foot, position)) return;
                    int cell = scene.Site(position);
                    if (!space.Navigation.IsTerrainPassable(cell) &&
                        !(entity.GetComponent<SubWorldMovement>().Flying && space.Grid.GetTile(cell).AirOnly)) return;
                    space.CancelTask(local);
                    entity.GetComponent<SubWorldMovement>().CurrentTileIndex = cell;
                    entity.GetComponent<Position>().value = position;
                    body.Sync(position);
                };
                var participant = new Participant(local, body);
                if (space.Battle.Recovery.TryGetValue(actor.id, out var recovery))
                {
                    participant.Next = recovery;
                    space.Battle.Recovery.Remove(actor.id);
                }
                if (space.Battle.Cooldowns.Remove(actor.id, out var timers))
                    foreach (var timer in timers)
                        if (timer.Value > scene.Time) participant.Cooldowns[timer.Key] = timer.Value;
                if (space.Battle.Shields.Remove(actor.id, out float shield)) body.Shield = shield;
                people.Add(local, participant);
            }
            if (joined) return;
            joined = true;
            // 先绑定全部人物，再解析持久目标。重建后的同一阵不发第二遍起手。
            foreach (var order in space.Battle.Engagements)
            {
                if (!manager.TryGetVisitor(order.Person, out var instance, out var key) || instance != space.InstanceId ||
                    !people.TryGetValue(key, out var participant)) continue;
                foreach (long opponent in order.Aggro)
                    if (scene.FindPerson(opponent)?.Person is { } other && !participant.Actor.isInAggroList(other))
                        participant.Actor.addAggro(other);
                if (manager.TryGetVisitor(order.Target, out var world, out long target) && world == space.InstanceId && people.ContainsKey(target))
                    participant.Target = target;
                participant.Strike.Target = scene.FindPerson(order.Strike)?.Id ?? 0;
                participant.Strike.Aim = new Vector3(order.X, order.Y, order.Z);
                participant.Strike.At = order.At;
                participant.Body.Animate(order.Motion, order.MotionStart, order.Duration);
            }
            space.Battle.Engagements.Clear();
            foreach (var save in space.Battle.Flights)
            {
                var cast = WorldSpellCast.Resume(save, null, scene, manager.EffectOrigin(space.InstanceId), fields);
            }
            space.Battle.Flights.Clear();
        }

        private DamageSettlement Hit(Fighter source, Fighter victim, float damage, ElementComposition element,
            Vector3? point, AttackType kind = AttackType.Other, float? power = null)
        {
            if (!victim.Active || victim.Person?.data == null || !victim.Person.isAlive()) return default;
            var actor = victim.Person;
            // 离场来源只提供出手时的强度，不能通过反伤和仇恨把另一层的本人拖入当前战场。
            if (source?.Principal != null)
            {
                power ??= source.Power;
                source = source.Principal;
            }
            if (source is { Active: false })
            {
                power ??= source.Power;
                source = null;
            }
            var result = kind == AttackType.Weapon && source?.Person != null
                ? KnightWeaponStrikeResolver.StrikeInScene(source.Person, actor, damage, source.Foot,
                    point ?? victim.Foot, scene.Casts.Timeline.Resolving ? scene.Casts.Timeline.ContactTime : scene.Time)
                : actor.GetExtend().ResolveHit(damage, ref element, source?.Person, kind, false, power,
                    contactPoint: point, contactOwnsFeedback: true);
            if (result.SettledCount == 0) return result;
            if (result.ShieldAbsorbed > 0f) victim.Absorptions++;
            if (result.HealthLost > 0) victim.Injuries++;
            victim.Health = actor.data?.health ?? 0;
            victim.LastHit = scene.Time;
            victim.LastAttacker = source;
            if (result.HealthLost > 0 && source?.Person != null && !victim.Allied(source))
            {
                (victim.Opening ??= new()).Offer(source.Person, "Hit", .58f, scene.Time);
                if (victim.Tactics?.Exchange is { } incoming && incoming.Source != source.Person)
                    victim.Tactics.Exchange = null;
            }
            var layer = space.Battle;
            layer.Battles++;
            layer.LastImpact = scene.Time;
            layer.ImpactAt = actor.id;
            layer.LastDamage = damage;
            layer.Absorbed += result.ShieldAbsorbed;
            layer.Wounds += result.HealthLost;
            if (space.Layer != null && result.HealthLost > 0 && source?.Person != null)
            {
                Assault(space, source.Person, actor, victim.Foot, result.HealthLost);
                OpportunityWorld.Current.Contact(space,source.Person,actor,result.HealthLost);
            }
            if (result.HealthLost > 0 && victim.Health == 0 && source?.Person?.data != null &&
                manager.TryGetVisitor(source.Person.id, out long instance, out long local) && instance == space.InstanceId &&
                space.Animals.TryGetValue(local, out var winner) &&
                manager.TryGetVisitor(actor.id, out _, out long defeated) && space.Animals.ContainsKey(defeated))
            {
                winner.Home = scene.Site(victim.Foot);
                winner.NextAt = scene.Time;
                if (space.Layer != null) space.Layer.Territories++;
            }
            return result;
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
                    body.Depart();
                    body.EndForce();
                    body.OnMove = null;
                    p.Follow?.FinishExternal();
                    p.Weapon?.Dispose();
                    p.Body.Weapon = null;
                    continue;
                }
                space.TryGetActor(p.Local, out var entity);
                body.PreviousFoot = body.Foot;
                body.Sync(entity.GetComponent<Position>().value);
                body.Health = p.Actor.data.health;
                var owner = p.Actor.GetExtend();
                if (owner.HasCultisys<Xian>()) body.Resource = owner.GetCultisys<Xian>().wakan;
                scene.Attacker = null;
                WorldSpellCast.TickEffects(scene, body);
            }
            scene.Flush();
            // 失去坐骑或离场不能沿用上次握点。使用本场时间，不读主世界停放位置。
            foreach (var row in people.Values)
                if (row.Body.Ride.Companion > 0 &&
                    (scene.Time - row.Body.Ride.Contact > .55 || row.Body.LostSupport(scene.Time) ||
                     scene.FindPerson(row.Body.Ride.Companion) is not { Alive: true } pet ||
                     pet.LostSupport(scene.Time) || SpiritBond.Other(row.Actor) != pet.Person))
                    row.Body.Ride = default;
            // 来招可能短于一次选敌间隔，每个本地步先处理已经观察到的交锋。
            foreach (var p in people.Values)
            {
                if (!p.Body.Alive) continue;
                if (p.FixedCast != null && !p.FixedCast.Holds(p.Body)) p.FixedCast = null;
                p.Body.Driver = null;
                p.Body.PassengerOffset = default;
                if (!p.Body.Forced && !p.Body.LostSupport(scene.Time) &&
                    LocalRides.Passenger(space, p.Actor.id, out var seat))
                {
                    p.Body.PassengerOffset = seat;
                    p.Pending = -1;
                    p.Target = 0;
                    p.Mounted = true;
                    continue;
                }
                if (RidingSystem.Follow(scene, p.Body))
                {
                    p.Pending = -1;
                    p.Target = 0;
                    p.Mounted = true;
                    if (p.Body.Driver is { } driver &&
                        driver.Opponent is { Alive: true, Person: not null } enemy && !p.Body.Allied(enemy) &&
                        !driver.Ride.Unsteady && scene.Time >= driver.Ride.NextAid && scene.Time >= p.Next && !Busy(p))
                    {
                        p.Body.Opponent = enemy;
                        driver.Ride.NextAid = scene.Time + .3;
                        Gather(p, enemy);
                        bool cast = false;
                        float distance = Vector2.Distance(p.Body.Foot, enemy.Foot);
                        foreach (var option in options)
                            if (CompanionAction.Allows(option, distance) && Use(p, enemy, option))
                            {
                                cast = true;
                                break;
                            }
                        if (cast || p.Strike.Begin(scene, p.Body, enemy, out p.Next))
                            driver.Ride.Aided(scene.Time, cast);
                    }
                    continue;
                }
                p.Mounted = false;
                p.Reacting = Respond(p);
                if (!p.Reacting && p.Pending >= 0) Walk(p);
            }
            if (planning)
            {
                requests.Clear();
                occupied.Clear();
                foreach (var p in people.Values)
                {
                    if (!p.Body.Alive || !space.TryGetActor(p.Local, out var local)) continue;
                    if (CombatWorldService.TryResolveCombatGroup(p.Actor, out p.Group, out var provider))
                        p.Directive = provider.ResolveDefaultDirective(p.Group, p.Actor);
                    else p.Directive = CombatDirective.Attack;
                    occupied.Add(scene.Site(p.Body.Foot));
                    int destination = local.GetComponent<SubWorldMovement>().TargetTileIndex;
                    if (destination >= 0) occupied.Add(destination);
                }
                foreach (var participant in people.Values)
                    if (participant.Body.Alive && !participant.Mounted) Collect(participant);
                if (results.Length < requests.Count) Array.Resize(ref results, Mathf.NextPowerOfTwo(requests.Count));
                space.Tasks.ComputeRanges(requests.Count, (start, end) =>
                {
                    for (int i = start; i < end; i++) results[i] = CombatPlanner.Plan(requests[i]);
                });
                for (int index = 0; index < requests.Count; index++)
                {
                    var request = requests[index];
                    var member = people[request.ActorId];
                    var plan = results[index];
                    results[index] = null;
                    if (!member.Body.Alive || !space.Owns(generation, member.Local, member.Actor.id) ||
                        member.Revision != plan.Revision || member.Target != request.CommittedTargetId ||
                        TargetOf(member.Local) is not { } target) continue;
                    Execute(member, plan, target);
                }
                requests.Clear();
            }
            bool busy = false;
            foreach (var p in people.Values)
            {
                if (!p.Body.Alive) continue;
                if (scene.FrozenAt(p.Body)) { busy = true; continue; }
                if (planning && scene.Time >= p.NextDevice && p.Actor.GetExtend().TryGetComponent(out DeviceCarrier carrier))
                {
                    var shot = InscribedDevices.LaunchInScene(carrier.Source, scene, p.Body,
                        manager.EffectOrigin(space.InstanceId), fields);
                    p.NextDevice = scene.Time + (shot == null ? .75 : 1.5);
                }
                p.Strike.Advance(scene, p.Body);
                if (p.Weapon != null)
                {
                    if (p.Weapon.Finished)
                    {
                        p.Chain?.Finish(p.Body.Foot);
                        p.Weapon.Dispose();
                        p.Body.Weapon = null;
                        p.Body.WeaponResult = null;
                        p.Follow?.FinishExternal();
                        p.Follow = null;
                    }
                }
                busy |= p.Flight != null || p.Strike.Target != 0 || p.Target != 0 || p.Weapon != null || p.Body.PendingPulse(scene.Time) || p.Body.HasEffects(scene.Time);
            }
            if (planning) nextPlan = scene.Time + .18;
            space.Battle.ConcurrentCasts = Math.Max(space.Battle.ConcurrentCasts, spells.Count);
            scene.Casts.AdvanceTo(scene.Time);
            scene.Attacker = null;
            foreach (var p in people.Values)
            {
                if (!p.Body.Active || p.Body.Alive) continue;
                p.Body.Depart();
                p.Follow?.FinishExternal();
                p.Weapon?.Dispose();
                p.Body.Weapon = null;
                space.Battle.Victories++;
                if (p.Actor.data != null) manager.ReleaseFallen(p.Actor.id);
            }
            if (!busy && spells.Count == 0 && !scene.Pending && !scene.Casts.HasOwners) Close();
        }

        private void Collect(Participant p)
        {
            var actor = p.Actor;
            var body = p.Body;
            enemies.Clear();
            allies.Clear();
            foreach (var other in people.Values)
            {
                var enemy = other.Body;
                if (p == other || !enemy.Alive || (body.Foot - enemy.Foot).sqrMagnitude > 400) continue;
                if (body.Allied(enemy))
                {
                    if (Partners(p, other)) allies.Add(enemy.Snapshot(allies.Count, other.Local, body, scene));
                    continue;
                }
                var threatened = people.GetValueOrDefault(other.Target);
                if (threatened == null || !threatened.Body.Alive || !Partners(p, threatened)) threatened = null;
                enemies.Add(enemy.Snapshot(enemies.Count, other.Local, body, scene,
                    threatened?.Local ?? 0, threatened?.Body.Foot ?? default));
            }
            foreach (var enemy in scene.Fighters)
                if (enemy.Principal != null && enemy.Alive && !body.Allied(enemy) && (body.Foot - enemy.Foot).sqrMagnitude <= 400)
                    enemies.Add(enemy.Snapshot(enemies.Count, -enemy.Id, body, scene));
            body.Opponent = null;
            if (space.Connections?.Following.ContainsKey(p.Actor.id) == true || enemies.Count == 0)
            {
                if (p.Target != 0 && space.Connections?.Following.ContainsKey(p.Actor.id) != true) space.CancelTask(p.Local);
                p.Target = 0;
                p.Pending = -1;
                body.Opponent = null;
                p.Mind.Exchange = null;
                return;
            }
            var input = new CombatPlanningSnapshot
            {
                ActorId = p.Local, HealthRatio = actor.getHealthRatio(), SelfPower = Mathf.Max(1, body.Power),
                CurrentTargetId = p.Target, Position = body.Foot, Enemies = enemies.ToArray(), Allies = allies.ToArray(),
                CurrentIntent = p.Mind.Plan?.Intent ?? CombatIntent.None,
                CurrentStanceKey = p.Mind.Plan?.PositioningActionKey,
                FormationCohesion = CombatWorldService.ResolveFormationCohesion(body.Foot, allies),
                Aggression = Mathf.Clamp01(actor.stats["personality_aggression"]),
                Rationality = Mathf.Clamp(actor.stats["personality_rationality"], -1f, 1f),
                CanRetreat = CombatWorldService.CanRetreat(actor), Directive = p.Directive,
                StaminaRatio = actor.data.stamina / Mathf.Max(1f, actor.getMaxStamina()),
                ManaRatio = actor.GetExtend().HasCultisys<Xian>() ? Mathf.Clamp01(body.Resource / Mathf.Max(1f, actor.stats[BaseStatses.MaxWakan.id]))
                    : actor.data.mana / Mathf.Max(1f, actor.getMaxMana()),
                Morale = actor.getHealthRatio(), WeaponDistance = CombatWorldService.WeaponDistance?.Invoke(actor.GetExtend()) ?? 0f,
                CanReachAirborneTarget = body.Resource > 0 || actor.isFlying()
            };
            if (!CombatPlanner.TrySelectPrimaryEnemy(input, out var picked))
            {
                if (p.Target != 0) space.CancelTask(p.Local);
                p.Target = 0;
                p.Pending = -1;
                body.Opponent = null;
                p.Mind.Exchange = null;
                return;
            }
            if (p.Target == 0)
            {
                if (space.Tasks.IsRunning(p.Local, Core.ActorAI.ActorTaskPlan.Withdraw))
                    space.Layer?.Returning.Add(p.Actor.id);
                if (space.Layer != null && space.Tasks.IsRunning(p.Local, Core.ActorAI.ActorTaskPlan.Gather))
                {
                    var task = space.Tasks.Capture(p.Local, scene.Time);
                    space.Layer.InterruptedHarvest[p.Actor.id] = (int)task.Target;
                }
                space.CancelTask(p.Local);
            }
            if (p.Target != picked.Id)
            {
                p.Pending = -1;
                p.Mind.Exchange = null;
            }
            p.Target = picked.Id;
            var target = body.Opponent = Opponent(p.Target);
            if (target == null) return;
            if (target.Person != null && SpiritBond.IsKeeper(actor) && SpiritBond.Other(actor) is { } companion &&
                scene.FindPerson(companion.id) is { Alive: true } pet && (body.Foot - pet.Foot).sqrMagnitude <= 36)
                SpiritBond.Defend(actor, companion, target.Person);
            if (space.TryGetActor(p.Local, out var subject) && subject.GetComponent<SubWorldMovement>().Animation != null)
                return;
            if (p.Reacting || p.Flight != null || Busy(p) || scene.Time < p.Next) return;
            CaptureActions(p, input, target);
            if (input.Actions.Length == 0 && input.WeaponDistance <= 0)
                input.WeaponDistance = SceneMelee.Reach(body, target);
            CombatWorldService.ReadFootwork(input, p.Mind, picked, input.Actions, scene.Time, picked.HasLineOfFire,
                input.PreferTechniques && CombatWorldService.ReadRoutes(actor, p.Mind));
            if (!space.Tasks.Owns(p.Local) && !CombatControl.BlocksMovement(actor)) CapturePositions(input, target);
            requests.Add(input);
        }

        /// <summary>只提交本地格心和通视位。沿来路增加近身落点，避免包围者全都走进目标脚下。</summary>
        private void CapturePositions(CombatPlanningSnapshot input, Fighter target)
        {
            proposals.Clear();
            positions.Clear();
            Vector2 from = input.Position, centre = target.Foot;
            Add(from);
            foreach (var ally in input.Allies)
            {
                Vector2 toEnemy = (centre - ally.Position).normalized;
                Offer(ally.Position + toEnemy * 1.25f, CombatPositionRole.Interpose, ally.Id);
                Offer(ally.Position - toEnemy, CombatPositionRole.AllyRally, ally.Id);
            }
            if (input.CanRetreat) Offer(from + (from - centre).normalized * 4f, CombatPositionRole.Safe, 0);
            if (input.Actions.Length > 0)
                CombatWorldService.SampleFootwork(from, centre, input.TargetLead, input.Actions, input.Enemies, Add);
            // 狭路中的动物也需要紧贴目标的可达位置。按格心采样，避免斜向取整漏掉近侧空位。
            if (input.Actions.Length == 0)
            {
                Add(centre + Vector2.right);
                Add(centre + Vector2.left);
                Add(centre + Vector2.up);
                Add(centre + Vector2.down);
            }
            Vector2 outward = (from - centre).normalized;
            Vector2 side = new(-outward.y, outward.x);
            for (int distance = 1; distance <= 4; distance++)
            {
                Vector2 stop = centre + outward * distance;
                Add(stop);
                Add(stop + side);
                Add(stop - side);
            }
            input.Positions = positions.ToArray();

            void Add(Vector2 point) => Offer(point, CombatPositionRole.Tactical, 0);

            void Offer(Vector2 point, CombatPositionRole role, long friend)
            {
                if (!scene.Contains(point)) return;
                int tile = scene.Site(point);
                if (!proposals.Add(tile)) return;
                bool current = positions.Count == 0;
                if (!current && (occupied.Contains(tile) || !space.Navigation.IsTerrainPassable(tile) ||
                    space.Navigation.BlocksBuilding?.Invoke(tile) == true)) return;
                Vector3 foot = current ? (Vector3)from : space.GetTileCenter(tile);
                ulong visible = 0;
                float pressure = 0;
                foreach (var enemy in input.Enemies)
                {
                    float gap = (enemy.Position - (Vector2)foot).sqrMagnitude;
                    pressure += 1f / Mathf.Max(1f, gap);
                    if (enemy.SnapshotIndex < 64 && scene.ClearPath(foot, enemy.Position)) visible |= 1UL << enemy.SnapshotIndex;
                }
                float support = 0, crowding = 0;
                foreach (var ally in input.Allies)
                {
                    float gap = (ally.Position - (Vector2)foot).sqrMagnitude;
                    support += ally.EstimatedPower / Mathf.Max(1, gap);
                    if (gap < 1f) crowding++;
                }
                positions.Add(new CombatPositionCandidate(null, role, foot, pressure, support, crowding,
                    visible, friend, current, fields.CostAt(people[input.ActorId].Actor, foot)));
            }
        }

        /// <summary>并行规划汇合后按原采样顺序复验距离和敌意再提交。</summary>
        private void Execute(Participant p, CombatPlan plan, Fighter target)
        {
            if (Concord.Occupied(p.Actor)) return;
            var actor = p.Actor;
            var body = p.Body;
            if (body.Afflicted(scene.Time) || body.Allied(target)) return;
            var offset = target.Foot - body.Foot;
            body.FacingRight = Visuals.ActorActionDisplay.ResolveFacing(offset, body.FacingRight);
            if (space.TryGetActor(p.Local, out var local))
                local.GetComponent<SubWorldMovement>().FacingRight = body.FacingRight;
            scene.Attacker = body;
            p.Mind.Plan = plan;
            if (plan.MovementCommand == CombatMovementCommand.Move)
            {
                CombatWorldService.RememberFlank(p.Mind, plan, body.Foot);
                p.Pending = scene.Site(plan.Position.Position);
                p.PendingTarget = p.Target;
                p.PendingUntil = scene.Time + 1.25;
            }
            if (TryOpening(p, target, plan)) return;
            if (p.Pending >= 0 && TryManeuver(p, target, plan)) return;
            // 走位和选招各自提交。定身动作保留目的地，离手后复核，移动施法可以当步行进。
            if (!Choose(p, plan, target) && scene.Time >= p.Mind.Techniques.BasicAttackAfter &&
                p.Strike.Begin(scene, body, target, out p.Next))
            {
                space.CancelTask(p.Local);
                return;
            }
            Walk(p);
        }

        /// <summary>只在游戏线程采集本人已学的可用能力。规划器只读同一空间的数值快照。</summary>
        private readonly ActiveAbilityCombatActionProvider abilities = new();
        private readonly List<ActiveAbilityHandle> handles = new();
        private readonly List<CombatActionCandidate> options = new();

        /// <summary>包含正在承载同伴的战斗者，统一核对场地、冷却和现有落点。</summary>
        private void Gather(Participant p, Fighter target)
        {
            var owner = p.Actor.GetExtend();
            handles.Clear();
            options.Clear();
            ActiveAbilityService.Collect(owner, handles);
            foreach (var handle in handles)
            {
                if (!ActiveAbilityService.TryResolveProvider(handle, out var provider) || provider is not ISpatialAbility spatial ||
                    !spatial.SupportsSpace(owner, handle)) continue;
                // 纯步法按路线选择，不能当作普通点地攻击。贴身投射从正式攻击配方判断。
                var recipe = SpellV4Catalog.RecipeFor(handle.EntryId);
                if (recipe?.Shape is ICombatTravel) continue;
                if ((ActiveAbilityService.GetChannels(owner, handle) & ActiveAbilityChannel.Combat) == 0 ||
                    p.Cooldowns.TryGetValue(handle.EntryId, out double until) && until > scene.Time ||
                    !ActiveAbilityService.ResolveControlState(owner, handle).CanUse) continue;
                var descriptor = ActiveAbilityService.Execution(owner, handle);
                var tactical = ActiveAbilityService.ResolveTacticalProfile(owner, handle, target.Person);
                var purpose = ActiveAbilityCombatActionProvider.ResolvePurpose(tactical);
                float range = ActiveAbilityService.ResolveRange(owner, handle, target.Person);
                if (descriptor.Plan?.Body?.Guard.Enabled == true) purpose |= CombatActionPurpose.Defense;
                if (SpellV4Catalog.BodyAttack(recipe)) purpose |= CombatActionPurpose.Offense;
                if (recipe?.Shape is GroundAreaV4.AreaShape area && fields.Covers(p.Actor, area, target.Foot)) continue;
                if (purpose == CombatActionPurpose.None) continue;
                options.Add(abilities.Candidate(handle, descriptor, tactical, purpose, range,
                    ActiveAbilityService.ResolveEffectRadius(owner, handle), 12, true, 0,
                    descriptor.TargetMode == ActiveAbilityTargetMode.Point, descriptor.CloseStrike));
            }
        }

        private void CaptureActions(Participant p, CombatPlanningSnapshot input, Fighter target)
        {
            Gather(p, target);
            var owner = p.Actor.GetExtend();
            input.Revision = ++p.Revision;
            input.CommittedTargetId = p.Target;
            input.HighFidelity = true;
            input.PreferTechniques = CombatWorldService.PrefersTechniques(owner, target.Person);
            input.Techniques = p.Mind.Techniques;
            input.Actions = options.ToArray();
        }

        /// <summary>只负责把决策提交给正式能力入口。装备、预留、冷却与出手资格由各能力来源统一检查。</summary>
        private bool Choose(Participant p, CombatPlan plan, Fighter target)
        {
            foreach (var action in plan.ActionSequence)
            {
                var ally = action.Use is CombatActionUse.Support or CombatActionUse.Defense ?
                    ReadBody(action.Target.Id) : null;
                if (Use(p, target, action.Candidate, ally)) return true;
            }
            return false;
        }

        public void Capture() => Capture(true);

        private void Capture(bool saving)
        {
            space.Battle.Flights.Clear();
            space.Battle.Engagements.Clear();
            if (saving) foreach (var cast in spells)
                if (cast is WorldSpellCast spell && spell.CaptureFlight() is { } flight) space.Battle.Flights.Add(flight);
            foreach (var p in people.Values)
            {
                if (!p.Body.Alive || p.Actor.data == null || !space.Owns(generation, p.Local, p.Actor.id)) continue;
                p.Save(space.Battle, scene.Time, scene.Time);
                if (!saving) continue;
                var order = new SubWorldBattle.Engagement
                {
                    Person = p.Actor.id, Target = TargetOf(p.Local)?.Person?.id ?? 0,
                    Strike = scene.Find(p.Strike.Target)?.Person?.id ?? 0, At = p.Strike.At,
                    X = p.Strike.Aim.x, Y = p.Strike.Aim.y, Z = p.Strike.Aim.z,
                    Motion = p.Body.Motion, Duration = p.Body.MotionDuration, MotionStart = p.Body.MotionStart
                };
                foreach (long opponent in p.Actor._aggression_targets)
                    if (manager.TryGetVisitor(opponent, out long world, out long local) && world == space.InstanceId &&
                        people.TryGetValue(local, out var other) && other.Body.Alive) order.Aggro.Add(opponent);
                space.Battle.Engagements.Add(order);
            }
        }

        internal void Close()
        {
            if (scene.Closed) return;
            Capture(false);
            foreach (var p in people.Values) p.Weapon?.Dispose();
            scene.Close();
            space.AfterStep = space.OnRetire = null;
            space.Combat = null;
        }
    }
}
