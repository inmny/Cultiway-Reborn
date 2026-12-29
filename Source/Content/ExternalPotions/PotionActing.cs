using System;
using ai.behaviours;
using Cultiway.Content.Combat;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class Drinker
{
    /// <summary>临时行动仅属于本次世界，读档后重新找目标。</summary>
    [JsonIgnore] internal PotionActing.Order Duty;
    /// <summary>找不到目标时短暂等待，避免同一人连续扫街。</summary>
    [JsonIgnore] internal double RetryAt;
    /// <summary>最近一次找不到合适工作的原因。</summary>
    [JsonIgnore] internal string Waiting;
}

/// <summary>居民在换工时找本城内可以实际完成的扮演，抵达后重新检查现场。</summary>
internal static class PotionActing
{
    /// <summary>只保存当前目标编号，不保留人物与地块引用。</summary>
    internal sealed class Order(DigestionSource source, int tile, long target, long city, double until)
    {
        /// <summary>准备执行的活动。</summary>
        internal readonly DigestionSource Source = source;
        /// <summary>需要真正走到的格子。</summary>
        internal readonly int Tile = tile;
        /// <summary>目标人物或火场格子编号。</summary>
        internal readonly long Target = target;
        /// <summary>出发时所属城市。</summary>
        internal readonly long City = city;
        /// <summary>超过这个时间就放弃原目标。</summary>
        internal readonly double Until = until;
    }

    /// <summary>日常活动和面板共用同一份分工，战斗能力继续走原有选招。</summary>
    internal static DigestionSource Role(Drinker p) => (p.Path, p.Rank) switch
    {
        (Pathway.Life, 9) or (Pathway.Chaos, 5) => DigestionSource.Farm,
        (Pathway.Life, 8) => DigestionSource.Tea,
        (Pathway.Life, 7 or 3 or 1) => DigestionSource.Skill,
        (Pathway.Beast, 9) => DigestionSource.Theft,
        (Pathway.Beast, 8) => DigestionSource.Antidote,
        (Pathway.Chaos, 9) or (Pathway.Beast, 7 or 6) or (Pathway.Miracle, 7 or 5) => DigestionSource.Show,
        (Pathway.Calamity, 9) => DigestionSource.Fire,
        (Pathway.Miracle, 9) or (Pathway.Life, 6) => DigestionSource.Feed,
        _ => DigestionSource.Patrol
    };

    /// <summary>只限制日常副业，战斗、治疗和本人农活仍可正常进行。</summary>
    internal static string Block(Actor a, Drinker p, int day)
    {
        if (p.Digestion >= 100) return "Done";
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems) return "Disabled";
        if (p.Day == day && p.Actions >= Drinker.DailyLimit) return "Cap";
        if (!PotionWorld.Present(a) || a.isBaby()) return "Away";
        if (a.isStarving()) return "Hungry";
        if (!PotionWorld.AvailableForWork(a)) return "Busy";
        if (a.city?.isAlive() != true || a.current_tile.zone?.city != a.city) return "Outside";
        if (a.isWarrior() || a.city.isInDanger()) return "Guard";
        if (p.DutyDay >= 0 && day - p.DutyDay < (Role(p) == DigestionSource.Patrol ? 3 : 1)) return "Rest";
        return null;
    }

    /// <summary>只读展示当下的副业限制，实际派工在下一次换工时进行。</summary>
    internal static string Status(Actor a, Drinker p)
    {
        if (p.Digestion < 100 && (a.ai?.job == ActorJobs.PotionActing && p.Duty != null && p.Duty.Until >= PotionWorld.Now ||
            a.ai?.job == ActorJobs.PotionHeist && PotionHeist.Plans.TryGetValue(a.id, out var heist) &&
            heist.until >= PotionWorld.Now)) return "Working";
        string blocked = Block(a, p, (int)WorldCalendar.Today);
        if (blocked != null) return blocked;
        if (Role(p) == DigestionSource.Farm && p.Path == Pathway.Chaos) return "Gardener";
        if (p.Waiting != null && p.RetryAt > PotionWorld.Now) return p.Waiting;
        return "Waiting";
    }

    /// <summary>出发点和目标地都要安全，不能渡海或跑到别国工作。</summary>
    private static bool Local(Actor a, WorldTile tile) => PotionSearch.Safe(tile) &&
        tile.zone?.city == a.city && tile.isSameIsland(a.current_tile) && a.current_tile.distanceTo(tile) <= 16;

    /// <summary>观众、病患和野兽均需在场，不干预玩家接管中的目标。</summary>
    private static bool Suitable(Actor a, Actor t, Drinker p, DigestionSource role)
    {
        if (t == a || !PotionWorld.Present(t) || ControllableUnit.isControllingUnit(t) ||
            !Local(a, t.current_tile) || t.hasStatus("sleeping") || t.isFighting()) return false;
        if (role == DigestionSource.Feed)
            return t.isAnimal() && t.isHungry() && !SkillTargetRelationResolver.IsHostile(a, t);
        if (t.city != a.city || !t.asset.civ || SkillTargetRelationResolver.IsHostile(a, t)) return false;
        if (role == DigestionSource.Show) return t.hasEmotions() && t.getHappiness() < t.getMaxHappiness();
        if (role == DigestionSource.Antidote) return t.hasStatus("poisoned");
        return PotionEffects.Valid(a, p.Path.ToString() + p.Rank, new ActiveAbilityTarget(t, t.GetSimPos()));
    }

    /// <summary>保留两份草药，避免药剂师耗尽城内储备。</summary>
    private static string TeaBlock(Actor a)
    {
        if (!PotionFormula.HasWater(a)) return "Water";
        if (new PotionSupply("herbs", 1).Available(a) < 3) return "Herbs";
        return a.city.hasSpaceForResourceInStockpile(ResourceLibrary.tea) ? null : "Storage";
    }

    /// <summary>先核对换工条件，再按本阶职责找一次附近的实际目标。</summary>
    internal static bool Select(Actor a)
    {
        var p = PotionWorld.Get(a);
        if (p == null || p.Digestion >= 100 || p.RetryAt > PotionWorld.Now ||
            Block(a, p, (int)WorldCalendar.Today) != null || !Local(a, a.current_tile)) return false;
        var role = Role(p);
        if (role == DigestionSource.Theft || role == DigestionSource.Farm && p.Path == Pathway.Chaos) return false;
        p.RetryAt = PotionWorld.Now + 6;
        p.Duty = null;
        p.Waiting = "Missing" + role;
        bool Plan(DigestionSource action, WorldTile tile, long target = 0)
        {
            p.Duty = new Order(action, tile.tile_id, target, a.city.id, PotionWorld.Now + 30);
            p.Waiting = null;
            return true;
        }

        if (role == DigestionSource.Patrol)
        {
            // 只巡查本城实际边缘，不能原地重复交差。每次最多抽查八个区块。
            var zones = a.city.zones;
            if (zones.Count == 0) return false;
            int start = Randy.randomInt(0, zones.Count);
            for (int i = 0; i < Math.Min(8, zones.Count); i++)
            {
                var tile = zones[(start + i) % zones.Count].centerTile;
                if (Local(a, tile) && a.current_tile.distanceTo(tile) >= 5 && Border(tile))
                    return Plan(role, tile);
            }
            return false;
        }
        if (role == DigestionSource.Farm)
        {
            if (!CanCast(p)) return false;
            int count = 0;
            foreach (var crop in a.city.calculated_crops)
            {
                if (++count > 32) break;
                if (Local(a, crop) && PotionEffects.CanGrow(a, crop)) return Plan(role, crop);
            }
            return false;
        }
        if (role == DigestionSource.Fire)
        {
            foreach (var tile in a.current_tile.getTilesAround(4))
                if (tile != null && tile.zone?.city == a.city && tile.isOnFire())
                    foreach (var near in tile.neighbours)
                        if (Local(a, near)) return Plan(role, near, tile.tile_id);
            return false;
        }
        if (role == DigestionSource.Feed && a.inventory.getResource("berries") < 1)
        {
            p.Waiting = "Berries";
            return false;
        }
        bool available = role != DigestionSource.Skill && role != DigestionSource.Tea || CanCast(p);
        if (!available && role == DigestionSource.Skill) return false;
        int budget = 96;
        foreach (var t in CombatTargeting.CandidateChunks(a.current_position, 16))
        {
            if (!available || --budget < 0) break;
            if (Suitable(a, t, p, role))
                return Plan(role == DigestionSource.Tea ? DigestionSource.Skill : role, t.current_tile, t.id);
        }
        if (role != DigestionSource.Tea) return false;
        string reason = TeaBlock(a);
        if (reason == null) return Plan(role, a.current_tile);
        if (available) p.Waiting = reason;
        return false;
    }

    /// <summary>出发前避免在技能无法施放时白跑一趟。</summary>
    private static bool CanCast(Drinker p)
    {
        p.Ready.TryGetValue(p.Rank, out double ready);
        if (Math.Max(ready, p.Next) > PotionWorld.Now) { p.Waiting = "Cooldown"; return false; }
        if (p.Balance(PotionWorld.Now) < PotionAbilities.Cost(p, p.Rank)) { p.Waiting = "Spirit"; return false; }
        return true;
    }

    /// <summary>有邻接的非本城区块才算边境。</summary>
    private static bool Border(WorldTile tile) =>
        tile.zone.neighbours != null && Array.Exists(tile.zone.neighbours, zone => zone != null && zone.city != tile.zone.city);

    /// <summary>重新检查实际效果。催生和救治使用已有施法流程，由技能本身结算一次。</summary>
    private static bool Complete(Actor a, Drinker p, Order order, WorldTile tile)
    {
        switch (order.Source)
        {
            case DigestionSource.Patrol:
                return Border(tile);
            case DigestionSource.Tea:
                if (TeaBlock(a) != null) return false;
                int before = a.city.getResourcesAmount("tea");
                a.city.addResourcesToRandomStockpile("tea");
                if (a.city.getResourcesAmount("tea") <= before) return false;
                new PotionSupply("herbs", 1).Spend(a);
                return true;
            case DigestionSource.Fire:
                var fire = World.world.tiles_list[(int)order.Target];
                if (!fire.isOnFire() || fire.zone?.city != a.city || a.current_tile.distanceTo(fire) > 1.5f) return false;
                fire.stopFire();
                return !fire.isOnFire();
            case DigestionSource.Farm:
                return PotionAbilities.WorkAt(a, p, new ActiveAbilityTarget(null, new Vector3(tile.x, tile.y)));
        }

        var other = World.world.units.get(order.Target);
        if (!Suitable(a, other, p, order.Source) || a.current_tile.distanceTo(other.current_tile) > 3) return false;
        switch (order.Source)
        {
            case DigestionSource.Skill:
                return PotionAbilities.WorkAt(a, p, new ActiveAbilityTarget(other, other.GetSimPos()));
            case DigestionSource.Show:
                int initial = other.getHappiness();
                other.changeHappiness("just_laughed");
                if (other.getHappiness() <= initial) return false;
                EffectsLibrary.spawnAtTile("fx_hearts", other.current_tile, .7f);
                return true;
            case DigestionSource.Antidote:
                other.finishStatusEffect("poisoned");
                return !other.hasStatus("poisoned");
            case DigestionSource.Feed:
                if (a.inventory.getResource("berries") < 1) return false;
                int food = other.getNutrition();
                a.takeFromInventory("berries", 1);
                other.consumeFoodResource(ResourceLibrary.berries);
                return other.getNutrition() > food;
            default:
                return false;
        }
    }

    /// <summary>接单和到达各检查一次，任务失效时交还原版工作调度。</summary>
    internal sealed class Step(bool arrived) : BehaviourActionActor
    {
        /// <inheritdoc/>
        public override BehResult execute(Actor a)
        {
            var p = PotionWorld.Get(a);
            var order = p?.Duty;
            if (order == null) return BehResult.Stop;
            if (arrived) p.Duty = null;
            int day = (int)WorldCalendar.Today;
            if (order.Until < PotionWorld.Now || Block(a, p, day) != null || a.city.id != order.City) return BehResult.Stop;
            var tile = World.world.tiles_list[order.Tile];
            if (!Local(a, tile)) return BehResult.Stop;
            if (!arrived)
            {
                a.beh_tile_target = tile;
                return BehResult.Continue;
            }
            if (a.current_tile != tile || !Complete(a, p, order, tile))
            {
                p.Waiting = "Changed";
                return BehResult.Stop;
            }
            p.DutyDay = day;
            if (order.Source != DigestionSource.Skill && order.Source != DigestionSource.Farm)
                PotionWorld.Performed(a, p, p.Rank, day, order.Source);
            return BehResult.Continue;
        }
    }
}
