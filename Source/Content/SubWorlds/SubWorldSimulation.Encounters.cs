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
    internal sealed class Encounter : ISubWorldEncounter
    {
        private readonly SubWorldManager manager;
        private readonly SubWorldRuntime space;
        private readonly SubWorldCombat scene;
        public SubWorldCombat Scene => scene;
        private readonly PathWorldKey generation;
        private SpellFieldIndex fields => scene.Casts.Fields;
        private List<PixelWorldCast> spells => scene.Casts.Active;
        private readonly Dictionary<long, Participant> people = new();
        private readonly List<CombatantSnapshot> enemies = new();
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
            internal long StrikeTarget;
            internal Vector3 StrikeAim;
            internal double StrikeAt;
            internal CombatTechniqueHistory History;
            internal int Revision;
            internal readonly Dictionary<string, double> Cooldowns = new();
            internal KnightDuel Weapon => Body.Weapon;
            /// <summary>活跃、休战与换层使用同一份剩余时间转换。</summary>
            internal void Save(SubWorldBattle layer, double now, double arrival)
            {
                long id = Actor.id;
                Body.SaveEffects(layer, now, arrival);
                layer.Balance[id] = Body.Balance.Shift(arrival - now);
                if (Body.Shield > 0) layer.Shields[id] = Body.Shield;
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
            if (!people.TryGetValue(local, out var target) || !target.Body.Active) return;
            // 在旧层保存离手时的敌对目标，避免离场后继续读取本人新位置和攻击对象。
            if (spells.Any(entry => entry is WorldSpellCast cast && cast.LocalCaster == target.Body && cast.HasReleased))
                target.Body.DepartedEnemies = new HashSet<long>(people.Values.Where(other => other.Body.Alive && !target.Body.Allied(other.Body))
                    .Select(other => other.Actor.id));
            target.Body.Active = false;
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

        public Fighter TargetOf(long local) => people.TryGetValue(local, out var p) && p.Body.Alive &&
            ReadBody(p.Target) is { Alive: true } target ? target : null;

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
                Hit(body, target, force, animation.Element, target.Foot);
                if (target.Alive && !animation.Vertical && target.Person != null && !target.Person.hasTrait(acid ? "poison_immune" : "fire_proof"))
                    target.Apply(acid ? "poison" : "burn", scene.Time, 3, force * .05f);
            }
        }

        public Fighter ReadBody(long local) => people.TryGetValue(local, out var p) && p.Body.Active ? p.Body : null;

        public bool Engaged(long local) => people.TryGetValue(local, out var p) && p.Body.Alive &&
            (p.Target != 0 || p.StrikeTarget != 0 || p.Weapon != null || p.Body.Afflicted(scene.Time));

        private void Join()
        {
            foreach (var (actor, local) in manager.GetVisitors(space))
            {
                if (people.ContainsKey(local) || !actor.isAlive() || !actor.hasHealth() || !space.TryGetActor(local, out var entity)) continue;
                var body = scene.Add(entity.GetComponent<Position>().value, !space.Animals.ContainsKey(local),
                    actor.asset.id, actor.getMaxHealth());
                body.Person = actor;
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
                participant.StrikeTarget = scene.FindPerson(order.Strike)?.Id ?? 0;
                participant.StrikeAim = new Vector3(order.X, order.Y, order.Z);
                participant.StrikeAt = order.At;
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
            if (source is { Active: false })
            {
                power ??= source.Power;
                source = null;
            }
            var result = actor.GetExtend().ResolveHit(damage, ref element, source?.Person, kind, false, power,
                contactPoint: point, contactOwnsFeedback: true);
            if (result.ShieldAbsorbed > 0f) victim.Absorptions++;
            if (result.HealthLost > 0) victim.Injuries++;
            victim.Health = actor.data?.health ?? 0;
            victim.LastHit = scene.Time;
            var layer = space.Battle;
            layer.Battles++;
            layer.LastImpact = scene.Time;
            layer.ImpactAt = actor.id;
            layer.LastDamage = damage;
            layer.Absorbed += result.ShieldAbsorbed;
            layer.Wounds += result.HealthLost;
            if (space.Layer != null && result.HealthLost > 0 && source?.Person != null)
                Assault(space, source.Person, actor, victim.Foot, result.HealthLost);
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
                    body.Active = false;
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
            if (planning)
            {
                requests.Clear();
                occupied.Clear();
                foreach (var p in people.Values)
                {
                    if (!p.Body.Alive || !space.TryGetActor(p.Local, out var local)) continue;
                    occupied.Add(scene.Site(p.Body.Foot));
                    int destination = local.GetComponent<SubWorldMovement>().TargetTileIndex;
                    if (destination >= 0) occupied.Add(destination);
                }
                foreach (var participant in people.Values)
                    if (participant.Body.Alive) Collect(participant);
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
                if (p.StrikeTarget != 0 && (p.Body.Afflicted(scene.Time) || scene.Time >= p.StrikeAt))
                    ConfirmStrike(p);
                if (p.Weapon != null)
                {
                    scene.Attacker = p.Body;
                    p.Weapon.Step(scene, p.Report);
                    if (p.Weapon.Finished)
                    {
                        p.Weapon.Dispose();
                        p.Body.Weapon = null;
                        p.Follow?.FinishExternal();
                        p.Follow = null;
                    }
                }
                busy |= p.StrikeTarget != 0 || p.Target != 0 || p.Weapon != null || p.Body.PendingPulse(scene.Time) || p.Body.HasEffects(scene.Time);
            }
            if (planning) nextPlan = scene.Time + .18;
            space.Battle.ConcurrentCasts = Math.Max(space.Battle.ConcurrentCasts, spells.Count);
            scene.Casts.AdvanceTo(scene.Time);
            scene.Attacker = null;
            foreach (var p in people.Values)
            {
                if (!p.Body.Active || p.Body.Alive) continue;
                p.Body.Active = false;
                p.Follow?.FinishExternal();
                p.Weapon?.Dispose();
                p.Body.Weapon = null;
                space.Battle.Victories++;
                if (p.Actor.data != null) manager.ReleaseFallen(p.Actor.id);
            }
            if (!busy && spells.Count == 0 && !scene.Pending) Close();
        }

        private void Collect(Participant p)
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
                    false, other.Target == p.Local, scene.ClearPath(body.Foot, enemy.Foot)));
            }
            if (space.Layer?.Following.ContainsKey(p.Actor.id) == true || enemies.Count == 0)
            {
                if (p.Target != 0 && space.Layer?.Following.ContainsKey(p.Actor.id) != true) space.CancelTask(p.Local);
                p.Target = 0;
                return;
            }
            var input = new CombatPlanningSnapshot
            {
                ActorId = p.Local, HealthRatio = actor.getHealthRatio(), SelfPower = Mathf.Max(1, body.Power),
                CurrentTargetId = p.Target, Position = body.Foot, Enemies = enemies.ToArray(),
                StaminaRatio = actor.data.stamina / Mathf.Max(1f, actor.getMaxStamina()),
                ManaRatio = actor.GetExtend().HasCultisys<Xian>() ? Mathf.Clamp01(body.Resource / Mathf.Max(1f, actor.stats[BaseStatses.MaxWakan.id]))
                    : actor.data.mana / Mathf.Max(1f, actor.getMaxMana()),
                Morale = actor.getHealthRatio(), WeaponDistance = CombatWorldService.WeaponDistance?.Invoke(actor.GetExtend()) ?? 0f,
                CanReachAirborneTarget = body.Resource > 0 || actor.isFlying()
            };
            if (!CombatPlanner.TrySelectPrimaryEnemy(input, out var picked)) { p.Target = 0; return; }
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
            p.Target = picked.Id;
            if (SpiritBond.IsKeeper(actor) && SpiritBond.Other(actor) is { } companion &&
                scene.FindPerson(companion.id) is { Alive: true } pet && (body.Foot - pet.Foot).sqrMagnitude <= 36)
                SpiritBond.Defend(actor, companion, people[p.Target].Actor);
            if (space.TryGetActor(p.Local, out var subject) && subject.GetComponent<SubWorldMovement>().Animation != null)
                return;
            if (p.Weapon != null || scene.FrozenAt(body) || body.Afflicted(scene.Time) || scene.Time < p.Next || p.StrikeTarget != 0) return;
            foreach (var action in spells)
                if (action is WorldSpellCast spell && spell.Holds(body)) return;
            var target = people[p.Target].Body;
            CaptureActions(p, input, target);
            if (input.Actions.Length == 0 && input.WeaponDistance <= 0)
                input.WeaponDistance = ContactReach(p, target);
            if (!space.Tasks.Owns(p.Local)) CapturePositions(input, target);
            requests.Add(input);
        }

        /// <summary>只提交本地格心和通视位。沿来路增加近身落点，避免包围者全都走进目标脚下。</summary>
        private void CapturePositions(CombatPlanningSnapshot input, Fighter target)
        {
            proposals.Clear();
            positions.Clear();
            Vector2 from = input.Position, centre = target.Foot;
            Add(from);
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

            void Add(Vector2 point)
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
                positions.Add(new CombatPositionCandidate(null, CombatPositionRole.Tactical, foot, pressure, 0, 0,
                    visible, isCurrentPosition: current));
            }
        }

        private static float ContactReach(Participant p, Fighter target) =>
            Mathf.Min(Mathf.Max(1f, p.Actor.stats[S.range]), Mathf.Max(1f, p.Body.Height + target.Height));

        /// <summary>并行规划汇合后按原采样顺序复验距离和敌意再提交。</summary>
        private void Execute(Participant p, CombatPlan plan, Fighter target)
        {
            var actor = p.Actor;
            var body = p.Body;
            if (body.Afflicted(scene.Time) || body.Allied(target)) return;
            var offset = target.Foot - body.Foot;
            float distance = offset.magnitude;
            body.FacingRight = Visuals.ActorActionDisplay.ResolveFacing(offset, body.FacingRight);
            if (space.TryGetActor(p.Local, out var local))
                local.GetComponent<SubWorldMovement>().FacingRight = body.FacingRight;
            scene.Attacker = body;
            if (Choose(p, plan, target)) return;
            p.Next = scene.Time + .35;
            float reach = ContactReach(p, target);
            if (distance <= reach + ActorHitBoundary.Radius(target.Height) && scene.ClearPath(body.Foot, target.Foot))
            {
                p.Next = scene.Time + Mathf.Max(.22f, 1f / Mathf.Max(.1f, actor.stats[S.attack_speed]));
                body.Animate(ActorActionId.Unarmed, scene.Time, .36f);
                if (space.Tasks.Owns(p.Local)) space.CancelTask(p.Local);
                p.StrikeAt = scene.Time + .14;
                p.StrikeTarget = target.Id;
                var aim = offset + Vector3.forward * (.5f * (target.Height - body.Height));
                p.StrikeAim = aim.sqrMagnitude > .0001f ? aim.normalized : Vector3.right;
                return;
            }
            if (space.Tasks.Owns(p.Local) || plan.MovementCommand != CombatMovementCommand.Move) return;
            int tile = scene.Site(plan.Position.Position);
            if (occupied.Contains(tile) || !space.Tasks.TryStart(Core.ActorAI.ActorTaskPlan.Roam, p.Local, tile)) return;
            occupied.Add(tile);
            space.Battle.Pursuits++;
        }

        /// <summary>刀尖沿起手方向扫到实际射程。前摇中移开的目标可躲开，先碰墙或护面就停止。</summary>
        private void ConfirmStrike(Participant p)
        {
            Fighter target = scene.Find(p.StrikeTarget);
            p.StrikeTarget = 0;
            var owner = p.Body;
            if (target is not { Alive: true } || owner.Allied(target) || owner.Afflicted(scene.Time) ||
                CombatControl.Incapacitated(p.Actor)) return;
            float reach = ContactReach(p, target);
            var start = owner.Foot + Vector3.forward * (.5f * owner.Height);
            var end = start + p.StrikeAim * reach;
            float force = Mathf.Max(1, p.Actor.stats[S.damage]);
            var tip = new AbilityCapsule(0, start, start, .12f, null);
            var finish = new AbilityCapsule(0, end, end, .12f, null);
            var body = ActorHitBoundary.Create(target.Foot, target.Height, default);
            var previous = ActorHitBoundary.Create(target.PreviousFoot, target.Height, default);
            if (!AbilityPairSweep.Find(tip, finish, previous, body, out float fraction, out var point, out _)) return;
            float wall = scene.FirstWall(new SpellFlightSegment(start, end), .12f);
            var guard = scene.FindGuard(owner, start, end, .12f, force);
            if (guard is { } block && block.Fraction <= fraction && block.Fraction < wall) block.Confirm();
            else if (fraction < wall) Hit(owner, target, force, ElementComposition.Static.Earth, point);
        }

        /// <summary>只在游戏线程采集本人已学的可用能力。规划器只读同一空间的数值快照。</summary>
        private readonly ActiveAbilityCombatActionProvider abilities = new();
        private readonly List<ActiveAbilityHandle> handles = new();
        private readonly List<CombatActionCandidate> options = new();

        private void CaptureActions(Participant p, CombatPlanningSnapshot input, Fighter target)
        {
            var owner = p.Actor.GetExtend();
            handles.Clear();
            options.Clear();
            ActiveAbilityService.Collect(owner, handles);
            foreach (var handle in handles)
            {
                if (!ActiveAbilityService.TryResolveProvider(handle, out var provider) || provider is not ISpatialAbility spatial ||
                    !spatial.SupportsSpace(owner, handle)) continue;
                if ((ActiveAbilityService.GetChannels(owner, handle) & ActiveAbilityChannel.Combat) == 0 ||
                    p.Cooldowns.TryGetValue(handle.EntryId, out double until) && until > scene.Time ||
                    !ActiveAbilityService.ResolveControlState(owner, handle).CanUse) continue;
                var descriptor = ActiveAbilityService.Describe(owner, handle);
                var tactical = ActiveAbilityService.ResolveTacticalProfile(owner, handle, target.Person);
                var purpose = ActiveAbilityCombatActionProvider.ResolvePurpose(tactical);
                float range = ActiveAbilityService.ResolveRange(owner, handle, target.Person);
                if (descriptor.Plan?.Body?.Guard.Enabled == true) purpose |= CombatActionPurpose.Defense;
                if (LearnedSpellV4Abilities.HasRoute(handle.EntryId)) purpose |= CombatActionPurpose.Mobility;
                if (purpose == CombatActionPurpose.None) continue;
                options.Add(abilities.Candidate(handle, descriptor, tactical, purpose, range,
                    ActiveAbilityService.ResolveEffectRadius(owner, handle), 12, true, 0,
                    descriptor.TargetMode == ActiveAbilityTargetMode.Point, descriptor.CloseStrike));
            }
            input.Revision = ++p.Revision;
            input.CommittedTargetId = p.Target;
            input.HighFidelity = true;
            input.PreferTechniques = true;
            input.Techniques = p.History;
            input.Actions = options.ToArray();
        }

        /// <summary>只负责把决策提交给正式能力入口。装备、预留、冷却与出手资格由各能力来源统一检查。</summary>
        private bool Choose(Participant p, CombatPlan plan, Fighter target)
        {
            if (plan.ActionSequence.Length == 0) return false;
            var site = new BattleOrder(scene, p.Body, target, manager.EffectOrigin(space.InstanceId));
            var order = new ActiveAbilityTarget(site, default);
            foreach (var chosen in plan.ActionSequence)
            {
                var handle = (ActiveAbilityHandle)chosen.Candidate.Payload;
                if (!ActiveAbilityService.TryUse(p.Actor.GetExtend(), handle, order, ActiveAbilityUseOrigin.Autonomous)) continue;
                p.Follow = site.Follow;
                if (p.Weapon != null) p.Body.WeaponResult = p.Report;
                p.Next = site.ReadyAt;
                p.History.Record(chosen.Candidate.Key, scene.Time);
                return true;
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
                    Strike = scene.Find(p.StrikeTarget)?.Person?.id ?? 0, At = p.StrikeAt,
                    X = p.StrikeAim.x, Y = p.StrikeAim.y, Z = p.StrikeAim.z,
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
