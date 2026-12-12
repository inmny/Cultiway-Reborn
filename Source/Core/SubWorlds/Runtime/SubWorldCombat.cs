using System;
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
    internal sealed class LocalStatus(string key, double now)
    {
        internal readonly string Key = key;
        internal double Until, Next = now + 1;
        internal float Damage;
        internal long Pulses;
        internal bool Removed;
    }

    /// <summary>同一个存储中的参演人物。编号只供所属场次查找。</summary>
    internal sealed class Fighter
    {
        private readonly Entity entity;
        internal readonly bool Friendly;
        internal bool FacingRight;
        internal int Maximum;
        internal float Power;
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
            if (status == null || status.Until <= now) statuses[key] = status = new LocalStatus(key, now);
            status.Until = Math.Max(status.Until, now + duration);
            status.Damage = Mathf.Max(status.Damage, damage);
            return status;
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
        internal bool Alive => Health > 0;

        internal Fighter(Entity entity, bool friendly, int maximum)
        {
            this.entity = entity;
            Friendly = friendly;
            Maximum = Health = maximum;
        }

        internal void Move(Vector3 point) => entity.GetComponent<Position>().value = point;

        internal int Heal(float amount, double now)
        {
            if (!Alive) return 0;
            int restored = Mathf.Clamp(Mathf.RoundToInt(amount), 0, Maximum - Health);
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
    internal readonly HashSet<int> Frozen = new(), Scorched = new(), Burning = new();
    private long serial;
    internal long NextCast() => ++serial;
    internal readonly Dictionary<int, string> Materials = new();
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

    internal SubWorldCombat(int size, float resource)
    {
        initialResource = resource;
        var tiles = new SubWorldTile[size * size];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = new SubWorldTile("soil_high");
        Grid = new SubWorldGrid(new SubWorldMapData { Width = size, Height = size, Tiles = tiles });
    }

    internal void Channel(Vector2 start, Vector2 end, bool dryBank)
    {
        int first = Mathf.FloorToInt(Mathf.Min(start.x, end.x)) - 1;
        int last = Mathf.FloorToInt(Mathf.Max(start.x, end.x)) + (dryBank ? -1 : 3);
        for (int x = first; x <= last; x++)
        for (int y = (int)start.y - 3; y <= (int)start.y + 3; y++)
            if (Grid.Contains(x,y)) Grid.SetTile(Grid.GetIndex(x,y), new SubWorldTile(TileLibrary.shallow_waters.id));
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
