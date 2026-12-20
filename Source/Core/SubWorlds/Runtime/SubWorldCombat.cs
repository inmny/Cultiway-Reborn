using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>一次本地交锋独占人物、地形、未决回执和时间。不会登记到持久世界表。</summary>
internal sealed class SubWorldCombat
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
        private readonly Entity entity;
        internal readonly bool Friendly;
        /// <summary>正式战斗按当前空间中的双方关系判断。演武场使用初始分组。</summary>
        internal Actor Person;
        internal bool Allied(Fighter other) => Person == null || other.Person == null ? Friendly == other.Friendly :
            Person == other.Person || !(Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(Person, other.Person) ||
                Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(other.Person, Person));
        internal Action<Vector3> OnMove;
        internal bool Active = true;
        internal bool Afflicted(double now) => Has("stagger", now) || Has("time", now) || Has("sleeping", now) || Has("bound", now);
        internal bool HasEffects(double now) => statuses.Values.Any(s => !s.Removed && s.Until > now);
        internal bool PendingPulse(double now) => statuses.Values.Any(s => s.Damage > 0 && s.Next <= s.Until && s.Until >= now);

        internal bool FacingRight;
        internal int Maximum;
        internal float Power;
        /// <summary>人物演武沿用本人的范围成长，封存物单独取功力。</summary>
        internal float ScaleCapacity = 1f;
        /// <summary>只随本场参演对象存在。</summary>
        internal readonly CombatBalance Balance = new();
        internal float Resource;
        internal Func<ElementComposition, float> MasteryMultiplier = static _ => 1f;
        internal readonly float[] Armor = new float[9];
        internal int Health;
        internal float Shield;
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

        internal void SaveEffects(SubWorldLayer layer, double now, double arrival)
        {
            layer.Effects.Remove(Person.id);
            foreach (var status in statuses.Values)
            {
                if (status.Removed || status.Until <= now) continue;
                if (!layer.Effects.TryGetValue(Person.id, out var list)) layer.Effects[Person.id] = list = new();
                list.Add(status.Shift(arrival - now));
            }
        }

        internal void RestoreEffects(SubWorldLayer layer, double now)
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
        internal long Id => entity.GetComponent<SubWorldActor>().LocalId;
        internal Vector3 Foot => entity.GetComponent<Position>().value;
        internal bool Alive => Active && Health > 0;

        internal Fighter(Entity entity, bool friendly, int maximum)
        {
            this.entity = entity;
            Friendly = friendly;
            Maximum = Health = maximum;
        }

        internal void Sync(Vector3 point) => entity.GetComponent<Position>().value = point;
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

    private readonly EntityStore store = new();
    private readonly List<Fighter> fighters = new();
    private readonly Queue<Action> pending = new();
    internal IReadOnlyList<Fighter> Fighters => fighters;
    internal readonly SubWorldGrid Grid;
    internal readonly SubWorldRuntime Runtime;
    internal Fighter FindPerson(long id) => fighters.Find(f => f.Active && f.Person?.data?.id == id);
    internal readonly HashSet<int> Frozen = new(), Scorched = new(), Burning = new();
    private long serial;
    internal long NextCast() => ++serial;
    internal readonly Dictionary<int, string> Materials = new();

    /// <summary>演武场每格初始有八点净灵。多次从同一出口取用时共用余量。</summary>
    private Dictionary<int, float> remainingWakan;

    /// <summary>只在演武场当前格收取，重播时随场地重建。</summary>
    internal float WithdrawClean(Vector2 point, float limit)
    {
        if (!Contains(point)) return 0f;
        if (Runtime != null)
        {
            if (Runtime.Layer == null) return 0;
            float used = Mathf.Min(limit, Runtime.Layer.Available);
            Runtime.Layer.Available -= used;
            return used;
        }
        int site = Site(point);
        remainingWakan ??= new();
        if (!remainingWakan.TryGetValue(site, out float available)) available = 8f;
        float amount = Mathf.Min(limit, available);
        remainingWakan[site] = available - amount;
        return amount;
    }
    internal Fighter Structure;
    internal double FrozenUntil;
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
    internal Func<Fighter, Fighter, float, ElementComposition, Vector3?, DamageSettlement> ConfirmHit;
    internal SubWorldCombat(SubWorldRuntime space)
    {
        Runtime = space;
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
        Entity entity = store.CreateEntity(new Position(foot), new SubWorldActor(asset, fighters.Count + 1, 0));
        var fighter = new Fighter(entity, friendly, maximum) { Resource = initialResource };
        fighters.Add(fighter);
        return fighter;
    }

    internal bool Owns(Fighter actor) => !Closed && actor != null && ReferenceEquals(Find(actor.Id), actor);
    internal Fighter Find(long id) => id > 0 && id <= fighters.Count ? fighters[(int)id - 1] : null;
    internal bool Contains(Vector2 point) => Grid.Contains(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
    internal bool Wall(Vector2Int cell) => !Grid.Contains(cell.x, cell.y) || Grid.GetMainType(Grid.GetIndex(cell.x, cell.y)).block;
    internal bool Wet(Vector2Int cell) => Grid.Contains(cell.x, cell.y) && Grid.GetMainType(Grid.GetIndex(cell.x, cell.y)).liquid;

    /// <summary>每步先交回之前已经排队的结果，回执中的追加请求推迟到下一步。</summary>
    internal void Flush()
    {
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
        pending.Clear();
        fighters.Clear();
    }
}
