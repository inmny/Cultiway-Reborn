using System;
using System.Runtime.CompilerServices;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Pathfinding;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

/// <summary>主世界城镇共享的近期见闻。只在所属世界线程写入，读者取得不含人物引用的值。</summary>
internal static partial class SettlementWatch
{
    /// <summary>逐步退警，恢复期允许重新接单。</summary>
    internal enum State { Quiet, Watch, Alarm, Overrun, Recover }

    /// <summary>单次威胁的位置和权重，同一来源只保留最新的脚点。</summary>
    private struct Signal
    {
        internal long Id;
        internal int X, Y;
        internal double Day;
        internal float Weight, Speed, Reach;
        internal bool Inside;
    }

    /// <summary>压力中心用于寻找撤离方向，工位安全仍由局部风险决定。</summary>
    internal readonly struct View(State phase, float power, Vector2 center)
    {
        internal readonly State Phase = phase;
        internal readonly float Power = power;
        internal readonly Vector2 Center = center;
        internal bool Danger => Phase is State.Alarm or State.Overrun;

        /// <summary>成群的边界来敌提前启动巡防，单个路过的野兽只影响附近工位。</summary>
        internal bool Mobilize => Danger || Phase == State.Watch && Power >= 3;
    }

    /// <summary>只为收到警报的地点保留有限的观测。多人重复报告同一威胁不会增加人数。</summary>
    private sealed class Board
    {
        internal readonly Signal[] Seen = new Signal[32];
        internal int Count, Cursor, Start, Limit;
        /// <summary>按当前信号槽统计实际交战者和本轮承接的目标。</summary>
        internal readonly int[] Cover = new int[32];
        internal PathExposure Threats;
        internal double ProjectedAt;
        internal double Review;
        internal readonly System.Collections.Generic.HashSet<long> Defenders = new();
        internal readonly System.Collections.Generic.List<Actor> Candidates = new();
        internal double Last, Stamp = -1;
        internal View Current;

        internal void Notice(long id, WorldTile tile, float weight, bool inside, float speed, float reach)
        {
            double day = WorldCalendar.Today;
            int i = 0;
            while (i < Count && Seen[i].Id != id) i++;
            if (i == Seen.Length) i = Cursor++ % Seen.Length;
            else if (i == Count) Count++;
            ref var slot = ref Seen[i];
            if (slot.Id == id && slot.Day == day)
            {
                weight = Math.Max(weight, slot.Weight);
                inside |= slot.Inside;
            }
            slot = new Signal { Id = id, Day = day, X = tile.x, Y = tile.y, Weight = weight, Inside = inside, Speed = speed, Reach = reach };
            Last = day;
            Threats = null;
            Stamp = -1;
        }

        /// <summary>警报随日历衰减。保留最后一次已知位置，不追踪视野外的敌人。</summary>
        internal View Read(City city, double day)
        {
            if (Stamp == day) return Current;
            float power = 0, inside = 0;
            Vector2 center = default;
            for (int i = Count - 1; i >= 0; i--)
            {
                var item = Seen[i];
                float weight = item.Weight * Decay(day - item.Day);
                if (weight <= 0) { Seen[i] = Seen[--Count]; continue; }
                power += weight;
                if (item.Inside) inside += weight;
                center += new Vector2(item.X, item.Y) * weight;
            }
            Stamp = day;
            var phase = Rank(power, inside, city.status.warriors_current, day - Last);
            if (phase != Current.Phase) Testing.SimulationLab.Active?.Session.Add("watch." + phase);
            return Current = new View(phase, power, power > 0 ? center / power : default);
        }
    }

    /// <summary>精确接触后留一班反应时间，随后在一月内解除。</summary>
    private static float Decay(double days) => days < 0 ? 0 :
        (float)Math.Clamp((30 - days) / (30 - WorldCalendar.ShiftDays), 0, 1);

    /// <summary>可独立并行判断的数值部分。少量边境动静不关闭全城生产。</summary>
    internal static State Rank(float power, float inside, int guards, double since) =>
        power <= 0 ? since >= 0 && since < 90 ? State.Recover : State.Quiet :
        inside >= Math.Max(4, guards * 2) ? State.Overrun :
        inside >= .5f ? State.Alarm : State.Watch;

    /// <summary>以真实城市数据为键，换图时整体释放，不复用前一城的编号。</summary>
    private static ConditionalWeakTable<CityData, Board> boards = new();
    internal static void Clear()
    {
        ReleaseShelters();
        boards = new();
    }

    internal static View Read(City city)
    {
        if (city?.data == null || !boards.TryGetValue(city.data, out var board)) return default;
        return board.Read(city, WorldCalendar.Today);
    }

    /// <summary>沿用区域刷新，只向所在城和紧邻边界的城市报告。</summary>
    internal static void Observe(Actor actor, WorldTile tile)
    {
        var faction = actor.kingdom;
        if (faction == null || !faction.asset.count_as_danger || actor.isInsideSomething() ||
            faction.isMobs() && WorldLawLibrary.world_law_peaceful_monsters.isEnabled()) return;
        var zone = tile.zone;
        if (zone?.city is { } city)
        {
            if (faction != city.kingdom && city.danger_zones.Contains(zone) && faction.isEnemy(city.kingdom))
                Report(city, actor, tile, true);
            return;
        }
        if (zone?.neighbours_all == null) return;
        foreach (var near in zone.neighbours_all)
            if (near?.city is { } neighbor && neighbor.kingdom != faction && faction.isEnemy(neighbor.kingdom))
                Report(neighbor, actor, tile, false);
    }

    /// <summary>受击消息只在受害人的聚落附近传播。真实战斗判敌和控制权保持不变。</summary>
    internal static void Attacked(Actor attacker, Actor victim)
    {
        var city = victim.city;
        var tile = attacker.current_tile;
        if (city?.data == null || tile == null || victim.current_tile?.zone?.city != city ||
            attacker.kingdom == city.kingdom || attacker.kingdom?.isEnemy(city.kingdom) != true) return;
        Report(city, attacker, tile, true);
    }

    private static void Report(City city, Actor actor, WorldTile tile, bool inside)
    {
        if (city.data == null) return;
        var board = boards.GetValue(city.data, static _ => new Board());
        board.Notice(actor.id, tile, Math.Clamp(actor.getMaxHealth() / 100f, .65f, 4f), inside,
            PopulationRegister.TripEstimate.SpeedOf(actor), Math.Max(1, actor.getAttackRange()));
    }

    /// <summary>只向避险行程提供位置快照。旁观者、普通商路和没有接警的城市仍用共享路网。</summary>
    internal static PathExposure Route(Actor actor) =>
        actor.data != null && MainWorldActorTasks.Instance.Destination(actor, TaskNeed.Safety) != null
            ? Exposure(actor.city) : null;

    private static PathExposure Exposure(City city)
    {
        if (city?.data == null || !boards.TryGetValue(city.data, out var board) || board.Count == 0) return null;
        double day = WorldCalendar.Today;
        if (board.Threats != null && board.ProjectedAt == day) return board.Threats;
        var points = new PathExposure.Source[board.Count];
        for (int i = 0; i < points.Length; i++)
        {
            ref var item = ref board.Seen[i];
            points[i] = new PathExposure.Source(new Vector2(item.X, item.Y),
                item.Weight * Decay(day - item.Day), item.Reach + 2, item.Speed);
        }
        board.ProjectedAt = day;
        return board.Threats = new PathExposure(points);
    }

    /// <summary>有局部安全工位时保留必要劳力，严重失守时只允许低风险的后方接手。</summary>
    internal static int Available(City city, int workers)
    {
        var watch = Read(city);
        if (workers <= 0 || !watch.Danger && !city.isInDanger()) return workers;
        if (city.danger_zones.Count >= city.zones.Count) return 0;
        return workers / (watch.Phase == State.Overrun ? 3 : 2);
    }

    /// <summary>局部危险按真实来源计算，避免多个方向的敌人相互抵消。</summary>
    internal static float Risk(City city, WorldTile tile)
    {
        if (tile == null || tile.isOnFire() || tile.Type.damage_units) return float.PositiveInfinity;
        if (city?.data == null || !boards.TryGetValue(city.data, out var board)) return 0;
        double day = WorldCalendar.Today;
        float risk = 0;
        for (int i = 0; i < board.Count; i++)
        {
            ref var s = ref board.Seen[i];
            int x = s.X - tile.x, y = s.Y - tile.y;
            int distance = x * x + y * y;
            if (distance < 144) risk += s.Weight * Decay(day - s.Day) * 16 / (16 + distance);
        }
        return risk;
    }
}
