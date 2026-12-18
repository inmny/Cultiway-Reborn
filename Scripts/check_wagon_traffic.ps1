# 用真实的马车调度代码重放弯道路口，不读写游戏存档。需要 PowerShell 7。
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../Source/Content/Systems/Logic/WagonTransportSystem'
$traffic = Get-Content "$path.Traffic.cs" -Raw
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
        public int[] Tiles;
        public int Position;
        public bool Outbound, InTransit = true, NeedsRepair = false, Opened;
        public double ReadyAt;
    }
    private static WorldTile GetTile(Route r, int i) => tiles[r.Tiles[i]];
    private static bool IsOpenGround(WorldTile t) => t.top_type != TopTileTypes.TrainTrack && t.building == null;
    private static bool CanTraverse(WorldTile t, Kingdom k) => true;
    private static void DelayForRepair(Route r, Actor a, double now) => r.NeedsRepair = true;
    private static void Pave(WorldTile t) { }
    private static void RequestRefresh() { }
    private static void ReleasePassengers(Actor a) { }
    private static void UnloadCargo(Actor a, City c) { }

    private static readonly Dictionary<int, WorldTile> tiles = new();
    internal static WorldTile At(int x, int y) => tiles[x + 1000 * y];
    private static void TestRoad()
    {
        tiles.Clear();
        for (int x = 477; x <= 487; x++)
        for (int y = 227; y <= 238; y++)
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

    public static int Run()
    {
        int checks=0;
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
        here.tile_right.building = new object();
        if (s.Turnout(here, here.tile_down, new Kingdom()) != null) throw new Exception("让入铁轨或建筑");
        var stopped = Car(1760,true,0,(481,234),(481,233));
        stopped.YieldTo = 1189;
        stopped.Wagon.current_tile = At(483,234);
        here.tile_right.building = null;
        s.approaches.Add(here.tile_right.tile_id);
        s.Advance(stopped,stopped.Wagon,1);
        if (stopped.NeedsRepair || stopped.Wagon.current_tile!=At(483,234)) throw new Exception("抢占来车路线");
        s.approaches.Clear();
        here.tile_right.building = new object();
        s.Advance(stopped,stopped.Wagon,2);
        if (!stopped.NeedsRepair || stopped.YieldTo!=0) throw new Exception("归路被封后未重新寻路");
        return checks+3;
    }
}
class World { public static World world = new(); public object map_stats = new(); }
class City { public Kingdom kingdom = new(); public bool isAlive()=>true; }
class Kingdom { }
class Zone { public City city = new(); }
class Actor
{
    public long id;
    public WorldTile current_tile;
    public bool isAlive()=>true;
    public void moveTo(WorldTile next)
    {
        if (!current_tile.neighbours.Contains(next)) throw new Exception("跳格");
        current_tile = next;
    }
}
class Surface { public bool mountains=false, summit=false, wall=false; }
static class TopTileTypes { public static Surface TrainTrack = new(); }
class WorldTile
{
    public int x,y,tile_id;
    public object building = null;
    public Surface main_type=new(), top_type=new();
    public Surface Type => main_type;
    public Zone zone = null;
    public bool isTemporaryFrozen()=>false;
    public WorldTile tile_up=>WagonTransportSystem.At(x,y+1);
    public WorldTile tile_down=>WagonTransportSystem.At(x,y-1);
    public WorldTile tile_right=>WagonTransportSystem.At(x+1,y);
    public WorldTile tile_left=>WagonTransportSystem.At(x-1,y);
    public WorldTile[] neighbours=>new[]{tile_right,tile_left,tile_up,tile_down};
}
static class RailTrackRoutePlanner { public static bool HasPermission(Kingdom a,Kingdom b)=>true; }
static class RoadBridge { public static bool CanStep(WorldTile a,WorldTile b)=>true; }
static class TrainTransportSystem { public static bool CrossingClosed(WorldTile a)=>false; }
'@
Add-Type -TypeDefinition ($traffic.Replace('using Cultiway.Content.Railways;', 'using System.Linq;') +
    "public sealed partial class WagonTransportSystem {" + $advance + $fixture)
Write-Output ("通过 {0} 组马车避让测试" -f [Cultiway.Content.Systems.Logic.WagonTransportSystem]::Run())
