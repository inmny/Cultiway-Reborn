using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;
using UnityEngine;

namespace Cultiway.Content.VillageMilitary;

/// <summary>使用现有军籍选择小队，整次部署通过后才替换原令。</summary>
internal static class BattleDeployment
{
    /// <summary>按队、营或全村选取，空队不接收指令。</summary>
    internal static IEnumerable<VillageSquad> Select(VillageMilitaryData data, int level, int id) =>
        data.Squads.Where(s => s.Members.Count > 0 && (level == 2 || (level == 1 ? s.BattalionId : s.Id) == id));

    /// <summary>依次布置阵列、机动、远程、特种及支援，队内按稳定槽位排序。</summary>
    internal static IEnumerable<(long id, int cells)> Members(VillageMilitaryData data, IEnumerable<VillageSquad> teams)
    {
        foreach (var team in teams.OrderBy(s => s.Duty switch
            { SquadDuty.Line => 0, SquadDuty.Mobile => 1, SquadDuty.Ranged => 2, SquadDuty.Special => 3, _ => 4 }))
        foreach (var pair in team.Members.OrderBy(p => p.Value))
            yield return (pair.Key, data.Posts.TryGetValue(pair.Key, out var post) ? post.Cells : 1);
    }

    /// <summary>自动行军与进攻集结复用同一份排位，以带队者为原点，按需重排。</summary>
    internal static Vector2Int Offset(VillageMilitaryData data, long actorId, long leader)
    {
        if (data.BattleLeader != leader || data.BattleOffsets.Count == 0)
        {
            data.BattleLeader = leader;
            data.BattleOffsets.Clear();
            var teams = data.Squads.Where(s => !s.Battle.Manual).ToArray();
            var grid = new Dictionary<long, (int x, int y)[]>();
            PackArmy(data, teams, grid);
            if (!grid.TryGetValue(leader, out var origin)) return Vector2Int.zero;
            foreach (var pair in grid)
                data.BattleOffsets[pair.Key] = new Vector2Int(pair.Value[0].x - origin[0].x, pair.Value[0].y - origin[0].y);
        }
        return data.BattleOffsets.TryGetValue(actorId, out var offset) ? offset : Vector2Int.zero;
    }

    /// <summary>行军和遭遇时共用国家阵图、兵种次序和实际占格。</summary>
    /// <param name="data">当前村庄的编制和阵型设置。</param>
    /// <param name="teams">参与本次布阵的小队。</param>
    /// <param name="grid">朝向地图上方的完整阵图。</param>
    internal static void PackArmy(VillageMilitaryData data, VillageSquad[] teams,
        Dictionary<long, (int x, int y)[]> grid)
    {
        if (data.Policy.CustomFormation != null)
        {
            CustomBattleGrid.Pack(data, teams, data.Policy.CustomFormation, 2, grid);
            return;
        }
        var members = Members(data, teams).ToArray();
        int width = BattleGrid.Width(members.Sum(m => m.cells), data.Policy.Shape);
        BattleGrid.Pack(members, 0, 0, width - 1, 0, grid, data.Policy.Shape);
    }

    /// <summary>禁止压住建筑、不可达地块和其他小队保留的格子。</summary>
    internal static bool Open(WorldTile tile, WorldTile origin) =>
        origin != null && RailTrackRoutePlanner.IsSafeGround(tile) && tile.isSameIsland(origin) &&
        (tile.building == null || tile.building.asset.flora);

    /// <summary>校验整个阵图，预览时只亮格，不修改军令。</summary>
    internal static string Place(City city, VillageMilitaryData data, HashSet<int> selected, WorldTile center,
        int turns, bool commit, int level, FormationTemplate template, BattleShape shape)
    {
        var teams = data.Squads.Where(s => selected.Contains(s.Id)).ToArray();
        if (teams.Length != selected.Count || teams.Any(s => s.Members.Count == 0)) return "NoTroops";
        var grid = new Dictionary<long, (int x, int y)[]>();
        if (template != null)
        {
            if (level == 1 && teams.Any(t => t.BattalionId != teams[0].BattalionId)) return "NoTroops";
            if (!CustomBattleGrid.Pack(data, teams, template, level, grid)) return "NoTroops";
        }
        else
        {
            var members = Members(data, teams).ToArray();
            int width = BattleGrid.Width(members.Sum(m => m.cells), shape);
            if (!BattleGrid.Pack(members, 0, 0, width - 1, 0, grid, shape)) return "NoTroops";
        }
        BattleGrid.PlaceAt(grid, center.x, center.y, turns);
        var reserved = new HashSet<int>();
        foreach (var squad in data.Squads)
            if (!selected.Contains(squad.Id))
                foreach (int[] cells in squad.Battle.Positions.Values) reserved.UnionWith(cells);
        string error = null;
        var plan = commit ? new Dictionary<long, int[]>() : null;
        foreach (var pair in grid)
        {
            var actor = World.world.units.get(pair.Key);
            if (actor == null || !actor.isAlive() || actor.city != city || actor.army != city.army) return "NoTroops";
            var ids = commit ? new int[pair.Value.Length] : null;
            for (int i = 0; i < pair.Value.Length; i++)
            {
                var cell = pair.Value[i];
                var tile = World.world.GetTile(cell.x, cell.y);
                bool valid = Open(tile, actor.current_tile) && reserved.Add(tile.tile_id);
                if (!valid) error = "Blocked";
                else if (commit) ids[i] = tile.tile_id;
                if (!commit && tile != null)
                    World.world.flash_effects.flashPixel(tile, 12, !valid ? ColorType.Purple : i == 0 ? ColorType.Blue : ColorType.White);
            }
            plan?.Add(pair.Key, ids);
        }
        if (!commit || error != null) return error;
        VillageMilitaryActivities.CancelAttackAssembly(data);
        data.BattleOffsets.Clear();
        foreach (var team in teams)
        {
            VillageMilitaryService.Cancel(team);
            team.Battle.Release();
            foreach (long id in team.Members.Keys) team.Battle.Positions.Add(id, plan[id]);
        }
        data.NextUpdate = 0;
        return null;
    }

    /// <summary>仅交还所选小队，保留其他小队的手令与士气。</summary>
    internal static void Release(VillageMilitaryData data, IEnumerable<VillageSquad> teams)
    {
        data.BattleOffsets.Clear();
        foreach (var team in teams)
        {
            if (!team.Battle.Manual) continue;
            team.Battle.Release();
            VillageMilitaryService.Cancel(team);
        }
        data.NextUpdate = 0;
    }
}
