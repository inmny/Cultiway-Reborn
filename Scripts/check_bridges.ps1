# 在独立水道上用真实架桥、拆桥和通行判断检查各个跨度，不读写游戏。
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Source'
$surface = Get-Content "$root/Content/Systems/Logic/CitySurfaceSystem.cs" -Raw
$gradeRule = $surface.Substring($surface.IndexOf('internal static BridgeGrade BridgeFor('))
$gradeRule = $gradeRule.Substring(0, $gradeRule.IndexOf("`n    }") + 6)
$bridge = (Get-Content "$root/Content/RoadBridge.cs" -Raw).Split('namespace Cultiway.Content;')[-1]
$streets = (Get-Content "$root/Content/CityStreetPlanner.cs" -Raw).Split('namespace Cultiway.Content;')[-1]
$queue = (Get-Content "$root/Utils/PriorityQueuePreview.cs" -Raw).Split('namespace Cultiway.Utils;')[-1].Replace('[Hotfixable]', '')
$channels = (Get-Content "$root/Core/Pathfinding/BridgeWaterways.cs" -Raw).Split('namespace Cultiway.Core.Pathfinding;')[-1]
$speed = (Get-Content "$root/Core/Pathfinding/RoadTravelSpeed.cs" -Raw).Split('namespace Cultiway.Core.Pathfinding;')[-1].Split('    /// <summary>只有使用地表速度')[0]
$grid = (Get-Content "$root/Core/Pathfinding/PathNavigationGrid.cs" -Raw).Split('namespace Cultiway.Core.Pathfinding;')[-1].Split('internal sealed class PathRegionSnapshot')[0]
$generator = Get-Content "$root/Core/Pathfinding/PortalAwarePathGenerator.cs" -Raw
$checks = foreach ($method in 'bool IsFastTileSafe','bool CanSearchTile','MovementMethod DecideMethod') {
    $part = $generator.Substring($generator.IndexOf("private static $method("))
    $part.Substring(0, $part.IndexOf("`n    }") + 6)
}
$stub = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
namespace Checks.Bridges;
class TileTypeBase {
    public bool ocean,liquid,lava,block,damage_units,ground,mountains,summit,wall,road;
    public float walk_multiplier,damage;
}
class TopTileType : TileTypeBase { public HashSet<WorldTile> hashset = new(); }
class TopTileTypes {
    public static TopTileType BridgeHorizontal = new(){road=true,ground=true}, BridgeVertical = new(){road=true,ground=true};
    public static TopTileType StoneBridgeHorizontal = new(){road=true,ground=true}, StoneBridgeVertical = new(){road=true,ground=true};
    public static TopTileType SteelBridgeHorizontal = new(){road=true,ground=true}, SteelBridgeVertical = new(){road=true,ground=true};
    public static TopTileType StoneBridgeHorizontalBottom = new(){road=true,ground=true}, StoneBridgeHorizontalTop = new(){road=true,ground=true};
    public static TopTileType StoneBridgeVerticalLeft = new(){road=true,ground=true}, StoneBridgeVerticalRight = new(){road=true,ground=true};
    public static TopTileType SteelBridgeHorizontalBottom = new(){road=true,ground=true}, SteelBridgeHorizontalTop = new(){road=true,ground=true};
    public static TopTileType SteelBridgeVerticalLeft = new(){road=true,ground=true}, SteelBridgeVerticalRight = new(){road=true,ground=true};
}
class City {
    public int level;
    public bool roads=true;
    public City culture=>this;
    public bool isAlive()=>true;
    public bool hasCulture()=>true;
    public bool canUseRoads()=>roads;
}
class Zone { public City city; }
class BuildingFundament {}
class Building {
    public Building asset=>this;
    public bool flora,build_road_to=true;
    public long id;
    public WorldTile current_tile;
    public BuildingFundament fundament=new();
    public City city=>current_tile.zone.city;
    public bool isUsable()=>true;
    public bool isOnRemove()=>false;
    public bool isRuin()=>false;
}
static class RoadConstruction {
    public static bool IsRoad(WorldTile t)=>t?.Type.road==true;
    public static bool CanLay(WorldTile t)=>RailTrackRoutePlanner.IsSafeGround(t);
    public static bool CoversDestination(WorldTile t, Building b)=>false;
    public static IEnumerable<(WorldTile,WorldTile)> Frontages(Building b)=>Frontages(b.current_tile,b.fundament);
    public static IEnumerable<(WorldTile,WorldTile)> Frontages(WorldTile t,BuildingFundament f){
        yield return (t,t);
    }
}
static class RailTrackRoutePlanner { public static bool IsSafeGround(WorldTile t)=>t?.main_type.ground==true; }
static class CitySurfaceSystem {
    const int BrickHallLevel=3, AsphaltHallLevel=4;
    static int CompletedHallLevel(City city)=>city?.level??0;
    public static bool IsCenter(WorldTile t)=>true;
    // GRADE
}
static class IntercityRoads { public static bool MaintainsRoad(WorldTile t)=>false; }
static class WagonTransportSystem { public static bool MaintainsRoad(WorldTile t)=>false; }
enum TileLayerType { Ground, Ocean }
class TileIsland {}
class MapRegion { public int id; public TileLayerType type; public TileIsland island = new(); }
class WorldTile {
    public int x,y,id;
    public int tile_id=>id;
    public Zone zone=new();
    public List<WorldTile> neighboursAll=>neighbours;
    public MapRegion region=new();
    public List<WorldTile> neighbours=new();
    public object data=>this;
    public TileTypeBase main_type = new();
    public TopTileType top_type;
    public TileTypeBase Type=>top_type??main_type;
    public Building building;
    public WorldTile tile_left,tile_right,tile_up,tile_down;
    public bool isOnFire()=>false;
    public bool isTemporaryFrozen()=>false;
    public void setTopTileType(TopTileType t){top_type=t;}
}
static class MapAction { public static void checkTileState(WorldTile t, TileTypeBase b, bool force){} }
static class WaterConnectivityUpdater { public static void RequestRebuild(){} }
static class RailwayCrossing { public static bool CanStep(WorldTile a,WorldTile b)=>true; }
enum MovementMethod { Swim, Walk }
class MovementProfile { public bool IsBoat, IgnoreBlocks, IsFlying, AllowLava, IsFireImmune, IsWaterCreature, PreferWater; }
class PathRequest { public PathRequest SearchRules=>this; public bool HardBlockTerrain; }
public static class Replay {
    // CHECKS
    static void Check(bool value,string name){if(!value) throw new Exception(name);}
    static WorldTile Water() => new(){main_type=new(){ocean=true,liquid=true},region=new(){type=TileLayerType.Ocean}};
    static void Link(WorldTile a,WorldTile b){a.neighbours.Add(b);b.neighbours.Add(a);}
    // 两岸的街道互不连通，模拟同城建筑接入对岸主街。
    static void CheckStreet(List<WorldTile> line,BridgeGrade grade){
        var city=new City{level=grade==BridgeGrade.Wood?2:grade==BridgeGrade.Stone?3:4};
        Check(CitySurfaceSystem.BridgeFor(city)==grade,"城内按政厅等级选材");
        Check(CitySurfaceSystem.BridgeFor(new City(),city)==grade,"城际按较高等级选材");
        foreach(var t in line) t.zone.city=city;
        var a=new Building{id=1,current_tile=line.First()};
        var b=new Building{id=2,current_tile=line.Last()};
        a.current_tile.top_type=b.current_tile.top_type=new(){ground=true,road=true};
        var route=new List<WorldTile>();
        void Search(bool pave){
            foreach(var step in CityStreetPlanner.Search(a,city,new[]{b.current_tile},pave,route)){}
        }
        bool fits=line.Count-2<=(int)grade;
        Search(false);
        Check(route.Count==0,"只查旧路不能踏水");
        Search(true);
        Check(fits ? route.SequenceEqual(line) : route.Count==0,"城内街道按跨度选线");
        Check(!line.Any(RoadBridge.IsDeck),"选线不施工");
        if(fits){
            line[1].zone.city=new City();
            Check(!CityStreetPlanner.TryConnect(a,b,city,route,true),"禁止穿过其他城镇");
            line[1].zone.city=city;
            b.current_tile.building=new Building();
            Check(!CityStreetPlanner.TryConnect(a,b,city,route,true),"桥头被占时取消施工");
            b.current_tile.building=null;
            city.roads=false;
            Check(!CityStreetPlanner.TryConnect(a,b,city,route,true),"未解锁道路不能架桥");
            city.roads=true;
            Check(!line.Any(RoadBridge.IsDeck),"复查失败不留半桥");
            Check(CityStreetPlanner.TryConnect(a,b,city,route,true),"同城跨河修桥");
            Check(line[1].top_type==RoadBridge.Deck(grade,line[1].y==0),"城内桥面材料");
            Check(line.All(CityStreetPlanner.IsPassableRoad),"桥面不再交给工人铺土路");
            Search(false);
            Check(route.Count>0 && CityStreetPlanner.TryConnect(a,b,city,route,false),"旧桥可复用");
            var deck=line[1];
            var side=new WorldTile{x=deck.x+(deck.y==0?0:1),y=deck.y+(deck.x==0?0:1),
                main_type=new(){ground=true},zone=new(){city=city}};
            Link(side,deck);
            var house=new Building{id=3,current_tile=side};
            Check(!CityStreetPlanner.Approaches(house,city).Contains(deck),"不能从桥侧接入");
            foreach(var step in CityStreetPlanner.Search(house,city,new[]{b.current_tile},true,route)){}
            Check(route.Count==0,"不能从侧面接路上桥");
            RoadBridge.Erase(line[1],null);
        }
        a.current_tile.top_type=b.current_tile.top_type=null;
    }
    static void CheckChannels(){
        // 连续两座桥，中间河段的不同区域属于同一片水域，旁边的陆地和池塘不相通。
        var a=Water();var b=Water();var c=Water();var d=Water();var pond=Water();
        c.region.island=b.region.island;
        var bank=new WorldTile{main_type=new(){ground=true}};
        var first=Water();var second=Water();
        first.setTopTileType(TopTileTypes.BridgeHorizontal);
        second.setTopTileType(TopTileTypes.BridgeVertical);
        first.region=second.region=bank.region;
        Link(a,first);Link(first,b);Link(c,second);Link(second,d);
        Link(bank,first);Link(bank,pond);
        var channels=BridgeWaterways.Build(new[]{first,second});
        Check(channels.Connected(a,d)&&channels.Connected(d,a),"连续两座桥双向通航");
        Check(channels.Connected(first,d)&&channels.Connected(second,a),"桥下选港");
        Check(!channels.Connected(first,bank)&&!channels.Connected(pond,a),"不得借陆地连通");
        second.setTopTileType(null);
        second.region=c.region;d.region.island=c.region.island;
        Check(BridgeWaterways.Build(new[]{first}).Connected(a,d),"拆桥恢复明水");
        first.main_type=bank.main_type;
        channels=BridgeWaterways.Build(Array.Empty<WorldTile>());
        Check(!channels.Connected(a,d)&&!channels.Connected(first,a),"断流后取消航路");
    }
    static void CheckWideBridges(){
        foreach(BridgeGrade grade in new[]{BridgeGrade.Stone,BridgeGrade.Steel}){
            int width=3, n=3;
            var cells=new Dictionary<(int x,int y),WorldTile>();
            for(int x=0;x<n+2;x++) for(int y=0;y<width;y++)
                cells[(x,y)]=new WorldTile{x=x,y=y,main_type=new(){ground=x==0||x==n+1,ocean=x>0&&x<n+1,liquid=x>0&&x<n+1}};
            foreach(var pair in cells){
                if(cells.TryGetValue((pair.Key.x+1,pair.Key.y),out var right)){pair.Value.tile_right=right;right.tile_left=pair.Value;Link(pair.Value,right);}
                if(cells.TryGetValue((pair.Key.x,pair.Key.y+1),out var up)){pair.Value.tile_up=up;up.tile_down=pair.Value;Link(pair.Value,up);}
            }
            var click=cells[(1,0)];
            Check(RoadBridge.Paint(click,grade),"宽桥施工");
            Check(cells.Values.Count(t=>RoadBridge.IsDeck(t))==n*RoadBridge.Width(grade),"宽桥格数");
            Check(cells.Values.Where(t=>RoadBridge.IsDeck(t)).All(t=>RoadBridge.IsHorizontal(t.top_type)),"宽桥方向");
            Check(cells[(1,0)].top_type==RoadBridge.EdgeDeck(grade,true,true,false),"下侧护栏");
            Check(cells[(1,RoadBridge.Width(grade)-1)].top_type==RoadBridge.EdgeDeck(grade,true,false,true),"上侧护栏");
            Check(RoadBridge.Erase(click,null),"宽桥拆除");
            Check(cells.Values.All(t=>t.top_type==null),"宽桥恢复水道");
            // 木桥升级时应在相邻水排上扩成石桥，再扩成钢桥。
            Check(RoadBridge.Paint(click,BridgeGrade.Wood),"木桥底排");
            Check(RoadBridge.Paint(click,BridgeGrade.Stone),"木桥扩石桥");
            Check(cells.Values.Count(t=>RoadBridge.IsDeck(t)&&RoadBridge.IsHorizontal(t.top_type))==n*2,$"石桥两格宽 {cells.Values.Count(t=>RoadBridge.IsDeck(t)&&RoadBridge.IsHorizontal(t.top_type))}");
            Check(RoadBridge.Paint(click,BridgeGrade.Steel),"石桥扩钢桥");
            Check(cells.Values.Count(t=>RoadBridge.IsDeck(t)&&RoadBridge.IsHorizontal(t.top_type))==n*3,"钢桥三格宽");
            RoadBridge.Erase(click,null);
        }
    }
    public static int Run() {
        Check((int)BridgeGrade.Wood==4 && (int)BridgeGrade.Stone==8 && (int)BridgeGrade.Steel==16,"木石钢跨度");
        float Speed(BridgeGrade g)=>g==BridgeGrade.Wood?RoadTravelSpeed.Dirt:g==BridgeGrade.Stone?RoadTravelSpeed.Brick:RoadTravelSpeed.Asphalt;
        foreach(BridgeGrade g in Enum.GetValues(typeof(BridgeGrade)))
        foreach(bool h in new[]{true,false}) RoadTravelSpeed.RegisterBridge(RoadBridge.Deck(g,h),Speed(g));
        CheckChannels();
        CheckWideBridges();
        int count=0;
        foreach(BridgeGrade grade in Enum.GetValues(typeof(BridgeGrade)))
        foreach(bool horizontal in new[]{true,false})
        for(int n=1;n<=(int)grade+1;n++)
        for(int at=1;at<=n;at++){
            var line=new List<WorldTile>();
            for(int i=0;i<n+2;i++){
                bool bank=i==0||i==n+1;
                var t=new WorldTile{x=horizontal?i:0,y=horizontal?0:i,main_type=new(){ground=bank,ocean=!bank,liquid=!bank}};
                if(i>0){
                    if(horizontal){line[i-1].tile_right=t;t.tile_left=line[i-1];}
                    else{line[i-1].tile_up=t;t.tile_down=line[i-1];}
                }
                line.Add(t);
            }
            if(at==1){
                for(int i=1;i<line.Count;i++) Link(line[i-1],line[i]);
                if(grade==BridgeGrade.Wood) CheckStreet(line,grade);
                foreach(var t in line) t.neighbours.Clear();
            }
            var clicked=line[at];
            bool fits=grade==BridgeGrade.Wood && n<=(int)grade;
            Check(RoadBridge.Paint(clicked,grade)==fits,"手动跨度");
            if(fits){
                Check(RoadBridge.IsHorizontal(clicked.top_type)==horizontal,"桥向");
                Check(RoadTravelSpeed.SurfaceMultiplier(clicked.Type)==Speed(grade),"桥面速度");
                var before=Water();var after=Water();
                for(int i=1;i<=n;i++){
                    line[i].region=line[0].region;
                    Link(line[i-1],line[i]);
                }
                Link(line[1],before);Link(line[n],after);
                var routes=BridgeWaterways.Build(line.GetRange(1,n));
                Check(routes.Connected(before,after)&&routes.Connected(after,before),"桥两侧选港");
                Check(routes.Exits(before.region).Contains(after.region),"渔船可巡航至桥另一侧");
                Check(routes.Connected(clicked,before)&&!routes.Connected(clicked,line[0]),"桥下不靠陆地");
            }
            foreach(var t in line){
                var snap=PathTileSnapshot.Capture(t);
                var boat=new MovementProfile{IsBoat=true};
                var foot=new MovementProfile();
                Check(CanSearchTile(snap,boat,new PathRequest())==t.main_type.ocean,"船只航路");
                if(snap.IsRoad) {
                    Check(CanSearchTile(snap,foot,new PathRequest{HardBlockTerrain=true}),"步行寻路");
                    Check(DecideMethod(snap,foot)==MovementMethod.Walk && DecideMethod(snap,boat)==MovementMethod.Swim,"桥上步行与桥下航行");
                }
                if(t.main_type.ground) Check(!snap.Navigable && !snap.IsRoad,"不得填岸");
                else if(fits) Check(snap.Navigable && snap.IsRoad && !snap.Liquid && !snap.Ocean && !snap.Block,"人船通行");
                else Check(!snap.IsRoad && snap.Liquid,"超长拒绝");
            }
            Check(RoadBridge.Erase(clicked,null)==fits,"拆桥");
            Check(line.TrueForAll(t=>t.top_type==null),"恢复水道");
            line.Reverse();
            Check(RoadBridge.BuildRoute(line,grade)==fits,"反向自动架桥");
            // 这一组是单排河道，石桥和钢桥需要额外的并行水排，宽桥由专门的二维检查覆盖。
            RoadBridge.Erase(clicked,null);
            line[1].building=new();
            Check(!RoadBridge.Paint(clicked,grade),"保护码头");
            line[1].building=null;
            line[0].main_type.ground=false;
            Check(!RoadBridge.Paint(clicked,grade),"缺岸");
            count++;
        }
        return count;
    }
}
'@
Add-Type -TypeDefinition ($stub.Replace('// GRADE',$gradeRule).Replace('// CHECKS', ($checks -join "`n")) + "`n" + $streets + "`n" + $queue + "`n" + $bridge + "`n" + $channels + "`n" + $speed + "}`n" + $grid) -IgnoreWarnings -WarningAction SilentlyContinue
Write-Output ("通过 {0} 组桥梁测试" -f [Checks.Bridges.Replay]::Run())
