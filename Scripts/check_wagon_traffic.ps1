# 用真实的马车调度代码重放弯道路口，不读写游戏存档。需要 PowerShell 7。
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../Source/Content/Systems/Logic/WagonTransportSystem'
$traffic = Get-Content "$path.Traffic.cs" -Raw
$returnSource = Get-Content "$path.Return.cs" -Raw
$returnSource = $returnSource.Substring($returnSource.IndexOf('public sealed partial class'))
$root = Join-Path $PSScriptRoot '../Source'
$planner = (Get-Content "$root/Content/ElevationRoutePlanner.cs" -Raw).Split('namespace Cultiway.Content;')[-1]
$queue = (Get-Content "$root/Utils/PriorityQueuePreview.cs" -Raw).Split('namespace Cultiway.Utils;')[-1].Replace('[Hotfixable]', '')
$source = Get-Content "$path.cs" -Raw
$advance = $source.Substring($source.IndexOf('    private void Advance('))
$advance = $advance.Substring(0, $advance.IndexOf('    /// <summary>'))
$fixture = @'
    private static WagonTransportSystem instance = new();
    private object map = World.world.map_stats;
    private readonly Dictionary<long, Route> routes = new();
    private class Route
    {
        public long Vehicle, YieldTo;
        public Actor Wagon = new();
        public City Home = new(), Other = new();
        public City Start => Home;
        public City End => Other;
        public int[] Tiles;
        public int Position;
        public bool Outbound, InTransit = true, NeedsRepair = false, Opened, Returning, ReviewAtStop;
        public double ReadyAt;
    }
    private static WorldTile GetTile(Route r, int i) => tiles[r.Tiles[i]];
    private static bool IsOpenGround(WorldTile t) => t.top_type != TopTileTypes.TrainTrack && t.building == null &&
        !t.main_type.water;
    private static bool HasAccess(WorldTile t, Kingdom k) => t.zone == null || t.zone.city.kingdom == k;
    private static bool CanTraverse(WorldTile t, Kingdom k) => HasAccess(t,k);
    private static WorldTile StopTile(City c) => c.stop;
    private static City Stop(City c) => c;
    private static void DelayForRepair(Route r, Actor a, double now) => r.NeedsRepair = true;
    private static void Pave(WorldTile t) { if (t.zone!=null) throw new Exception("撤离时仍在铺路"); }
    private static void RequestRefresh() { }
    private static void ReleasePassengers(Actor a) { a.unloaded++; }
    private static void Deliver(Route route, Actor a, City c, City stop) { a.receiver=c; }

    private static readonly Dictionary<int, WorldTile> tiles = new();
    internal static WorldTile At(int x, int y) => tiles.TryGetValue(x + 1000 * y, out var tile) ? tile : null;
    private static void TestRoad()
    {
        tiles.Clear();
        for (int x = 477; x <= 487; x++)
        for (int y = 227; y <= 250; y++)
            tiles[x+1000*y] = new WorldTile { x=x, y=y, tile_id=x+1000*y };
    }
    private static Route Car(long id, bool outbound, int start, params (int x,int y)[] path)
    {
        var ids = path.Select(p => At(p.x,p.y).tile_id).ToArray();
        if (!outbound) Array.Reverse(ids);
        var r = new Route { Vehicle=id, Outbound=outbound, Tiles=ids,
            Position=outbound ? start : ids.Length-1-start };
        r.Wagon.id = id;
        r.Wagon.current_tile = GetTile(r, r.Position);
        return r;
    }

    private void Replay(int[] order, int state, int slow)
    {
        TestRoad();
        var a = Car(1760,true,2,(483,234),(482,234),(481,234),(481,233),(481,232),(481,231),(481,230));
        var b = Car(1189,false,state==0?1:2,(481,232),(481,233),(481,234),(482,234),(483,234),(483,235),(484,235));
        var c = Car(3251,true,2,(482,231),(482,232),(482,233),(482,234),(483,234),(483,235),(484,235));
        if (state != 0)
        {
            a.YieldTo = b.Vehicle;
            a.Wagon.current_tile = At(482,state==1 ? 234 : 235);
        }
        var cars = new[]{a,b,c};
        foreach (int i in order) routes.Add(cars[i].Vehicle,cars[i]);
        for (int tick=0; tick<40; tick++)
        {
            IndexTraffic();
            foreach (int i in order)
            {
                var r = cars[i];
                if (!r.InTransit || (i==slow && tick%3!=0)) continue;
                Advance(r,r.Wagon,tick);
                if (r.NeedsRepair) throw new Exception("误报断路");
                if (state==0 && tick==0 && a.YieldTo!=0 && a.Wagon.current_tile==At(482,234))
                    throw new Exception("让到了来车的转弯路线上");
                if (r.InTransit && cars.Any(o=>o!=r && o.InTransit && o.Wagon.current_tile==r.Wagon.current_tile))
                    throw new Exception("两车重叠");
            }
            if (cars.All(r=>r.Opened && !r.InTransit && r.YieldTo==0)) return;
        }
        throw new Exception($"路口堵塞 {string.Join(",",order)} 状态 {state} 慢车 {slow}");
    }

    // 两辆车从对岸相向驶来，或读档时已经在桥中央相遇。
    private void BridgeReplay(int span, bool reverse, bool onDeck, int slow, bool narrow)
    {
        TestRoad();
        var path = Enumerable.Range(0,span+6).Select(i=>(481,228+i)).ToArray();
        for (int y=231;y<231+span;y++)
        {
            for (int x=477;x<=487;x++) At(x,y).main_type.water=true;
            At(481,y).top_type=TopTileTypes.Bridge;
        }
        if(narrow)
            foreach(int y in new[]{230,231+span})
                At(480,y).building=At(482,y).building=new Building();
        var a=Car(10,true,onDeck ? 3+(span-2)/2 : 2,path);
        Array.Reverse(path);
        var b=Car(20,false,onDeck ? 3+(span-1)/2 : 2,path);
        var cars=reverse ? new[]{b,a} : new[]{a,b};
        foreach(var r in cars) routes.Add(r.Vehicle,r);
        for(int tick=0;tick<240;tick++)
        {
            IndexTraffic();
            foreach(var r in cars)
            {
                if(!r.InTransit || r.Vehicle==slow && tick%3!=0) continue;
                Advance(r,r.Wagon,tick);
                var here=r.Wagon.current_tile;
                if(r.NeedsRepair || here.main_type.water && !RoadBridge.IsDeck(here) ||
                   a.Wagon.current_tile==b.Wagon.current_tile) throw new Exception("马车落水、重叠或误报断路");
            }
            if(cars.All(r=>r.Opened && !r.InTransit)) return;
        }
        throw new Exception($"桥面堵塞 跨度 {span} 倒序 {reverse} 桥上相遇 {onDeck} 慢车 {slow} 窄桥头 {narrow}");
    }

    // 失去通行权时，车辆可能已换格、正在返程、停在外站或仍在等修路。
    private void ReturnReplay(int state)
    {
        TestRoad();
        var path = Enumerable.Range(228,9).Select(y=>(481,y)).ToArray();
        var r=Car(5322,true,state==3 ? 8 : 5,path);
        routes.Add(r.Vehicle,r);
        r.Home.stop=GetTile(r,0);
        for(int i=1;i<path.Length;i++) GetTile(r,i).zone=new Zone{city=r.Other};
        for(int i=3;i<=6;i++)
        {
            GetTile(r,i).main_type.water=true;
            GetTile(r,i).top_type=TopTileTypes.Bridge;
        }
        if(state==0) r.NeedsRepair=true;
        if(state==1) r.Wagon.current_tile=GetTile(r,6);
        if(state==2) r.Outbound=false;
        if(state==3) { r.InTransit=false; r.Outbound=false; }
        if(!ShouldReturn(r,r.Wagon)) throw new Exception("失去通行权后未召回");
        BeginReturn(r,r.Wagon);
        if(ShouldReturn(r,r.Wagon)) throw new Exception("返程时重复召回");
        if(!r.Returning||!r.InTransit||r.Outbound||r.NeedsRepair||!r.ReviewAtStop ||
            GetTile(r,r.Position)!=r.Wagon.current_tile) throw new Exception("返程状态错误");
        if(state==4)
        {
            GetTile(r,2).building=new Building();
            for(int tick=0;tick<4&&!r.NeedsRepair;tick++) Advance(r,r.Wagon,tick);
            if(!r.NeedsRepair || r.Wagon.unloaded!=0) throw new Exception("受阻后未等待安全绕行");
            var repair=PlanReturn(r,5);
            while(repair.MoveNext()) {}
            if(r.NeedsRepair || GetTile(r,0)!=At(481,235)) throw new Exception("桥头受阻后未从另一端撤离");
            for(int tick=0;tick<8&&!r.NeedsRepair;tick++) Advance(r,r.Wagon,tick);
            if(!r.NeedsRepair || r.Wagon.current_tile!=At(481,235) || r.Wagon.unloaded!=0)
                throw new Exception("临时上岸后误判到站");
            // 另一端上岸后，使用实际的分帧寻路绕过被堵住的桥头。
            var detour=PlanReturn(r,15);
            while(detour.MoveNext()) {}
            if(r.NeedsRepair || r.Tiles.Any(id=>tiles[id].building!=null)) throw new Exception("未绕开障碍");
        }
        for(int tick=0;tick<24 && r.InTransit;tick++)
        {
            IndexTraffic();
            Advance(r,r.Wagon,tick);
            if(r.NeedsRepair || r.InTransit && r.Wagon.unloaded!=0) throw new Exception("返程中断或提前卸客");
        }
        if(r.Returning||r.InTransit||!r.Outbound||r.Wagon.current_tile!=r.Home.stop||
            r.Wagon.receiver!=r.Home||r.Wagon.unloaded!=1) throw new Exception("客货未返回发起城");
        if(ShouldReturn(r,r.Wagon)) throw new Exception("到站后重复召回");
        r.Other.kingdom=r.Home.kingdom;
        r.InTransit=true;
        if(ShouldReturn(r,r.Wagon)) throw new Exception("恢复通行后仍强制返程");
    }

    public static int Run()
    {
        int checks=0;
        for(int state=0;state<5;state++) { new WagonTransportSystem().ReturnReplay(state); checks++; }
        for(int span=1;span<=RoadBridge.Limit;span++)
        foreach(bool reverse in new[]{true,false})
        foreach(bool onDeck in new[]{true,false})
        foreach(int slow in new[]{0,10,20})
        foreach(bool narrow in new[]{true,false})
        {
            if(span==1 && onDeck) continue;
            new WagonTransportSystem().BridgeReplay(span,reverse,onDeck,slow,narrow);
            checks++;
        }
        foreach (int i in new[]{0,1,2})
        foreach (int j in new[]{0,1,2}.Where(j=>j!=i))
        foreach (int state in new[]{0,1,2}) // 会车前、截图中的堵塞、二次靠边后读档
        foreach (int slow in new[]{-1,0,1,2})
        {
            new WagonTransportSystem().Replay(new[]{i,j,3-i-j},state,slow);
            checks++;
        }
        TestRoad();
        var s = new WagonTransportSystem();
        var here = At(481,234);
        here.tile_left.top_type = TopTileTypes.TrainTrack;
        here.tile_right.building = new Building();
        if (s.Turnout(here, here.tile_down, new Kingdom()) != null) throw new Exception("让入铁轨或建筑");
        var stopped = Car(1760,true,0,(481,234),(481,233));
        stopped.YieldTo = 1189;
        stopped.Wagon.current_tile = At(483,234);
        here.tile_right.building = null;
        s.approaches.Add(here.tile_right.tile_id);
        s.Advance(stopped,stopped.Wagon,1);
        if (stopped.NeedsRepair || stopped.Wagon.current_tile!=At(483,234)) throw new Exception("抢占来车路线");
        s.approaches.Clear();
        here.tile_right.building = new Building();
        s.Advance(stopped,stopped.Wagon,2);
        if (!stopped.NeedsRepair || stopped.YieldTo!=0) throw new Exception("归路被封后未重新寻路");
        return checks+3;
    }
}
class World { public static World world = new(); public object map_stats = new(); }
class City { public Kingdom kingdom = new(); public WorldTile stop=null; public bool isAlive()=>true; }
class Kingdom { public bool isAlive()=>true; }
class Zone { public City city = new(); }
class Actor
{
    public long id;
    public int unloaded=0;
    public City receiver=null;
    public WorldTile current_tile;
    public bool isAlive()=>true;
    public void moveTo(WorldTile next)
    {
        if (!current_tile.neighbours.Contains(next)) throw new Exception("跳格");
        current_tile = next;
    }
}
class Surface { public bool mountains=false, summit=false, wall=false, water=false, road=false; public int height_min=2; }
static class TileLibrary { public static Surface hills=new(){height_min=4}, soil_high=new(){height_min=3}, soil_low=new(); }
static class TopTileTypes { public static Surface TrainTrack = new(), Bridge = new(), BridgeHorizontal = new(); }
class Building { public Building asset=>this; public bool flora=>false; }
class WorldTile
{
    public int x,y,tile_id;
    public int Height=>2;
    public Building building = null;
    public Surface main_type=new(), top_type=new();
    public Surface Type => main_type;
    public Zone zone = null;
    public bool isTemporaryFrozen()=>false;
    public bool isOnFire()=>false;
    public WorldTile tile_up=>WagonTransportSystem.At(x,y+1);
    public WorldTile tile_down=>WagonTransportSystem.At(x,y-1);
    public WorldTile tile_right=>WagonTransportSystem.At(x+1,y);
    public WorldTile tile_left=>WagonTransportSystem.At(x-1,y);
    public WorldTile[] neighbours=>new[]{tile_right,tile_left,tile_up,tile_down}.Where(t=>t!=null).ToArray();
    public WorldTile[] neighboursAll=>neighbours.Concat(new[]{tile_left?.tile_up,tile_left?.tile_down,
        tile_right?.tile_up,tile_right?.tile_down}).Where(t=>t!=null).ToArray();
}
static class RailTrackRoutePlanner {
    public static bool HasPermission(Kingdom a,Kingdom b)=>a==b;
    public static bool IsSafeGround(WorldTile t)=>!t.main_type.water;
}
static class RailwayCrossing { public static bool IsDeck(WorldTile t)=>t.top_type==TopTileTypes.TrainTrack; }
static class RoadBridge {
    public const int Limit=16;
    public static bool IsHorizontal(Surface surface)=>surface==TopTileTypes.BridgeHorizontal;
    public static bool IsDeck(WorldTile t)=>t?.top_type==TopTileTypes.Bridge;
    public static bool CanStep(WorldTile a,WorldTile b)=>!IsDeck(a) && !IsDeck(b) || a.x==b.x;
}
static class TrainTransportSystem { public static bool CrossingClosed(WorldTile a)=>false; }
'@
Add-Type -TypeDefinition ($traffic.Replace('using Cultiway.Content.Railways;', 'using System.Linq; using System.Collections; using System.Diagnostics;') +
    $planner + $queue + $returnSource + "public sealed partial class WagonTransportSystem {" + $advance + $fixture)
Write-Output ("通过 {0} 组马车避让与撤离测试" -f [Cultiway.Content.Systems.Logic.WagonTransportSystem]::Run())
