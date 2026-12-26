using System;
using System.Collections.Generic;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.ControlledTasks;
using UnityEngine;

namespace Cultiway.Content.VillageMilitary;

public static partial class VillageMilitaryActivities
{
    /// <summary>只响应相邻的敌军接触。战斗任务和仍在行军的成员使用同一份阵位。</summary>
    /// <param name="actor">正在提交战斗计划的士兵。</param>
    /// <param name="enemy">该士兵实际发现的敌人。</param>
    internal static WorldTile EncounterPosition(Actor actor, Actor enemy)
    {
        var city = actor.city;
        if (city == null || actor.army == null || actor.army != city.army || !actor.isWarrior() ||
            enemy.profession_asset == null || !enemy.isWarrior() ||
            enemy.kingdom == null || city.kingdom?.isEnemy(enemy.kingdom) != true ||
            enemy.current_tile == null || !actor.current_tile.isSameIsland(enemy.current_tile) ||
            !CombatWorldService.IsGroupHostileTarget(actor, enemy) ||
            ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _)) return null;
        var data = VillageMilitaryService.FindCachedState(city.id);
        if (data == null || !data.Memberships.TryGetValue(actor.id, out var squad) || squad.Battle.Routed ||
            TryGetExplicitOrder(city, out var order) && order.directive == CombatDirective.Retreat) return null;

        // 手动布阵保留玩家选择的朝向和位置，不随自动阵线前移。
        if (squad.Battle.Manual)
        {
            if (!squad.Battle.Positions.TryGetValue(actor.id, out var cells)) return null;
            foreach (int cell in cells)
                if (!BattleDeployment.Open(World.world.tiles_list[cell], actor.current_tile)) return null;
            return World.world.tiles_list[cells[0]];
        }

        if (data.Memberships.Count < 2 || !HoldsSlot(data, squad, actor.id)) return null;
        double now = World.world.getCurWorldTime();
        var contact = squad.Battle.Contact;
        if (contact == null || !contact.Active(city, now))
        {
            if (Toolbox.SquaredDistTile(actor.current_tile, enemy.current_tile) > 24 * 24) return null;
            contact = new Encounter(data, actor, enemy, now);
        }
        return contact.MoveTogether(actor, enemy, now);
    }

    /// <summary>行军和遭遇共用士气规则，低士气时不再强拉队尾归位。</summary>
    /// <param name="data">当前军制和队伍规模。</param>
    /// <param name="squad">士兵所属小队。</param>
    /// <param name="id">成员编号。</param>
    private static bool HoldsSlot(VillageMilitaryData data, VillageSquad squad, long id) =>
        id == squad.DutyLeader || !squad.Members.TryGetValue(id, out int slot) ||
        slot < Mathf.CeilToInt(data.Policy.SquadSize * (.2f + .8f * squad.Battle.Morale));

    /// <summary>同一战场上的小队共享朝向和推进进度。失去接触或军令改变时自动解散。</summary>
    internal sealed class Encounter
    {
        /// <summary>从当前军令取得的版本号。</summary>
        private readonly long revision;
        /// <summary>参与的小队以开阵时的阵图为准，避免伤亡导致每个人反复换位。</summary>
        private readonly Dictionary<long, (int x, int y)[]> cells = new();
        /// <summary>两次推进之间复用同一份地形检查结果。</summary>
        private readonly Dictionary<long, WorldTile> slots = new();
        /// <summary>阵图最前排中点的地图坐标。</summary>
        private Vector2Int front;
        /// <summary>接敌时固定朝向，个人切换目标不会让整个队伍掉头。</summary>
        private readonly Vector2Int forward;
        /// <summary>第一次接触的模拟时刻。</summary>
        private readonly double started;
        /// <summary>下一次允许整体前移的模拟时刻。</summary>
        private double nextStep;
        /// <summary>最后一次看到敌军后短暂保留阵位。</summary>
        private double until;
        /// <summary>队伍已经完成集结。</summary>
        private bool formed;
        /// <summary>已到达接战距离，允许士兵自行微调。</summary>
        private bool engaged;

        /// <summary>选取同军附近小队，沿用国家阵图，围绕在场人员的中心转向来敌。</summary>
        /// <param name="data">村庄当前编制。</param>
        /// <param name="scout">最先接敌的士兵。</param>
        /// <param name="enemy">首次发现的敌人。</param>
        /// <param name="now">当前模拟时刻。</param>
        internal Encounter(VillageMilitaryData data, Actor scout, Actor enemy, double now)
        {
            revision = data.OrderRevision;
            started = now;
            nextStep = now + .5;
            until = now + 3;
            var teams = new List<VillageSquad>();
            var nearby = new HashSet<long>();
            int x = 0, y = 0;
            foreach (var team in data.Squads)
            {
                if (data.DistrictArmy && !National(scout.city, data) && data.Memberships.TryGetValue(scout.id, out var own) &&
                    team != own && (own.Response == null || own.Response != team.Response)) continue;
                if (team.Battle.Manual || team.Battle.Routed || team.Battle.Contact?.Active(scout.city, now) == true)
                    continue;
                int before = nearby.Count;
                foreach (long id in team.Members.Keys)
                {
                    var member = World.world.units.get(id);
                    if (member == null || !member.isAlive() || member.army != scout.army || member.current_tile == null ||
                        !HoldsSlot(data, team, id) ||
                        member.is_inside_boat || member.isInsideSomething() || ControllableUnit.isControllingUnit(member) ||
                        !member.current_tile.isSameIsland(scout.current_tile) ||
                        Toolbox.SquaredDistTile(member.current_tile, scout.current_tile) > 24 * 24 ||
                        ControlledTaskOrderService.TryGetActiveOrderId(id, out _)) continue;
                    nearby.Add(id);
                    x += member.current_tile.x;
                    y += member.current_tile.y;
                }
                if (nearby.Count == before) continue;
                teams.Add(team);
            }
            if (nearby.Count < 2 || !nearby.Contains(scout.id)) return;
            BattleDeployment.PackArmy(data, teams.ToArray(), cells);
            foreach (long id in new List<long>(cells.Keys))
                if (!nearby.Contains(id)) cells.Remove(id);
            if (cells.Count < 2) return;
            foreach (var team in teams) team.Battle.Contact = this;
            int cx = x / nearby.Count, cy = y / nearby.Count;
            int dx = enemy.current_tile.x - cx, dy = enemy.current_tile.y - cy;
            int turns = Math.Abs(dx) > Math.Abs(dy) ? dx > 0 ? 1 : 3 : dy < 0 ? 2 : 0;
            forward = VillageRectangularFormationPlanner.Orient(Vector2Int.up, new Vector2(dx, dy));
            BattleGrid.PlaceAt(cells, cx, cy, turns);
            int depth = 0;
            foreach (var block in cells.Values)
                foreach (var cell in block)
                    depth = Math.Max(depth, (cell.x - cx) * forward.x + (cell.y - cy) * forward.y);
            front = new Vector2Int(cx, cy) + forward * depth;
            ResolveSlots();
        }

        /// <summary>军令变更或失去敌情后归还原有任务。</summary>
        /// <param name="city">当前所属村庄。</param>
        /// <param name="now">当前模拟时刻。</param>
        internal bool Active(City city, double now) => now < until &&
            VillageMilitaryService.FindCachedState(city.id)?.OrderRevision == revision;

        /// <summary>按实际占地检查每个阵位，受阻时允许原有寻路独立处理。</summary>
        private void ResolveSlots()
        {
            slots.Clear();
            foreach (var pair in cells)
            {
                var member = World.world.units.get(pair.Key);
                if (member == null || !member.isAlive() || member.current_tile == null) continue;
                WorldTile main = null;
                foreach (var cell in pair.Value)
                {
                    var tile = World.world.GetTile(cell.x, cell.y);
                    if (!BattleDeployment.Open(tile, member.current_tile) || tile.top_type?.wall == true ||
                        tile.top_type == TopTileTypes.TrainTrack) { main = null; break; }
                    main ??= tile;
                }
                if (main != null) slots.Add(pair.Key, main);
            }
        }

        /// <summary>尚未切换到个人战斗的同伴也前往当前阵位。</summary>
        /// <param name="actor">阵中成员。</param>
        /// <param name="now">当前模拟时刻。</param>
        internal WorldTile Slot(Actor actor, double now) =>
            now < until && slots.TryGetValue(actor.id, out var tile) ? tile : null;

        /// <summary>多数就位或等待三秒后整阵前移，贴近敌军后让个人战斗接手，避免堵在阵位上。</summary>
        /// <param name="actor">准备移动的成员。</param>
        /// <param name="enemy">本次发现的敌军。</param>
        /// <param name="now">当前模拟时刻。</param>
        internal WorldTile MoveTogether(Actor actor, Actor enemy, double now)
        {
            if (cells.Count < 2 || !cells.ContainsKey(actor.id)) return null;
            if (!engaged || Toolbox.SquaredDistTile(actor.current_tile, enemy.current_tile) <= 36) until = now + 3;
            if (!engaged && now >= nextStep)
            {
                nextStep = now + .5;
                int ready = 0;
                foreach (var pair in slots)
                    if (World.world.units.get(pair.Key)?.current_tile is { } here &&
                        Toolbox.SquaredDistTile(here, pair.Value) <= 2) ready++;
                // 开阵最多等三秒。行进中若半数以上掉队，暂停前移，十秒后交回个人战斗。
                bool assembling = !formed;
                formed |= now - started >= 3 || ready * 3 >= slots.Count * 2;
                if (now - started >= 10 || slots.Count < 2) engaged = true;
                else if (formed && (assembling || ready * 2 >= slots.Count))
                {
                    int gap = (enemy.current_tile.x - front.x) * forward.x + (enemy.current_tile.y - front.y) * forward.y;
                    engaged = gap <= 2;
                    if (!engaged)
                    {
                        front += forward;
                        foreach (var block in cells.Values)
                            for (int i = 0; i < block.Length; i++)
                                block[i] = (block[i].x + forward.x, block[i].y + forward.y);
                        ResolveSlots();
                    }
                }
            }
            return engaged || Toolbox.SquaredDistTile(actor.current_tile, enemy.current_tile) <= 2
                ? null : Slot(actor, now);
        }
    }
}
