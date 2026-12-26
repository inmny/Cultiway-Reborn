using Cultiway.Core.Combat.Tactical;
using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.Pathfinding;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>一次本地交锋独占人物、地形、未决回执和时间。不会登记到持久世界表。</summary>
internal sealed class SubWorldCombat : IFlightSurface
{
    /// <summary>一份可独立解除、到期和计次的状态。寄印持有这次施加的实例。</summary>
    internal sealed class LocalStatus
    {
        public string Key;
        public double Until, Next;
        public float Damage;
        public long Pulses;
        public bool Removed;

        internal LocalStatus Shift(double delta) => new()
        {
            Key = Key, Until = Until + delta, Next = Next + delta, Damage = Damage, Pulses = Pulses
        };
    }

    /// <summary>同一个存储中的参演人物。编号只供所属场次查找。</summary>
    internal sealed class Fighter
    {
        /// <summary>身份号只在当前战场有效，离场后仍可供在途攻击归因。</summary>
        internal readonly long Id;
        /// <summary>采样脚点。移动写入由在场实体负责，演武和临时灵体直接推进。</summary>
        internal Vector3 Foot { get; private set; }
        /// <summary>临时灵体沿用召唤者的真实敌友关系。</summary>
        internal Fighter Principal;
        internal Fighter Opponent;
        /// <summary>仅正式对战人物持有，撤离后不带往下一层。</summary>
        internal CombatActorRuntime Tactics;
        /// <summary>上一次接触的施力者和同伴可借的机会。</summary>
        internal Fighter LastAttacker;
        internal CombatWorldService.Opening Opening;

        /// <summary>只向同场、正观察来招的对手发出预警。</summary>
        internal void Warn(Fighter source, CombatExchange window, double now)
        {
            if (Tactics == null || !Alive || !source.Alive || source != Opponent || Allied(source)) return;
            window.SourceFoot = source.Foot;
            window.ObserverFoot = Foot;
            CombatWorldService.TrackExchange(Tactics, window, now, Foot, true);
        }

        /// <summary>用最新落脚结束这一段，换层后丢弃旧机会。</summary>
        internal void FinishWarning(CombatExchange window, double now, double until)
        {
            if (!Alive || Tactics == null || Opponent?.Person != window.Source) return;
            window.ObserverFoot = Foot;
            window.SourceFoot = Opponent.Foot;
            CombatWorldService.FinishExchange(Tactics, window, now, until, Foot);
        }
        internal bool Forced => pushDuration > 0;
        internal float BonusDamage;
        internal float Stat(string key) => Person != null ? Person.stats[key] :
            AssetManager.actor_library.get(Species)?.base_stats[key] ?? 0f;

        internal CombatantSnapshot Snapshot(int index, long key, Fighter viewer, SubWorldCombat scene,
            long threatened = 0, Vector2 friend = default) =>
            new(Person, index, key, Foot, Person?.getHealthRatio() ?? (float)Health / Mathf.Max(1, Maximum),
                Mathf.Max(1, Power), 1f, 1f, true, Foot.z > .1f || Person?.isFlying() == true,
                viewer.LastAttacker == this && scene.Time - viewer.LastHit < 1.2, Opponent == viewer,
                scene.ClearPath(viewer.Foot, Foot), threatened, friend, threatened == 0 ? 0f : 1f,
                threatened == 0 ? CombatThreatSource.None : CombatThreatSource.NearbyAlly);
        internal readonly bool Friendly;
        /// <summary>离场时冻结旧层内的敌对关系。旧弹道不能借用新层的人际变化。</summary>
        internal HashSet<long> DepartedEnemies;
        internal string Species;
        /// <summary>正式战斗按当前空间中的双方关系判断。演武场使用初始分组。</summary>
        internal Actor Person;
        /// <summary>仅在本场有效的同行和移动记录，随战场销毁。</summary>
        internal Content.Riding Ride;
        /// <summary>本场上一次确认的承托位置，离开或受控时当场作废。</summary>
        internal Vector3 SupportOffset => Driver is { Alive: true } driver && driver.Ride.Companion == Person?.data?.id
            ? Vector3.forward * driver.Ride.Clearance : PassengerOffset + Ride.Offset(Ride.Contact, Height);
        /// <summary>由本场搭载关系提供的相对偏移，不改变寻路坐标。</summary>
        internal Vector3 PassengerOffset;
        /// <summary>只在同场骑乘期间借用驾驶者的离地高度，前后两具身体各自受击。</summary>
        internal Fighter Driver;

        internal bool Allied(Fighter other)
        {
            var left = Principal ?? this;
            var right = other.Principal ?? other;
            if (left == right) return true;
            var a = left.Person;
            var b = right.Person;
            if (left.DepartedEnemies != null && b?.data != null) return !left.DepartedEnemies.Contains(b.id);
            if (right.DepartedEnemies != null && a?.data != null) return !right.DepartedEnemies.Contains(a.id);
            if (a?.data == null || b?.data == null) return left.Friendly == right.Friendly;
            return a == b || !(Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(a, b) ||
                Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(b, a));
        }
        internal Action<Vector3> OnMove;
        internal bool Active = true;
        /// <summary>在保存迁出资料前释放仅在当前空间成立的控制权。</summary>
        internal event Action Leaving;
        internal void Depart()
        {
            if (!Active) return;
            Active = false;
            Leaving?.Invoke();
            Leaving = null;
        }
        internal bool Afflicted(double now) => LostSupport(now) || Person?.data != null && CombatControl.Incapacitated(Person) ||
            Has("stagger", now) || Has("bound", now);

        /// <summary>定身限制移动，踉跄打断动作，只有重控才强制离座。</summary>
        internal bool LostSupport(double now) => Person?.data != null && CombatControl.CannotHoldOn(Person) || Has("time", now) || Has("sleeping", now) ||
            Has("stunned", now) || Has("frozen", now) || Has("petrified", now);
        internal bool HasEffects(double now) => statuses.Values.Any(s => !s.Removed && s.Until > now);
        internal bool PendingPulse(double now) => statuses.Values.Any(s => s.Damage > 0 && s.Next <= s.Until && s.Until >= now);

        internal bool FacingRight;
        /// <summary>同一时点的动作供身体与法相投影共用。</summary>
        internal Sprite Frame;
        /// <summary>保留构造执行器的当前握点，动作结束即释放。</summary>
        internal Content.KnightCombat.KnightDuel Weapon;
        internal Action<SpellEvent> WeaponResult;

        /// <summary>局部战场与人物详情共用同一套出手、收势和独立受击姿态。</summary>
        internal ActorActionPose Pose(double now, ActorActionId motion, float preparation, float age, bool ready)
        {
            bool hurt = now - LastHit < .25;
            var clip = ActorActionClips.Get(hurt ? ActorActionId.Recoil : motion);
            float elapsed = hurt ? (float)(now - LastHit) : age - preparation;
            if (elapsed < 0 && preparation > 0) return clip.Sample(ActorActionPhase.Prepare, age / preparation);
            if (elapsed < clip.Action) return clip.Sample(ActorActionPhase.Act, elapsed / clip.Action);
            if (elapsed < clip.Action + clip.Recovery) return clip.Sample(ActorActionPhase.Recover, (elapsed - clip.Action) / clip.Recovery);
            return ready ? ActorActionClips.Ready(Content.KnightCombat.WeaponCombatProfile.For(Person?.getWeaponAsset()?.group_id).LongGrip)
                : new ActorActionPose(0, 1, 1);
        }
        internal ActorActionId Motion;
        internal double MotionStart = -100;
        internal float MotionDuration;
        internal void Animate(ActorActionId motion, double now, float duration)
        {
            Motion = motion;
            MotionStart = now;
            MotionDuration = duration;
        }
        /// <summary>正式人物取本人站立尺寸，演武场的标准参演者高一格。</summary>
        internal float Height = 1f;
        /// <summary>上一拍脚点，供运动目标的相对扫掠使用。</summary>
        internal Vector3 PreviousFoot;
        /// <summary>每位参战者单独持有受力进度，施力方退场后也能落地。</summary>
        private Vector3 pushStart, pushEnd;
        private double pushTime;
        private float pushHeight, pushDuration;
        private Skills.ImpulseArc? impulse;

        /// <summary>按人物的实际质量、速度与贴地时长建立受力轨迹，连续命中时继承当前速度。</summary>
        internal void Impulse(double now, Vector3 change, float slide)
        {
            if (change == Vector3.zero) return;
            var velocity = (impulse?.Speed(Math.Max(0, now - pushTime)) ?? Vector3.zero) + change;
            EndForce();
            bool ground = Foot.z <= .0001f && velocity.z <= 0;
            float mass = Person?.stats["mass"] ?? 1f;
            float gravity = Mathf.Clamp(mass * SimGlobals.m.gravity, .01f, 20f);
            if (ground) velocity.z = 0;
            var arc = new Skills.ImpulseArc(Foot, velocity, ground ? 0f : .3f * gravity * gravity);
            pushDuration = ground ? Mathf.Max(slide, .01f) : (float)arc.LandingAt(0);
            if (pushDuration <= 0) return;
            impulse = arc;
            pushTime = now;
        }
        /// <summary>只有运动实际结束，才允许使用到达点接招。被覆盖的推移先交回已走过的部分。</summary>
        private Action<Vector3> onStop;

        /// <summary>按受力开始的位置和实际时长推移。</summary>
        internal void Push(double now, Vector2 offset, float lift, float duration, Action<Vector3> completed = null)
        {
            EndForce();
            onStop = completed;
            pushStart = Foot;
            pushEnd = (Vector2)Foot + offset;
            pushTime = now;
            pushHeight = lift;
            pushDuration = Mathf.Max(.01f, duration);
        }

        /// <summary>一次击退按世界时间采样，同一时刻只提交一次。</summary>
        internal void AdvanceForce(SubWorldCombat scene)
        {
            if (pushDuration <= 0) return;
            if (!Alive) { EndForce(); return; }
            float u = Mathf.Clamp01((float)(scene.Time - pushTime) / pushDuration);
            Vector3 next;
            if (impulse is { } arc)
            {
                next = arc.Position(u * pushDuration);
                if (u >= 1f) next.z = 0;
            }
            else
            {
                next = Vector3.Lerp(pushStart, pushEnd, u * (2 - u));
                next.z += 4 * u * (1 - u) * pushHeight;
            }
            if (scene.ClearPath(Foot, next)) Move(next);
            else if (u >= 1f) Move((Vector2)Foot);
            if (u >= 1f) EndForce();
        }

        internal void EndForce()
        {
            pushDuration = 0;
            impulse = null;
            var done = onStop;
            onStop = null;
            done?.Invoke(Foot);
        }
        internal int Maximum;
        internal float Power;
        /// <summary>人物演武沿用本人的范围成长，封存物单独取功力。</summary>
        internal float ScaleCapacity = 1f;
        /// <summary>只随本场参演对象存在。</summary>
        internal CombatBalance Balance = new();
        internal float Resource;
        internal Func<ElementComposition, float> MasteryMultiplier = static _ => 1f;
        internal readonly float[] Armor = new float[9];
        internal int Health;
        /// <summary>无身份的参演者和早期存档的简单防护。</summary>
        internal float Shield;
        /// <summary>真实人物的护持由原身份保存，场内只取同一份容量。</summary>
        internal PersonalProtection.Charge Protection;
        internal float ShieldAt(double now) => Protection == null ? Shield : now < Protection.Until ? Protection.Remaining : 0f;
        internal Action<float, Vector3> OnAbsorb;
        internal int Growth;
        internal Vector3 Velocity;
        internal double LastHit = -1, LastHeal = -1;
        internal long Injuries, Absorptions;
        private readonly Dictionary<string, LocalStatus> statuses = new();
        internal LocalStatus Status(string key) => key != null && statuses.TryGetValue(key, out var status) ? status : null;
        internal bool Has(string key, double now) => Status(key)?.Until > now;

        internal LocalStatus Apply(string key, double now, double duration, float damage = 0f)
        {
            var status = Status(key);
            if (status == null || status.Until <= now) statuses[key] = status = new LocalStatus { Key = key, Next = now + 1 };
            status.Until = Math.Max(status.Until, now + duration);
            status.Damage = Mathf.Max(status.Damage, damage);
            return status;
        }

        internal void SaveEffects(SubWorldBattle layer, double now, double arrival)
        {
            layer.Effects.Remove(Person.id);
            foreach (var status in statuses.Values)
            {
                if (status.Removed || status.Until <= now) continue;
                if (!layer.Effects.TryGetValue(Person.id, out var list)) layer.Effects[Person.id] = list = new();
                list.Add(status.Shift(arrival - now));
            }
        }

        internal void RestoreEffects(SubWorldBattle layer, double now)
        {
            if (!layer.Effects.TryGetValue(Person.id, out var list)) return;
            foreach (var effect in list)
                if (!effect.Removed && effect.Until > now) statuses[effect.Key] = effect.Shift(0);
            layer.Effects.Remove(Person.id);
        }

        internal bool Clear(string key, double now)
        {
            if (!Has(key, now)) return false;
            statuses[key].Removed = true;
            statuses.Remove(key);
            return true;
        }

        internal readonly Dictionary<string, float> Reserves = new();
        internal bool Alive => Active && Health > 0;

        internal Fighter(long id, Vector3 foot, bool friendly, int maximum)
        {
            Id = id;
            PreviousFoot = Foot = foot;
            Friendly = friendly;
            Maximum = Health = maximum;
        }

        internal void Sync(Vector3 point) => Foot = point;
        internal void Move(Vector3 point)
        {
            if (OnMove == null) Sync(point);
            else OnMove(point);
        }

        internal int Heal(float amount, double now)
        {
            if (!Alive) return 0;
            int restored = Mathf.Clamp(Mathf.RoundToInt(amount), 0, Maximum - Health);
            if (Person != null)
            {
                int before = Person.data.health;
                Person.restoreHealth(restored);
                restored = Person.data.health - before;
            }
            Health += restored;
            if (restored > 0) LastHeal = now;
            return restored;
        }
    }

    /// <summary>换图后即便再次出现同号人物，也不能使用旧场次的查询结果。</summary>
    private readonly PathWorldKey generation;
    private readonly List<Fighter> fighters = new();
    private readonly Queue<Action> pending = new();
    internal IReadOnlyList<Fighter> Fighters => fighters;
    internal readonly SubWorldGrid Grid;
    internal readonly SubWorldRuntime Runtime;
    internal Fighter FindPerson(long id) => fighters.Find(f => f.Active && f.Person?.data?.id == id);
    internal readonly HashSet<int> Frozen = new(), Scorched = new(), Burning = new();
    /// <summary>当前实例和演武均与主图共用施放队列，独占本场数据。</summary>
    internal readonly Content.Combat.CombatCastBatch Casts = new();
    private long serial;
    internal long NextCast() => Runtime == null ? ++serial : ++Runtime.Battle.LastAction;
    internal readonly Dictionary<int, string> Materials = new();

    /// <summary>演武场每格初始有八点净灵。多次从同一出口取用时共用余量。</summary>
    private Dictionary<int, float> remainingWakan;

    /// <summary>只在演武场当前格收取，重播时随场地重建。</summary>
    internal float WithdrawClean(Vector2 point, float limit)
    {
        if (!Contains(point)) return 0f;
        if (!(limit > 0)) return 0;
        int site = Site(point);
        if (Runtime != null)
        {
            // 先使用真实汇入本格的净灵。不够才从这一层的公共余量提取。
            float local = 0;
            if (remainingWakan != null && remainingWakan.TryGetValue(site, out var held))
            {
                local = Mathf.Min(held, limit);
                remainingWakan[site] = held - local;
            }
            return local + Runtime.WithdrawClean(limit - local);
        }
        remainingWakan ??= new();
        if (!remainingWakan.TryGetValue(site, out float available)) available = 8f;
        float amount = Mathf.Min(limit, available);
        remainingWakan[site] = available - amount;
        return amount;
    }
    /// <summary>演武与洞天均在本场搬运净灵，不能通过局部坐标改动主图。</summary>
    internal float TransferClean(Vector2 from, Vector2 to, float limit, float efficiency, out float loss)
    {
        loss = 0;
        if (Closed || !Contains(from) || !Contains(to) || Site(from) == Site(to) || !(efficiency > 0 && efficiency <= 1)) return 0;
        float taken = WithdrawClean(from, limit);
        if (taken <= 0) return 0;
        int cell = Site(to);
        remainingWakan ??= new();
        if (!remainingWakan.TryGetValue(cell, out var prior)) prior = Runtime == null ? 8 : 0;
        float delivered = taken * efficiency;
        remainingWakan[cell] = prior + delivered;
        loss = taken - delivered;
        return delivered;
    }

    internal Fighter Structure;
    /// <summary>演武布景提供的同阵营载体，正式空间由实际契约和器物选择。</summary>
    internal Fighter Station;
    /// <summary>按照本场已确认的区域判断人物，不冻结场外其他行动。</summary>
    internal bool FrozenAt(Fighter body) => Content.Combat.SkillV4.TimeStopV4.Stops(Casts.Fields.Stops, body, body.Foot, Time);
    internal int Changes, Purged, Moves, ObjectChanges, UsedItems;
    internal float Recovered, Drained;

    internal int Site(Vector2 point) => Grid.GetIndex(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
    internal readonly SubWorldClock Clock = new(new SubWorldClockProfileAsset
    {
        id = "Cultiway.Duel", fixed_step = 1f / 60f, default_local_rate = 1f,
        runs_while_parent_paused = true, max_ticks_per_frame = 12,
        allowed_local_speed_options = [0f, .5f, 1f, 2f]
    });
    internal double Time => Clock.LocalTime;
    internal bool Pending => pending.Count != 0;
    internal int HealthLost, HealthRestored, Intercepts, Released, FollowUps, Applications;
    internal float Absorbed;
    internal bool MissingDryGround;
    internal int MissingTarget, UnavailableSlot;
    private readonly float initialResource;
    internal bool Closed { get; private set; }

    /// <summary>正式交锋只借用当前实例的地形和时钟，受击直接交给真实身份。</summary>
    internal Fighter Attacker;
    /// <summary>演武、箭矢和当地来客共用同一个护面查询。先选最近有效面，确认时才消耗。</summary>
    internal SpellContact? FindGuard(Fighter shooter, Vector3 from, Vector3 to, float radius, float force)
    {
        if (force <= 0f) return null;
        Fighter defender = null;
        float first = float.PositiveInfinity;
        foreach (var body in fighters)
        {
            if (body.Weapon == null || !body.Alive || body.Allied(shooter) ||
                !body.Weapon.Guard(from, to, radius, out float fraction) || fraction >= first) continue;
            first = fraction;
            defender = body;
        }
        if (defender == null) return null;
        Vector3 point = Vector3.Lerp(from, to, first);
        var guard = defender.Weapon;
        return new SpellContact(first, new SpellEvent(SpellEventKind.Blocked, point, defender.Id,
            guard.BlockAmount(force), (to - from).normalized), () =>
        {
            if (Closed || defender.Weapon != guard || !defender.Alive) return;
            float blocked = guard.Block(this, shooter.Id, point, force, defender.WeaponResult);
            if (blocked > 0 && Runtime != null) Runtime.Battle.GuardContacts++;
        });
    }

    internal delegate DamageSettlement Settle(Fighter source, Fighter victim, float amount,
        ElementComposition element, Vector3? point, AttackType kind = AttackType.Other, float? power = null);
    internal Settle ConfirmHit;
    internal SubWorldCombat(SubWorldRuntime space)
    {
        Runtime = space;
        generation = space.WorldKey;
        Clock = space.Clock;
        Grid = space.Grid;
    }

    internal SubWorldCombat(int size, float resource)
    {
        initialResource = resource;
        var tiles = new SubWorldTile[size * size];
        // 演武道两侧铺原版草皮。地基一律是高土，水道和施法所需地块随后按实际布景覆盖。
        var road = new SubWorldTile(TileLibrary.soil_high.id);
        var grass = new SubWorldTile(TileLibrary.soil_high.id, TopTileLibrary.grass_high.id);
        for (int x = 0; x < size; x++)
        {
            float centre = size * .5f + .61f * Mathf.Sin(x * .58f);
            for (int y = 0; y < size; y++)
            {
                float distance = Mathf.Abs(y - centre);
                bool bare = distance < 1.22f || distance < 1.95f && (x * 31 + y * 13) % 7 < 3;
                tiles[y * size + x] = bare ? road : grass;
            }
        }
        Grid = new SubWorldGrid(new SubWorldMapData { Width = size, Height = size, Tiles = tiles });
    }

    internal void Channel(Vector2 start, Vector2 end, bool dryBank)
    {
        int first = Mathf.FloorToInt(Mathf.Min(start.x, end.x)) - 1;
        int last = Mathf.FloorToInt(Mathf.Max(start.x, end.x)) + (dryBank ? -1 : 3);
        // 中段保留施法水路与指定的干岸，向上下游延伸时才改变河岸位置。
        var water = new SubWorldTile(TileLibrary.shallow_waters.id);
        for (int y = 0; y < Grid.Height; y++)
        {
            int distance = y - Mathf.FloorToInt(start.y);
            int bend = Mathf.RoundToInt(2.2f * Mathf.Sin(distance * .5f));
            int left = Mathf.Abs(distance) <= 1 ? first : first + bend - 1;
            int right = Mathf.Abs(distance) <= 1 ? last : last + bend + (distance % 3 == 0 ? 1 : 0);
            for (int x = Mathf.Max(0, left); x <= Mathf.Min(Grid.Width - 1, right); x++)
                Grid.SetTile(Grid.GetIndex(x, y), water);
        }
    }

    internal Fighter Add(Vector3 foot, bool friendly, string asset = "human", int maximum = 120)
    {
        var fighter = new Fighter(fighters.Count + 1, foot, friendly, maximum) { Resource = initialResource, Species = asset };
        fighters.Add(fighter);
        return fighter;
    }

    /// <summary>召唤和普通演武沿用同一份生命、阵营和受击规则。</summary>
    internal Fighter Summon(Vector3 point, Fighter owner, string species, double duration, int maximum = 120)
    {
        if (!Owns(owner) || !owner.Alive || !Contains(point) || Wall(Vector2Int.FloorToInt(point))) return null;
        var fighter = Add(point, owner.Friendly, species, maximum);
        fighter.Principal = owner.Principal ?? owner;
        fighter.Armor[^1] = ActorExtend.ArmorResistance(Mathf.Max(0, fighter.Stat(strings.S.armor)));
        _ = new Content.Combat.SummonDuty(this, owner, fighter, duration);
        return fighter;
    }

    internal bool Owns(Fighter actor) => !Closed && actor is { Active: true } &&
        (Runtime == null || Runtime.WorldKey == generation) && ReferenceEquals(Find(actor.Id), actor);
    internal Fighter Find(long id) => id > 0 && id <= fighters.Count ? fighters[(int)id - 1] : null;
    internal bool Contains(Vector2 point) => Grid.Contains(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
    /// <summary>地形和建筑沿用当前空间的导航占地，悬空缺口允许弹道通过。</summary>
    internal bool Wall(Vector2Int cell)
    {
        if (!Grid.Contains(cell.x, cell.y)) return true;
        int index = Grid.GetIndex(cell.x, cell.y);
        return Grid.GetTerrainType(index).block && !Grid.GetTile(index).AirOnly ||
               Runtime?.Navigation.BlocksBuilding?.Invoke(index) == true;
    }

    internal bool ClearPath(Vector3 from, Vector3 to) => FirstWall(new SpellFlightSegment(from, to), 0f) > 1f;

    /// <summary>移动、弓箭、护面和法体用同一条射线检查本地障碍。</summary>
    internal float FirstWall(in SpellFlightSegment flight, float halfHeight) => flight.FirstWall(halfHeight, this);

    bool IFlightSurface.AllowsFlight(Vector2Int cell, out bool solid)
    {
        solid = Wall(cell);
        return Grid.Contains(cell.x, cell.y);
    }

    internal bool Wet(Vector2Int cell) => Grid.Contains(cell.x, cell.y) && Grid.GetMainType(Grid.GetIndex(cell.x, cell.y)).liquid;

    /// <summary>每步先交回之前已经排队的结果，回执中的追加请求推迟到下一步。</summary>
    internal void Flush()
    {
        foreach (var fighter in fighters)
        {
            if (!fighter.Active) continue;
            if (fighter.Principal != null) fighter.PreviousFoot = fighter.Foot;
            if (!FrozenAt(fighter)) fighter.AdvanceForce(this);
        }
        int count = pending.Count;
        while (count-- > 0 && !Closed) pending.Dequeue()();
    }

    internal bool Enqueue(Action action)
    {
        if (Closed) return false;
        pending.Enqueue(action);
        return true;
    }

    internal void Close()
    {
        Closed = true;
        // 本场暂时集中的净灵退回原层。演武场的独立地格随演武结束。
        if (Runtime?.Layer != null && remainingWakan != null)
            foreach (float held in remainingWakan.Values) Runtime.Layer.Available += held;
        remainingWakan = null;
        Casts.Clear();
        foreach (var fighter in fighters) fighter.EndForce();
        pending.Clear();
        fighters.Clear();
    }
}
