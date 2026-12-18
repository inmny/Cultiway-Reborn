using System;
using System.Collections.Generic;
using Cultiway.Content.Railways;
using Cultiway.Core.Combat.Tactical;

namespace Cultiway.Content.VillageMilitary;

public static partial class VillageMilitaryActivities
{
    /// <summary>每支出征军队共用一个清塔目标。军令目的地仍是原来的占领区。</summary>
    internal sealed class TowerParty
    {
        /// <summary>本次进攻的城市。</summary>
        internal City City;
        /// <summary>当前集中处理的箭塔。</summary>
        internal Building Tower;
        /// <summary>塔旁可走到的地面，墙上的塔本身不能作为落脚点。</summary>
        internal WorldTile Approach;
        /// <summary>已经进城并分派到塔旁的士兵。</summary>
        internal readonly HashSet<long> Members = new();
        /// <summary>暂时绕过走不到的塔，避免反复在两座塔之间切换。</summary>
        internal readonly Dictionary<long, double> RetryAt = new();
        /// <summary>上次接近目标或塔受损后允许继续尝试的期限。</summary>
        internal double Deadline;
        /// <summary>记录最近距离的平方和最低塔生命值。</summary>
        internal int Distance, Health;
    }

    /// <summary>先检查是否进城，再选择一座有落脚点的塔，最后只分出部分兵力。</summary>
    /// <param name="home">军队出发的村庄。</param>
    /// <param name="data">军队的当前编制。</param>
    internal static void UpdateTowerParty(City home, VillageMilitaryData data)
    {
        var city = home.target_attack_zone?.city;
        if (home.army == null || city?.kingdom == null || home.kingdom?.isEnemy(city.kingdom) != true ||
            !IsAttackOrder(home) || data.AttackAssemblyId > 0 ||
            city.getBuildingListOfType("type_watch_tower") is not { Count: > 0 } towers)
        {
            data.TowerParty = null;
            return;
        }

        double now = World.world.getCurWorldTime();
        var available = new List<Actor>();
        foreach (var actor in home.army.units)
            if (CanClearTower(actor, home, city, data, now)) available.Add(actor);
        if (available.Count == 0) { data.TowerParty = null; return; }
        if (available.Count > 1) available.Remove(home.army.getCaptain());

        if (data.TowerParty?.City != city) data.TowerParty = new TowerParty { City = city };
        var party = data.TowerParty;
        party.Members.Clear();
        var scout = available[0];
        if (!StandingTower(party.Tower, city) || !OpenApproach(party.Approach, scout.current_tile))
            party.Tower = null;
        if (party.Tower != null && now >= party.Deadline)
        {
            party.RetryAt[party.Tower.getID()] = now + 15;
            party.Tower = null;
        }
        if (party.Tower == null)
        {
            int best = int.MaxValue;
            foreach (var tower in towers)
            {
                if (!StandingTower(tower, city) ||
                    party.RetryAt.TryGetValue(tower.getID(), out double retry) && now < retry) continue;
                int distance = Toolbox.SquaredDistTile(scout.current_tile, tower.current_tile);
                if (distance >= best || FindApproach(tower.current_tile, scout.current_tile) is not { } approach) continue;
                party.Tower = tower;
                party.Approach = approach;
                best = distance;
            }
            if (party.Tower == null) return;
            party.Distance = party.Health = int.MaxValue;
            party.Deadline = now + 12;
        }

        // 先派离塔最近的人，距离相同时按编号确定顺序，避免频繁换人。
        int limit = Math.Min(8, (available.Count + 1) / 2);
        available.RemoveAll(a => !a.current_tile.isSameIsland(party.Approach) ||
            a.shouldIgnoreTarget(party.Tower) || !CombatWorldService.CanDamageTarget(a, party.Tower));
        if (available.Count == 0) return;
        int Distance(Actor a) => Toolbox.SquaredDistTile(a.current_tile, party.Approach);
        available.Sort((a, b) =>
        {
            int order = Distance(a).CompareTo(Distance(b));
            return order != 0 ? order : a.id.CompareTo(b.id);
        });
        for (int i = 0; i < limit && i < available.Count; i++) party.Members.Add(available[i].id);
        int closest = Distance(available[0]);
        int health = party.Tower.getHealth();
        if (closest < party.Distance || health < party.Health) party.Deadline = now + 12;
        party.Distance = Math.Min(party.Distance, closest);
        party.Health = Math.Min(party.Health, health);
    }

    /// <summary>移动和战斗共用一份名单。城池易主、撤退或玩家接管后立即停用。</summary>
    /// <param name="actor">正在查询任务的成员。</param>
    internal static Building TowerTarget(Actor actor)
    {
        var home = actor.city;
        if (home == null || actor.army == null) return null;
        var data = VillageMilitaryService.FindCachedState(home.id);
        if (data?.TowerParty is not { } party || data.AttackAssemblyId > 0 || !party.Members.Contains(actor.id) ||
            home.target_attack_zone?.city != party.City || !IsAttackOrder(home) ||
            party.City.kingdom == null || home.kingdom?.isEnemy(party.City.kingdom) != true || !StandingTower(party.Tower, party.City) ||
            !CanClearTower(actor, home, party.City, data, World.world.getCurWorldTime()) ||
            !OpenApproach(party.Approach, actor.current_tile) || actor.shouldIgnoreTarget(party.Tower)) return null;
        return party.Tower;
    }

    /// <summary>只分派进入目标城市的自动作战士兵，保留玩家命令和遭遇阵位。</summary>
    /// <param name="actor">候选士兵。</param>
    /// <param name="home">出发村庄。</param>
    /// <param name="city">占领目标。</param>
    /// <param name="data">当前编制。</param>
    /// <param name="now">当前模拟时刻。</param>
    private static bool CanClearTower(Actor actor, City home, City city, VillageMilitaryData data, double now) =>
        actor?.current_tile?.zone?.city == city && actor.kingdom == home.kingdom && actor.asset.can_attack_buildings &&
        (!data.Memberships.TryGetValue(actor.id, out var squad) ||
         !squad.Battle.Manual && !squad.Battle.Routed && squad.Battle.Contact?.Active(home, now) != true) &&
        Eligible(actor, home, true, actor.current_tile);

    /// <summary>只处理仍属该城、已完工且未销毁的箭塔。</summary>
    /// <param name="tower">候选建筑。</param>
    /// <param name="city">正在占领的敌城。</param>
    private static bool StandingTower(Building tower, City city) =>
        tower?.current_tile != null && tower.city == city && tower.kingdom == city.kingdom &&
        tower.asset?.type == "type_watch_tower" && tower.isAlive() && !tower.isOnRemove() && !tower.isUnderConstruction();

    /// <summary>从塔周围向外查找，优先选择士兵所在一侧的空地。</summary>
    /// <param name="tower">箭塔中心。</param>
    /// <param name="from">入城士兵的位置。</param>
    private static WorldTile FindApproach(WorldTile tower, WorldTile from)
    {
        WorldTile best = null;
        for (int radius = 1; radius <= 3; radius++)
        {
            for (int x = -radius; x <= radius; x++)
            for (int y = -radius; y <= radius; y++)
            {
                if (Math.Abs(x) != radius && Math.Abs(y) != radius) continue;
                var tile = World.world.GetTile(tower.x + x, tower.y + y);
                if (OpenApproach(tile, from) && (best == null ||
                    Toolbox.SquaredDistTile(tile, from) < Toolbox.SquaredDistTile(best, from))) best = tile;
            }
            if (best != null) return best;
        }
        return null;
    }

    /// <summary>根据落脚点与士兵的连通性判断，允许箭塔建在不可行走的城墙上。</summary>
    /// <param name="tile">候选落脚点。</param>
    /// <param name="from">士兵所在位置。</param>
    private static bool OpenApproach(WorldTile tile, WorldTile from) =>
        RailTrackRoutePlanner.IsSafeGround(tile) && tile.top_type?.wall != true &&
        tile.region?.island != null && tile.isSameIsland(from) && (tile.building == null || tile.building.asset.flora);
}
