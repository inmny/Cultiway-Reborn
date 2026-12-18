# 在独立水道上用真实架桥、拆桥和通行判断检查各个跨度，不读写游戏。
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Source'
$bridge = (Get-Content "$root/Content/RoadBridge.cs" -Raw).Split('namespace Cultiway.Content;')[-1]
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
using System.Collections.Generic;
namespace Checks.Bridges;
class TileTypeBase {
    public bool ocean,liquid,lava,block,damage_units,ground,mountains,summit,wall,road;
    public float walk_multiplier,damage;
}
class TopTileType : TileTypeBase { public HashSet<WorldTile> hashset = new(); }
class TopTileTypes {
    public static TopTileType BridgeHorizontal = new(){road=true,ground=true}, BridgeVertical = new(){road=true,ground=true};
}
class Building { public Building asset=>this; public bool flora; }
enum TileLayerType { Ground, Ocean }
class TileIsland {}
class MapRegion { public int id; public TileLayerType type; public TileIsland island = new(); }
class WorldTile {
    public int x,y,id;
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
    public static int Run() {
        RoadTravelSpeed.RegisterBridge(TopTileTypes.BridgeHorizontal);
        RoadTravelSpeed.RegisterBridge(TopTileTypes.BridgeVertical);
        CheckChannels();
        int count=0;
        foreach(bool horizontal in new[]{true,false})
        for(int n=1;n<=7;n++)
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
            var clicked=line[at];
            Check(RoadBridge.Paint(clicked,null)==(n<=4),"手动跨度");
            if(n<=4){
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
                else if(n<=4) Check(snap.Navigable && snap.IsRoad && !snap.Liquid && !snap.Ocean && !snap.Block,"人船通行");
                else Check(!snap.IsRoad && snap.Liquid,"超长拒绝");
            }
            Check(RoadBridge.Erase(clicked,null)==(n<=4),"拆桥");
            Check(line.TrueForAll(t=>t.top_type==null),"恢复水道");
            line.Reverse();
            Check(RoadBridge.BuildRoute(line)==(n<=4),"反向自动架桥");
            RoadBridge.Erase(clicked,null);
            line[1].building=new();
            Check(!RoadBridge.Paint(clicked,null),"保护码头");
            line[1].building=null;
            line[0].main_type.ground=false;
            Check(!RoadBridge.Paint(clicked,null),"缺岸");
            count++;
        }
        return count;
    }
}
'@
Add-Type -TypeDefinition ($stub.Replace('// CHECKS', ($checks -join "`n")) + "`n" + $bridge + "`n" + $channels + "`n" + $speed + "}`n" + $grid) -IgnoreWarnings -WarningAction SilentlyContinue
Write-Output ("通过 {0} 组桥梁测试" -f [Checks.Bridges.Replay]::Run())
