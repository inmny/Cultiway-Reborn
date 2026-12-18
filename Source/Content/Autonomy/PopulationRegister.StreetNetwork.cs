using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.ActorAI;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>通勤目的地。入口类型按地块与建筑用途取得。</summary>
    private enum Destination { Home, Field, Mine, Site, Store, Square, Count }

    /// <summary>每个可达位置只记录迈向目标的下一步，同行居民共用。</summary>
    private sealed class StreetNetwork
    {
        /// <summary>本城可步行地块和各类目的地入口。</summary>
        internal readonly List<WorldTile> Tiles = new();
        internal readonly Dictionary<int, int> Index = new();
        internal readonly Dictionary<int, WorldTile> Doors = new();
        internal readonly List<WorldTile> Homes = new();
        private readonly List<int>[] stops = new List<int>[(int)Destination.Count];
        private readonly int[][] directions = new int[(int)Destination.Count][];

        /// <summary>在游戏线程取地形和建筑快照。邻边只允许水平或垂直通行。</summary>
        internal StreetNetwork(City city)
        {
            for (int i = 0; i < stops.Length; i++) stops[i] = new();
            var buildings = new HashSet<Building>();
            foreach (var zone in city.zones)
            foreach (var tile in zone.tiles)
            {
                if (tile?.zone?.city != city) continue;
                if (tile.hasBuilding()) buildings.Add(tile.building);
                if (!Open(city, tile) || Index.ContainsKey(tile.tile_id)) continue;
                int index = Tiles.Count;
                Index.Add(tile.tile_id, index);
                Tiles.Add(tile);
                if (tile.Type.farm_field || tile.building?.asset.wheat == true) stops[(int)Destination.Field].Add(index);
            }
            foreach (var building in buildings) Include(building);
            if (Tiles.Count == 0) return;
            // 没有住宅的聚落从街区外沿进出，优先让通勤接到道路上。
            if (Homes.Count == 0)
            {
                foreach (var tile in Tiles)
                {
                    if (tile.neighboursAll.Any(t => t.zone?.city != city)) Home(tile, tile);
                    if (Homes.Count >= 24) break;
                }
                if (Homes.Count == 0) Home(Tiles[0], Tiles[0]);
            }
            if (stops[(int)Destination.Square].Count == 0)
                for (int i = 0; i < Tiles.Count; i += 47) stops[(int)Destination.Square].Add(i);
            var edges = new int[Tiles.Count * 4];
            for (int i = 0; i < Tiles.Count; i++)
            {
                int at = i * 4;
                var tile = Tiles[i];
                foreach (var next in tile.neighboursAll)
                    if ((tile.x == next.x || tile.y == next.y) && Index.TryGetValue(next.tile_id, out int other))
                        edges[at++] = other + 1;
            }
            // 工作者只读整型邻接表与入口编号，独占各自结果。同步完成后才发布到街区。
            void Fill(int i) => directions[i] = Paths(edges, stops[i]);
            PersonBatch.Compute(stops.Length, 1, Tiles.Count >= 512 ? stops.Length : 1, (start, end) =>
            {
                for (int i = start; i < end; i++) Fill(i);
            });
        }

        /// <summary>每栋建筑只取一个靠近正门的可用入口，住房和仓储可以共用。</summary>
        private void Include(Building building)
        {
            if (!building.isAlive() || building.current_tile == null) return;
            var asset = building.asset;
            bool construction = building.isUnderConstruction();
            bool mining = asset.building_type == BuildingType.Building_Mineral;
            if (!construction && !mining && !asset.storage && !asset.city_building && asset.housing_slots == 0 && !asset.docks) return;
            var anchor = building.current_tile;
            WorldTile door = null;
            int best = int.MaxValue;
            foreach (var part in building.tiles)
            foreach (var tile in part.neighboursAll)
            {
                if (!Index.ContainsKey(tile.tile_id)) continue;
                int distance = Math.Abs(tile.x - anchor.x) + Math.Abs(tile.y - anchor.y + 1);
                int score = distance * 3 - (tile.Type.road ? 2 : 0);
                if (score >= best) continue;
                best = score;
                door = tile;
            }
            if (door == null) return;
            int point = Index[door.tile_id];
            if (construction) stops[(int)Destination.Site].Add(point);
            else if (mining) stops[(int)Destination.Mine].Add(point);
            else if (building.isUsable())
            {
                if (asset.housing_slots > 0) Home(door, anchor);
                if (asset.storage || asset.docks) stops[(int)Destination.Store].Add(point);
                if (asset.housing_slots == 0) stops[(int)Destination.Square].Add(point);
            }
        }

        /// <summary>多栋房共用一个窄口时，共用同一段出门间隔。</summary>
        private void Home(WorldTile door, WorldTile house)
        {
            if (Doors.ContainsKey(door.tile_id)) return;
            Homes.Add(door);
            Doors.Add(door.tile_id, house);
            stops[(int)Destination.Home].Add(Index[door.tile_id]);
        }

        /// <summary>从所有相同用途的站点反向扩散，到达本格时指向自己。</summary>
        private static int[] Paths(int[] edges, List<int> seeds)
        {
            if (seeds.Count == 0) return null;
            var next = new int[edges.Length / 4];
            var queue = new Queue<int>();
            foreach (int seed in seeds)
            {
                if (next[seed] != 0) continue;
                next[seed] = seed + 1;
                queue.Enqueue(seed);
            }
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                for (int i = at * 4; i < at * 4 + 4 && edges[i] != 0; i++)
                {
                    int near = edges[i] - 1;
                    if (next[near] > 0) continue;
                    next[near] = at + 1;
                    queue.Enqueue(near);
                }
            }
            return next;
        }

        /// <summary>地块被施工占用时由当前位置寻找可用邻居。</summary>
        internal WorldTile Next(WorldTile from, Destination goal)
        {
            var table = directions[(int)goal];
            if (table == null || !Index.TryGetValue(from.tile_id, out int at) || table[at] == 0) return null;
            return Tiles[table[at] - 1];
        }
    }
}
