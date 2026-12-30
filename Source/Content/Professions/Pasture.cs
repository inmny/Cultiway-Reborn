using System;
using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Railways;
using Cultiway.Content.VillageMilitary;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>村庄轮转时只查询场地周围的实体，不再复制一份马匹库存。登记的原主、子代和预订人随人物保存。</summary>
internal static partial class Pasture
{
    private const string Home = "cw.pasture.home", Claim = "cw.pasture.receiver", Until = "cw.pasture.until";
    private const string Month = "cw.pasture.month", Raised = "cw.pasture.raised";

    /// <summary>建筑只占自己的陆地，保护道路、房屋和农田。</summary>
    internal static bool Site(City city, WorldTile tile)
    {
        if (city == null || tile == null) return false;
        for (int y = 0; y < 5; y++)
            for (int x = -5; x < 5; x++)
            {
                var part = World.world.GetTile(tile.x + x, tile.y + y);
                if (!RailTrackRoutePlanner.IsSafeGround(part) || part.zone?.city != city ||
                    part.building != null && !part.building.asset.flora || part.Type.road ||
                    !RailTrackRoutePlanner.IsBuildableSurface(part.top_type)) return false;
            }
        return true;
    }

    /// <summary>可饮用水由当地井或地表提供。离开聚落的访客不能借用停放地。</summary>
    internal static bool Water(City city, WorldTile tile)
    {
        if (city.buildings.Any(b => b.isNormal() && b.asset.type == "type_well")) return true;
        for (int y = -6; y < 10; y++)
            for (int x = -9; x <= 9; x++)
            {
                var point = World.world.GetTile(tile.x + x, tile.y + y);
                if (point != null && point.Type.liquid && !point.Type.lava && !point.Type.damage_units) return true;
            }
        return false;
    }

    /// <summary>城仓供料与新建筑一次交接，失败不破坏已有建筑。</summary>
    internal static Building Build(City city, WorldTile site)
    {
        var asset = Buildings.Pasture;
        if (!Site(city, site) || !Water(city, site) || city.buildings.Any(b => b.asset == asset) ||
            SettlementStock.Available(city, "wood") < 12 || SettlementStock.Available(city, "stone") < 4) return null;
        var building = World.world.buildings.addBuilding(asset.id, site);
        if (building == null) return null;
        SettlementStock.Build(city, 12, 4);
        return building;
    }

    private static bool Local(Actor actor) => actor?.data != null && actor.isAlive() && !actor.isInsideSomething() &&
        !actor.has_attack_target && !actor.under_forces && !actor.isInMagnet() &&
        !ModClass.I.SubWorldManager.IsAway(actor) && !ControllableUnit.isControllingUnit(actor);

    private static bool Near(Building barn, Actor a) => Local(a) &&
        (a.current_position - (Vector2)barn.current_tile.posV).sqrMagnitude <= 144;

    /// <summary>未被领取、未签约且与当地相容的动物才可入栏。原场消失后释放归属。</summary>
    internal static bool Admit(Building barn, Actor animal)
    {
        if (barn == null || barn.asset != Buildings.Pasture || !barn.isNormal() || !Near(barn, animal) ||
            animal.isSapient() || animal.asset.is_humanoid || animal.asset.is_boat || animal.city != null ||
            animal.subspecies == null || SpiritBond.Bound(animal) || RidingSystem.Carrying(animal.id) ||
            barn.current_tile.zone?.city is not { } city || city.kingdom.isEnemy(animal.kingdom)) return false;
        animal.data.get(Home, out long previous, 0L);
        if (previous > 0 && previous != barn.id && World.world.buildings.get(previous)?.isNormal() == true) return false;
        if (!animal.current_tile.isSameIsland(barn.current_tile)) return false;
        int index = Slot(barn, animal);
        if (index < 0) return false;
        if (previous != barn.id || Occupant(barn, index) != animal) Lodge(barn, animal, index);
        return true;
    }

    private static bool Resident(Building barn, Actor a)
    {
        if (a?.data == null || !a.isAlive() || SpiritBond.Bound(a)) return false;
        a.data.get(Home, out long building, 0L);
        return building == barn.id;
    }

    /// <summary>每轮使用一份城仓饲料，食草兽可用收割的小麦。缺料时不推进选育和训练。</summary>
    private static bool Feed(City city, Actor animal)
    {
        var food = city.getFoodItem(animal.subspecies);
        if (food == null || SettlementStock.Available(city, food.id) < 1) food = animal.isHerbivore() || animal.subspecies.getAllowedFoodByDiet().Contains(ResourceLibrary.wheat.id) ? ResourceLibrary.wheat : null;
        if (food == null || SettlementStock.Withdraw(city, food.id, 1) != 1) return false;
        animal.consumeFoodResource(food);
        return true;
    }

    /// <summary>体能、承托尺寸与已完成训练只影响挑选，不直接写入后代。</summary>
    internal static float Score(Actor a) => a.getHealthRatio() * (1 + a.getMaxStamina() * .002f) +
        a.stats["size"] * .35f + RidingPractice.Count(a) * .02f - a.data.births * .12f;

    private static bool Mature(Actor a) => a.isAdult() && !a.isBaby() && a.getHealthRatio() >= .65f &&
        !CombatControl.Incapacitated(a) && !a.hasStatus("pregnant");

    internal static bool Parent(Actor a) => Mature(a) && a.canBreed() && BabyHelper.canMakeBabies(a) &&
        !BabyHelper.isMetaLimitsReached(a) && Reserved(a) == 0;

    /// <summary>牧场和修士照管的生灵遵守同一种属、婚配、血缘和距离条件。</summary>
    /// <param name="a">第一亲本。</param>
    /// <param name="b">第二亲本。</param>
    internal static bool Pair(Actor a,Actor b) => a != b && a.isSameSpecies(b) && !a.isRelatedTo(b) &&
        a.subspecies.needs_mate && a.subspecies.isPartnerSuitableForReproduction(a,b) &&
        (!a.hasLover() || a.lover == b) && (!b.hasLover() || b.lover == a) &&
        (a.current_position-b.current_position).sqrMagnitude <= 36;

    /// <summary>出生与妖兽遗传只经过原有入口一次。</summary>
    /// <param name="a">第一亲本。</param>
    /// <param name="b">第二亲本。</param>
    /// <param name="tile">出生地块。</param>
    internal static Actor Newborn(Actor a,Actor b,WorldTile tile)
    {
        a.birthEvent();
        b.birthEvent();
        BabyHelper.babyMakingStart(a);
        BabyHelper.babyMakingStart(b);
        var child = BabyMaker.makeBaby(a,b,pTile:tile,pAddToFamily:true);
        if (child == null) return null;
        child.justBorn();
        a.subspecies.counterReproduction();
        return child;
    }

    /// <summary>同一轮按真实双亲选一对。原版返回的新生儿只进入一次原有妖兽遗传入口。</summary>
    internal static Actor Breed(Building barn, Actor hand)
    {
        if (barn?.asset != Buildings.Pasture || !barn.isNormal() || !Near(barn, hand) ||
            barn.current_tile.zone?.city is not { } city || hand.city != city || !hand.isAdult() ||
            !hand.hasEnoughStamina(2) || !Water(city, barn.current_tile)) return null;
        var herd = Herd(barn);
        if (herd.Count >= Capacity) return null;
        int index = Slot(barn, null);
        if (index < 0) return null;
        var parents = herd.Where(a => Inside(barn, a) && Near(barn, a) && Parent(a)).OrderByDescending(Score).ToArray();
        foreach (var a in parents)
            foreach (var b in parents)
            {
                if (!Pair(a,b)) continue;
                if (!Feed(city, a)) return null;
                hand.spendStamina(2);
                var child = Newborn(a,b,Place(barn,index));
                if (child == null) return null;
                // 原版出生会把幼体向邻格抛出。保留原地落下的动作，避免出生时越过围栏。
                if (child.under_forces) child.velocity = new Vector3(0, 0, child.velocity.z);
                Lodge(barn, child, index);

                return child;
            }
        return null;
    }

    /// <summary>幼体养护不授予战技。成年后使用原有的行程训练和体力结算。</summary>
    internal static bool Tend(Building barn, Actor hand, Actor animal)
    {
        if (barn?.asset != Buildings.Pasture || !barn.isNormal() || !Near(barn, hand) || !Near(barn, animal) ||
            !Resident(barn, animal) || !Inside(barn, animal) || barn.current_tile.zone?.city is not { } city || city != hand.city ||
            !hand.isAdult() || !hand.hasEnoughStamina(2) || !Water(city, barn.current_tile)) return false;
        animal.data.get(Raised, out float last, -100f);
        double now = World.world.getCurWorldTime();
        if (now - last < 5 || !Feed(city, animal)) return false;
        animal.data.set(Raised, (float)now);
        if (!Mature(animal) || !RidingPractice.Learn(hand, animal, false)) hand.spendStamina(2);
        return true;
    }

    /// <summary>仅真实在役的同城队员可领用。出发和到达均复核，逾期自动让出。</summary>
    internal static long Reserved(Actor animal)
    {
        animal.data.get(Until, out float through, 0);
        if (through <= World.world.getCurWorldTime()) return 0;
        animal.data.get(Claim, out long id, 0L);
        return id;
    }

    /// <summary>第一步留下限时预订，实际到场后才从牧场移交给骑手。</summary>
    internal static bool Dispatch(Building barn, Actor rider, Actor animal)
    {
        if (barn?.asset != Buildings.Pasture || !barn.isNormal() || !Near(barn, rider) || !Near(barn, animal) ||
            !Resident(barn, animal) || !Mature(animal) || !rider.isAdult() || SpiritBond.Bound(rider) ||
            RidingPractice.Count(animal) == 0 || !rider.hasArmy() || rider.city == null ||
            rider.city != barn.current_tile.zone?.city || !rider.isOnSameIsland(animal) ||
            !BackSupport.Fit(rider, animal, out _) || RidingSystem.Fit(rider.GetExtend()) <= 0) return false;
        long reserved = Reserved(animal);
        if (reserved != 0 && reserved != rider.id) return false;
        if (reserved == 0)
        {
            animal.data.set(Claim, rider.id);
            float due = (float)World.world.getCurWorldTime() + 12;
            animal.data.set(Until, due);
            rider.city.data.set("cw.pasture.pending", due);
            Core.Pathfinding.PathFinder.Instance.Cancel(animal);
            animal.stopMovement();
            return false;
        }
        if (Inside(barn, animal) || animal.current_tile == barn.current_tile || (animal.current_position - rider.current_position).sqrMagnitude > 4 || !SpiritBond.TryBind(rider, animal)) return false;
        Leave(animal);
        return true;
    }

    /// <summary>沿用聚落分帧调度。每城每月一次较重工作，交接只检查已经派出的真实个体。</summary>
    internal static void Visit(City city, VillageMilitaryData state)
    {
        if (city.units.Count < 2) return;
        long month = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        city.data.get(Month, out long last, -1L);
        city.data.get("cw.pasture.pending", out float next, 0f);
        if (month == last && next <= World.world.getCurWorldTime()) return;
        var barn = city.buildings.FirstOrDefault(b => b.asset == Buildings.Pasture && b.isNormal());
        if (barn != null && next > World.world.getCurWorldTime())
        {
            foreach (var animal in Herd(barn))
                if (Reserved(animal) is > 0 and var buyer) Dispatch(barn, World.world.units.get(buyer), animal);
        }
        if (month == last) return;
        city.data.set(Month, month);
        if (barn == null)
        {
            if (city.army == null || state.Squads.Count == 0 || SettlementStock.Available(city, "wood") < 12 ||
                SettlementStock.Available(city, "stone") < 4) return;
            var zones = new List<TileZone>();
            CityBehBuild.fillPossibleZones(Buildings.Pasture, city, zones);
            foreach (var tile in zones.Take(6).SelectMany(z => z.tiles).Take(256))
                if (Site(city, tile) && CityBehBuild.isGoodTileForBuilding(tile, Buildings.Pasture, city) &&
                    Build(city, tile) != null) return;
            return;
        }
        var hands = city.units.Take(64).Where(a => Near(barn, a) && a.isAdult()).ToArray();
        if (hands.Length == 0) return;
        foreach (var a in CombatTargeting.CandidateChunks(barn.current_tile.posV, 10).Take(64))
            if (!a.isSapient() && !Resident(barn, a) && Admit(barn, a)) break;
        var herd = Herd(barn);
        if (herd.Count == 0) return;
        Tend(barn, hands[0], herd[(int)(month % herd.Count)]);
        if (month % 3 == 0) Breed(barn, hands[0]);
        foreach (var rider in hands.Where(a => a.hasArmy() && !SpiritBond.Bound(a)))
            foreach (var a in herd.OrderByDescending(Score))
            {
                Dispatch(barn, rider, a);
                if (Reserved(a) == rider.id) return;
            }
    }
}
