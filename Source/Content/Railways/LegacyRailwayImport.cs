using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Core.Persistence;
using Newtonsoft.Json;

namespace Cultiway.Content.Railways;

/// <summary>只读旧世界的两份铁路记录。原版恢复乘客之前转成交给车站与车头保存的新资料。</summary>
internal static class LegacyRailwayImport
{
    /// <summary>人物加载前暂存的旧线路。</summary>
    private static Network network;
    /// <summary>人物加载前暂存的旧行程。</summary>
    private static Transport transport;

    /// <summary>新档不再写入这两段。旧档仍由世界存档服务核对版本、备份和报告。</summary>
    /// <param name="saves">世界存档服务。</param>
    internal static void Register(WorldSaveCoordinator saves)
    {
        saves.World.Register(new SaveSection<MapBox, Network>("railways", "旧铁路", 1,
            _ => null, (_, data) => network = data) { BeforeActors = true });
        saves.World.Register(new SaveSection<MapBox, Transport>("train-rides", "旧行程", 1,
            _ => null, (_, data) => transport = data) { BeforeActors = true });
        saves.WorldCleared += Clear;
    }

    /// <summary>中途取消读档也不能把行程带到下一张地图。</summary>
    private static void Clear()
    {
        network = null;
        transport = null;
    }

    /// <summary>先合并缺失的线路，再补齐尚无新版记录的车头，实际登车只由原版进行一次。</summary>
    /// <param name="links">已从各站读到的新版线路。</param>
    internal static void Apply(List<TrainLinkSaveData> links)
    {
        if (network == null && transport == null) return;
        var report = ModClass.I.WorldSaves.LastReport;
        var oldLinks = network?.Links;
        var rides = transport?.Rides;
        Clear();
        if (oldLinks?.Count > 0)
        {
            report.Upgraded++;
            var known = new HashSet<(long, long)>(links.Select(l =>
                (Math.Min(l.StationA, l.StationB), Math.Max(l.StationA, l.StationB))));
            foreach (var link in oldLinks)
            {
                try
                {
                    if (link == null || link.A == link.B || link.State is < 0 or > 2 || link.Failures < 0)
                        throw new InvalidDataException("线路端点或状态无效");
                    var key = (Math.Min(link.A, link.B), Math.Max(link.A, link.B));
                    if (known.Contains(key)) continue;
                    links.Add(ConvertLink(link));
                    known.Add(key);
                }
                catch (InvalidDataException error)
                {
                    report.Skip("旧铁路", $"{link?.A}—{link?.B}", error.Message);
                }
            }
        }
        if (rides?.Count > 0)
        {
            report.Upgraded++;
            // 旧调度允许多车同时使用同一区间。新调度只接受一个占用者，其余车辆在原站等待。
            var occupied = new HashSet<int>();
            foreach (var ride in rides)
            {
                try { ConvertRide(ride, occupied); }
                catch (InvalidDataException error)
                {
                    report.Skip("旧行程", ride?.Train.ToString(), error.Message);
                    if (ride?.Carrying == null) continue;
                    foreach (long id in ride.Carrying)
                    {
                        var passenger = World.world.units.get(id);
                        if (passenger != null && passenger.data.transportID == ride.Train)
                            passenger.data.transportID = -1;
                    }
                }
            }
        }
    }

    /// <summary>检查旧站是否还存在。</summary>
    /// <param name="id">原版建筑编号。</param>
    private static Building Station(long id)
    {
        var station = World.world.buildings.get(id);
        if (station?.asset != Buildings.TrainStation || !station.isNormal())
            throw new InvalidDataException($"车站 {id} 已失效");
        return station;
    }

    /// <summary>新列车只沿四向相邻的真实地块行驶。</summary>
    /// <param name="tiles">旧路线。</param>
    private static void CheckTrack(int[] tiles)
    {
        var map = World.world.tiles_list;
        if (tiles == null || tiles.Length < 2 || tiles.Any(i => (uint)i >= (uint)map.Length))
            throw new InvalidDataException("轨道缺失或越界");
        for (int i = 1; i < tiles.Length; i++)
            if (!ActorComponents.Train.AreAdjacent(map[tiles[i - 1]], map[tiles[i]]))
                throw new InvalidDataException("轨道不连续");
    }

    /// <summary>保留旧站之间的实际铺轨，站口有变化时走正常维修，独立站不虚构付费城市。</summary>
    /// <param name="link">旧线路。</param>
    private static TrainLinkSaveData ConvertLink(Link link)
    {
        var a = Station(link.A);
        var b = Station(link.B);
        CheckTrack(link.Tiles);
        long payer = a.city?.id ?? b.city?.id ?? 0;
        bool moved = RailwayStationService.TrackAnchor(a)?.tile_id != link.Tiles[0] ||
                     RailwayStationService.TrackAnchor(b)?.tile_id != link.Tiles[link.Tiles.Length - 1];
        return new TrainLinkSaveData
        {
            StationA = link.A, StationB = link.B, Tiles = link.Tiles, PlayerDrawn = payer == 0, Payer = payer,
            State = link.State == 2 ? RailwayLinkState.Revoked : link.State == 1 || moved ?
                RailwayLinkState.Damaged : RailwayLinkState.Normal,
            Failures = link.Failures, RetryRemaining = Remaining(link.RepairAt)
        };
    }

    /// <summary>绝对时刻转换为新档使用的剩余模拟秒。</summary>
    /// <param name="time">旧期限。</param>
    private static float Remaining(double time)
    {
        float value = (float)Math.Max(0, time - World.world.getCurWorldTime());
        if (float.IsInfinity(value) || float.IsNaN(value)) throw new InvalidDataException("期限无效");
        return value;
    }

    /// <summary>恢复旧站序和车头进度。尚未分配车辆的乘客只恢复候车目的地。</summary>
    /// <param name="ride">旧行程。</param>
    /// <param name="occupied">已在旧档中恢复的行驶区间。</param>
    private static void ConvertRide(Ride ride, HashSet<int> occupied)
    {
        var train = ride?.Train > 0 ? World.world.units.get(ride.Train) : null;
        if (train?.asset == Actors.Train)
        {
            train.data.get(RailwaySaveService.TrainKey, out string existing, null);
            if (existing != null) return;
        }
        if (ride == null || ride.Stops == null || ride.Stops.Count == 0 || ride.Stage is < 0 or > 2 ||
            ride.Stops.Any(s => s?.Load == null || s.Unload == null) || ride.Carrying == null)
            throw new InvalidDataException("停站或旅客资料缺失");
        if (ride.Train <= 0 && ride.Stage == 0 && ride.Carrying.Length == 0)
        {
            foreach (var stop in ride.Stops)
            foreach (long id in stop.Load)
            {
                var passenger = World.world.units.get(id);
                var end = ride.Stops.FirstOrDefault(s => s.Unload.Contains(id));
                if (passenger == null || end == null) continue;
                passenger.data.set(TrainPassengerService.OriginKey, stop.Station);
                passenger.data.set(TrainPassengerService.DestinationKey, end.Station);
                SetGoal(passenger, end);
            }
            return;
        }

        if (train?.asset != Actors.Train) throw new InvalidDataException("车头不存在");
        var home = Station(ride.CurrentStop?.Station ?? ride.Stops[0].Station);
        long country = home.kingdom?.id ?? train.kingdom?.id ?? 0;
        bool parked = ride.Stage != 2;
        int[] track = ride.Motion?.Tiles ?? ride.Track;
        if (!parked) CheckTrack(track);
        float distance = ride.Motion?.Distance ?? 0;
        if (distance < 0 || float.IsNaN(distance) || float.IsInfinity(distance))
            throw new InvalidDataException("行驶距离无效");
        var stops = ride.Stops.Select(stop =>
        {
            var tile = RailwayStationService.GetPassengerTile(Station(stop.Station));
            if (tile == null) throw new InvalidDataException("车站没有安全的上下客点");
            return new TrainStopSaveData
            {
                Station = stop.Station, Tile = tile.tile_id, ToLoad = stop.Load, ToUnload = stop.Unload
            };
        }).ToList();
        const int seats = ActorComponents.Train.SeatsPerCar;
        var data = new TrainSaveData
        {
            CurrentStation = home.id, AtStation = parked, Stops = stops, Purpose = RailwayVehicleMode.Passenger,
            GroupKey = RailwayPassengerRules.CivilianGroup(country),
            Cars = Enumerable.Repeat(TrainCarKind.Passenger, Math.Max(2, (ride.Carrying.Length + seats - 1) / seats)).ToArray(),
            Distance = parked ? 0 : distance, Track = parked ? Array.Empty<int>() : track,
            BaseRemaining = Remaining(ride.StopBaseAt), HardRemaining = Remaining(ride.StopHardAt),
            Vehicle = new RailwayVehicleSaveData
            {
                Home = home.id, City = home.city?.id ?? 0, Country = country, Station = parked ? home.id : 0,
                Mode = RailwayVehicleMode.Passenger, Destination = stops.Last().Station
            }
        };
        if (!parked)
        {
            var interval = track.Where(i => World.world.tiles_list[i].building?.asset != Buildings.TrainStation);
            if (interval.Any(occupied.Contains))
            {
                var tile = RailwayStationService.GetPassengerTile(home);
                if (tile == null) throw new InvalidDataException("同区间退回始发站时没有安全站口");
                data.Track = Array.Empty<int>();
                data.Distance = 0;
                data.AtStation = true;
                data.Vehicle.Station = home.id;
                data.Stops.Insert(0, new TrainStopSaveData
                {
                    Station = home.id, Tile = tile.tile_id, ToLoad = Array.Empty<long>(), ToUnload = Array.Empty<long>()
                });
            }
            else occupied.UnionWith(interval);
        }
        train.data.set(RailwaySaveService.TrainKey, JsonConvert.SerializeObject(data));
        for (int seat = 0; seat < ride.Carrying.Length; seat++)
        {
            var passenger = World.world.units.get(ride.Carrying[seat]);
            if (passenger == null) continue;
            passenger.data.transportID = train.id;
            passenger.data.set(TrainPassengerService.SeatKey, seat);
        }
        foreach (var stop in ride.Stops)
        foreach (long id in stop.Unload) SetGoal(World.world.units.get(id), stop);
    }

    /// <summary>把下车后的目的地交给现有旅客服务。</summary>
    /// <param name="passenger">实际旅客。</param>
    /// <param name="stop">预定下车站。</param>
    private static void SetGoal(Actor passenger, Stop stop)
    {
        if (passenger != null && stop.UnloadTiles != null && stop.UnloadTiles.TryGetValue(passenger.id, out int goal) &&
            (uint)goal < (uint)World.world.tiles_list.Length) passenger.data.set(TrainPassengerService.GoalKey, goal);
    }

    /// <summary>铁路网的长期连接。</summary>
    private sealed class Network
    {
        /// <summary>已建成或等待修复的线路。</summary>
        public List<Link> Links = new();
    }

    /// <summary>一条铁路实际经过的地块和修复进度。</summary>
    private sealed class Link
    {
        /// <summary>起始车站。</summary>
        public long A = default;
        /// <summary>到达车站。</summary>
        public long B = default;
        /// <summary>按顺序经过的地块。</summary>
        public int[] Tiles = default;
        /// <summary>路线状态。</summary>
        public int State = default;
        /// <summary>已经失败的修复次数。</summary>
        public int Failures = default;
        /// <summary>下次允许修复的世界时间。</summary>
        public double RepairAt = default;
    }

    /// <summary>当前铁路行程集合。</summary>
    private sealed class Transport
    {
        /// <summary>正在候车、停靠或行驶的行程。</summary>
        public List<Ride> Rides = new();
    }

    /// <summary>一趟铁路行程的完整稳定记录。</summary>
    private sealed class Ride
    {
        /// <summary>列车人物编号。</summary>
        public long Train = default;
        /// <summary>调度阶段。</summary>
        public int Stage = default;
        /// <summary>普通停站期限。</summary>
        public double StopBaseAt = default;
        /// <summary>最长停站期限。</summary>
        public double StopHardAt = default;
        /// <summary>已搭乘的人物。</summary>
        public long[] Carrying = default;
        /// <summary>当前行驶路径。</summary>
        public int[] Track = default;
        /// <summary>当前或刚离开的车站。</summary>
        public Stop CurrentStop = default;
        /// <summary>剩余停靠点。</summary>
        public List<Stop> Stops = default;
        /// <summary>列车在轨道上的实际进度。</summary>
        public Motion Motion = default;
    }

    /// <summary>一个停靠点及计划上下车的旅客。</summary>
    private sealed class Stop
    {
        /// <summary>车站建筑编号。</summary>
        public long Station = default;
        /// <summary>上车人物编号。</summary>
        public long[] Load = default;
        /// <summary>下车人物编号。</summary>
        public long[] Unload = default;
        /// <summary>下车后的目的地。</summary>
        public Dictionary<long, int> UnloadTiles = default;
    }

    /// <summary>列车运动的稳定记录。</summary>
    private sealed class Motion
    {
        /// <summary>当前轨道的顺序。</summary>
        public int[] Tiles = default;
        /// <summary>车头已行驶距离。</summary>
        public float Distance = default;
    }
}
