using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

/// <summary>原版目标照常接触；其余居民在实际经过的街区分批避险、受伤和恢复。</summary>
internal static partial class PopulationRegister
{
    /// <summary>合并同一逻辑步的火场蔓延，统一取一次居民分布。</summary>
    private static readonly HashSet<WorldTile> fires = new();
    internal static void WarnFire(WorldTile tile)
    {
        if (WorldInfluence.Allows(WorldImpact.Collateral | WorldImpact.Cities) &&
            tile.zone?.city is { } city && Count(city) > 0) fires.Add(tile);
    }

    /// <summary>持续地面只在既有地面节拍结算，沿雷路的有效片、墙面裁剪和实际来源检查。</summary>
    internal static void Ground(WorldSpellCast world, GroundCoverageV4.Field field, GroundSurfaceStyle style, int beat)
    {
        if (world.Local != null || world.Order.WorldScope != null || world.Caster == null ||
            style == GroundSurfaceStyle.Lightning && !GroundCadenceV4.InBudget(beat)) return;
        bool restore = style == GroundSurfaceStyle.Spring;
        if (!restore && !WorldInfluence.Allows(WorldImpact.Collateral | WorldImpact.Cities)) return;
        Incident impact = null;
        foreach (var site in field.Active)
        {
            var tile = World.world.GetTile(site.Cell.x, site.Cell.y);
            if (tile?.zone?.city == null || !world.Allows(tile) || Count(tile.zone.city) == 0) continue;
            if (style == GroundSurfaceStyle.Lightning && field.SectionAt(site.Point) != GroundCadenceV4.Section(beat)) continue;
            float amount = style switch
            {
                GroundSurfaceStyle.Spring => 3.5f,
                GroundSurfaceStyle.Ember => 5f,
                GroundSurfaceStyle.Poison => 3f,
                GroundSurfaceStyle.Lightning => (beat < GroundCadenceV4.BeatsPerSweep ? 3f : 2f) +
                    (WetSurface.Contains(World.world, tile) ? 1 : 0),
                _ => 0
            };
            impact ??= new Incident(world.Caster, restore, style: style);
            impact.Touch(tile, amount * world.EffectScale);
        }
        impact?.Commit();
    }

    /// <summary>每轮只查看登记过中毒的城，漏过多个时间点时逐笔扣到当前时间。</summary>
    private static readonly HashSet<City> afflicted = new();
    private static void SettlePoison(double now)
    {
        if (afflicted.Count == 0) return;
        foreach (var city in new List<City>(afflicted))
        {
            if (city == null || !city.isAlive()) { afflicted.Remove(city); continue; }
            var book = Local(city);
            bool ticking = false, changed = false;
            foreach (var row in book.Residents)
            {
                while (row.PoisonTicks > 0 && row.PoisonDue <= now && row.People > 0)
                {
                    row.PoisonTicks--;
                    row.PoisonDue++;
                    Injure(book, row, row.PoisonDamage);
                    changed = true;
                }
                ticking |= row.People > 0 && row.PoisonTicks > 0;
            }
            if (changed) Store(city, book);
            if (!ticking) afflicted.Remove(city);
        }
    }

    private static void SettleFires()
    {
        if (fires.Count == 0) return;
        if (!WorldInfluence.Allows(WorldImpact.Collateral | WorldImpact.Cities))
        {
            fires.Clear();
            return;
        }
        var incident = new Incident(null, false, true);
        foreach (var tile in fires)
            if (tile.isOnFire())
            {
                // 先结算刚起火时原地的人，再让下一次人流避开失火地块。
                incident.Touch(tile, 1.35f);
                if (tile.zone?.city is { } city && streets.TryGetValue(city.data, out var district))
                    district.Until = Math.Min(district.Until, World.world.getCurWorldTime() + 1);
            }
        fires.Clear();
        incident.Commit();
    }

    /// <summary>同一次作用先冻结暴露量，再统一交割，避免前一个地块的损失改变后一个地块。</summary>
    internal sealed class Incident(Actor source, bool healing, bool natural = false, GroundSurfaceStyle? style = null, bool fire = false)
    {
        /// <summary>同户同强度才可一起结算。可见者和街区份额各占自己的额度。</summary>
        private sealed class Exposure
        {
            internal readonly List<Members> Targets = new();
            internal readonly List<Walk> People = new();
        }
        private readonly Dictionary<City, Dictionary<(Cohort Row, int Harm, bool Active, int Tile), Exposure>> exposed = new();
        private readonly HashSet<WorldTile> visited = new();
        private readonly double time = World.world.getCurWorldTime();

        /// <summary>只处理当前有效地格。建筑内部的居民留在掩体内，单条路线不超过实际登记。</summary>
        internal void Touch(WorldTile tile, float power)
        {
            var city = tile.zone?.city;
            if (city == null || !city.isAlive() || Count(city) == 0 || power <= 0 && style is not (GroundSurfaceStyle.Mud or GroundSurfaceStyle.Frost)) return;
            bool hostile = source?.kingdom?.isEnemy(city.kingdom) == true;
            if (!natural && (healing ? hostile : !hostile && !WorldInfluence.Allows(WorldImpact.Allies))) return;
            if (natural && !healing) alarm[city.id] = time + 8;
            var district = Locate(city, time);
            if (!visited.Add(tile)) return;
            if (district.At.TryGetValue(tile.tile_id, out var routes))
                foreach (var walk in routes)
                    if (!walk.Inside) Add(walk.Row, new Members(walk.Id, 1), walk);
            if (district.Background.TryGetValue(tile.tile_id, out var block) && !block.Inside)
                foreach (var (row, range) in block.Families) Add(row, range, null);

            void Add(Cohort row, Members range, Walk walk)
            {
                if (row.People <= 0 || healing && row.Wounds == 0) return;
                if (!exposed.TryGetValue(city, out var groups)) exposed.Add(city, groups = new());
                int harm = Mathf.Clamp(Mathf.RoundToInt(style.HasValue ? power : power * 35f), 1, 120);
                // 只有即时伤害需要区分死亡地点，治疗与状态仍原样合批。
                bool direct = !healing && style is not (GroundSurfaceStyle.Mud or GroundSurfaceStyle.Frost or GroundSurfaceStyle.Poison);
                var key = (row, harm, walk != null, direct ? tile.tile_id : -1);
                if (!groups.TryGetValue(key, out var hit)) groups.Add(key, hit = new());
                hit.Targets.Add(range);
                if (walk != null) hit.People.Add(walk);
            }
        }

        /// <summary>更新伤员名册；同批幸存者保留家庭、饥饿、修行与累计伤势。</summary>
        internal void Commit()
        {
            foreach (var pair in exposed)
            {
                var city = pair.Key;
                var book = Local(city);
                if (!healing) alarm[city.id] = time + 8;
                foreach (var entry in pair.Value)
                {
                    var (row, harm, _, tile) = entry.Key;
                    if (row.People == 0) continue;
                    var targets = entry.Value.Targets;
                    targets.Sort((a, b) => a.First.CompareTo(b.First));
                    // 同一批次里的其他作用可能已拆走一个区间，不能只按相同人数认领整户。
                    var injured = row.Extract(targets);
                    book.Residents.Add(injured);

                    switch (style)
                    {
                        case GroundSurfaceStyle.Mud:
                        case GroundSurfaceStyle.Frost:
                            injured.SlowedUntil = Math.Max(injured.SlowedUntil, time + 1.3);
                            break;
                        case GroundSurfaceStyle.Poison:
                            if (injured.PoisonTicks != 0) break;
                            injured.PoisonTicks = 3;
                            injured.PoisonDue = time + 1;
                            injured.PoisonDamage = harm;
                            afflicted.Add(city);
                            break;
                        default:
                            if (healing) injured.Wounds = Math.Max(0, injured.Wounds - harm);
                            else Injure(book, injured, harm, tile);
                            break;
                    }

                    foreach (var walk in entry.Value.People)
                    {
                        walk.Row = injured;
                        if (healing) walk.HealUntil = time + .65;
                        else if (style is GroundSurfaceStyle.Frost or GroundSurfaceStyle.Mud) walk.SlowUntil = injured.SlowedUntil;
                        else if (style == GroundSurfaceStyle.Poison) walk.PoisonUntil = injured.PoisonDue + injured.PoisonTicks - 1;
                        else
                        {
                            bool died = !injured.Contains(walk.Id);
                            Respond(walk, time, fire || natural || style == GroundSurfaceStyle.Ember, died);
                            if (died && streets.TryGetValue(city.data, out var district))
                            {
                                walk.Retired = true;
                                district.Routes.Remove(walk);

                            }
                        }
                    }
                }
                Store(city, book);
            }
            exposed.Clear();
        }
    }

    /// <summary>以群体健康分布分出重伤死亡者，损失只计算一次，幸存者保留累计伤势。</summary>
    private static void Injure(Census book, Cohort injured, int harm, int tile = -1)
    {
        if (injured.Wounds < 40 && injured.Wounds + harm >= 40)
            RecordInjury(injured, injured.Wounds + harm, World.world.getCurWorldTime());
        injured.Wounds += harm;
        if (injured.Wounds < 40) return;
        int lethality = Math.Min(100, injured.Wounds);
        long risk = (long)(lethality - 40) * (lethality - 40);
        int deaths = injured.ApplyRisk(risk / 3600d, book.Month, 100 + injured.Wounds * 2L, AttackType.Other);
        if (deaths == 0) return;
        if (tile >= 0) Remains.Deposit(tile, deaths);
        book.Fallen += deaths;
        RecordDeaths(deaths);
        Testing.SimulationLab.Active?.Session.Add("population.fallen", deaths);
    }

    /// <summary>进入交战前沿的居民获得具体身体，走正式碰撞、受击、控制、掉落与接续。</summary>
    internal static void Encounter(Actor caster, Vector2 aim)
    {
        var city = World.world.GetTile(Mathf.FloorToInt(aim.x), Mathf.FloorToInt(aim.y))?.zone?.city;
        if (city == null || !city.isAlive() || Count(city) == 0 || caster?.kingdom?.isEnemy(city.kingdom) != true) return;
        double now = World.world.getCurWorldTime();
        var district = Locate(city, now);
        if (now < district.NextCall || city.units.Count >= ActiveQuota(city) + 24) return;
        Walk nearest = null;
        float distance = 6.25f;
        foreach (var walk in district.Routes)
        {
            float d = (walk.Position - aim).sqrMagnitude;
            if (walk.Inside || walk.Row.People == 0 || d >= distance) continue;
            nearest = walk;
            distance = d;
        }
        if (nearest == null) return;
        district.NextCall = now + .4;
        Reveal(city, nearest, nearest.Row, Activation.Combat);
    }

    /// <summary>仅在正式征召已许可且缺少候选人时补员，沿用原军队选拔、军费和军籍。</summary>
    internal static Actor Levy(City city)
    {
        var book = Local(city);
        if (book.Adults <= 0 || city.units.Count >= ActiveQuota(city) + 24) return null;
        int year = WorldCalendar.Year(World.world.getCurWorldTime());
        var row = book.Residents.Find(r => r.People > 0 && r.Wounds == 0 && r.Shortfall == 0 &&
            r.Wakan == 0 && year - r.Year >= r.Adult && year - r.Year < r.Lifespan * .8f);
        if (row == null) return null;
        var actor = Admit(city, book, row, city.getTile(), Activation.Combat);
        if (actor != null) book.Conscripted++;
        return actor;
    }
}
