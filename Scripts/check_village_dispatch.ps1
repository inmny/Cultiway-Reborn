# 用当前调度源码在小地图上验证救火名额、执勤地点和到岗计时，不操作游戏进程。
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Source/Content'
$fire = Get-Content "$root/VillageDuties/VillageFireResponse.cs" -Raw
$sites = Get-Content "$root/VillageMilitary/DutySites.cs" -Raw
$actions = Get-Content "$root/VillageMilitary/VillageMilitaryActivities.cs" -Raw
$shift = $actions.Substring($actions.IndexOf('private bool ShiftEnded('))
$shift = $shift.Substring(0,$shift.IndexOf('/// <inheritdoc'))
$source = @'
using System;
using System.Linq;
using System.Collections.Generic;
class WorldTile {
    public int x,y,tile_id;
    public (float x,float y) posV3 => (x,y);
    public TileZone zone;
    public Surface top_type;
    public Building building;
    public WorldTile[] neighbours = {};
    public bool isSameIsland(WorldTile t)=>true;
    public bool isOnFire()=>true;
}
class Building {
    public WorldTile current_tile;
    public Asset asset = new();
    public bool isUsable()=>true;
    public bool isUnderConstruction()=>false;
    public bool isAbandoned()=>false;
}
class Asset { public string type,id; public bool flora,is_fireman; }
class Surface { public bool wall; }
class TopTileTypes { public static Surface TrainTrack = new(); }
class TileZone { public int id; public City city; public WorldTile[] tiles; public WorldTile centerTile; public int fires; }
class City {
    public long id=1;
    public int population_adults=100;
    public City status=>this;
    public List<Actor> units = new();
    public List<Building> buildings = new();
    public List<TileZone> zones = new(),neighbour_zones = new(),border_zones = new();
    public bool isCityUnderDangerFire()=>true; // 模拟火已灭但原版统计还没刷新
    public WorldTile getTile()=>World.world.tiles_list[0];
}
class Actor {
    public City city;
    public long id;
    public WorldTile current_tile;
    public (float x,float y) current_position => current_tile.posV3;
    public bool isFighting()=>false;
    public Actor ai=>this;
    public Asset job,task,citizen_job;
    public int timer_action;
    public bool soldier;
    public bool isAdult()=>true;
    public bool hasStatus(string s)=>false;
    public bool isDecisionEnabled(int id)=>true;
    public bool isWarrior()=>soldier;
    public bool isCarryingResources()=>false;
    public void setDecisionCooldown(DecisionAsset d){}
    public void cancelAllBeh()=>task=null;
    public void setTask(string id)=>task=new Asset{id=id,is_fireman=true};
}
class World {
    public World zone_calculator=>this;
    public TileZone getZoneByID(int id)=>tiles_list[id].zone;
    public static World world=new();
    public World units=>this;
    public Actor get(long id)=>city.units.Single(a=>a.id==id);
    public City city=new();
    public WorldTile[] tiles_list;
    public WorldTile GetTile(int x,int y)=>tiles_list[x];
    public double getCurWorldTime()=>10;
}
class Toolbox {
    public static int SquaredDistTile(WorldTile a, WorldTile b)=>(a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y);
    public static float SquaredDistVec2Float((float x,float y) a,(float x,float y) b)=>
        (a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y);
}
class WorldBehaviourActionFire { public static int countFires(TileZone z)=>z.fires; }
class Plots { public static int[] GetWallFootprint(City c)=>new[]{65}; }
class CitySurfaceSystem { public static bool IsCenter(WorldTile t)=>t.x==66; }
class RailTrackRoutePlanner { public static bool IsSafeGround(WorldTile t)=>true; }
class Randy { public static int randomInt(int a,int b)=>0; }
class VillageMilitaryData {
    public bool DistrictArmy;
    public VillageMilitaryData Local=>this;
    public VillageMilitaryData Districts=>this;
    public int Id, Center;
    public List<int> Parts = new();
    public Dictionary<int,int> Guards = new();
    public Dictionary<int,VillageMilitaryData> Owners = new();
    public VillageMilitaryData Get(int id)=>Owners[id];
    public DutySites DutySites = new();
    public VillageFireResponse FireResponse;
    public Dictionary<long,VillageSquad> Memberships = new();
}
class VillageSquad {
    public VillageSquad Battle=>this;
    public bool Manual,Routed;
    public int ActivityId,Id,Routine,TargetTile,DutyLeader;
    public double NextRoutine;
}
class VillageMilitaryService {
    public static VillageMilitaryData data = new();
    public static VillageMilitaryData Get(City city)=>data;
    public static VillageMilitaryData FindCachedState(long id)=>data;
}
class VillageDutyService {
    public static bool IsResident(Actor a)=>true;
    public static bool CanChangeAssignment(Actor a)=>true;
}
class VillageMilitaryActivities { public static bool IsOrdered(City c)=>true; }
delegate bool DecisionAction(Actor actor);
class DecisionAsset { public int decision_index; public string id="put_out_fire"; public DecisionAction action_check_launch=a=>true; }
class AssetManager {
    public static AssetManager decisions_library=new();
    public DecisionAsset decision=new();
    public DecisionAsset get(string id)=>decision;
}
enum CoordinatedActivityStage { Running,Assembling }
class CoordinationUpdateContext {
    public CoordinationUpdateContext Controller=>this;
    public CoordinationUpdateContext View=>this;
    public CoordinatedActivityStage Stage;
    public bool MeetsReadinessRequirements;
    public double Now;
}
public class DispatchChecks {
    private double travelUntil=90;
    private List<WorldTile> patrolStops;
    private double patrolArrival = -1;
'@
$checks = @'
    public static int Run(){
        int passed=0;
        void Check(bool ok,string msg){ if(!ok) throw new Exception(msg); passed++; }
        var city=World.world.city;
        var zone=new TileZone {city=city,fires=1};
        city.zones.Add(zone);
        var tiles=World.world.tiles_list=Enumerable.Range(0,100).Select(x=>new WorldTile{x=x,tile_id=x,zone=zone}).ToArray();
        zone.tiles=new[]{tiles[10]};
        for(int i=1;i<=80;i++) city.units.Add(new Actor {id=i,city=city,current_tile=tiles[i],soldier=i==10});
        var data=VillageMilitaryService.data;
        VillageFireResponse.Init();
        var allow=AssetManager.decisions_library.decision.action_check_launch;
        int Active()=>city.units.Count(a=>a.task?.is_fireman==true);
        void Update(int tick,int fires){
            zone.fires=fires;
            VillageFireResponse.Update(city,data,tick);
        }
        World.world.get(11).citizen_job=new Asset();
        Update(1,1);
        Check(Active()==2 && allow(World.world.get(9)) && allow(World.world.get(8)), "小火就近派空闲居民");
        Check(city.units.Count(a=>allow(a))==2 && !allow(World.world.get(10)), "逐人决策超额或调用军人");
        Update(2,5);
        Check(Active()==4,"增援");
        Update(3,80);
        Check(Active()==16,"大火封顶");
        Update(4,1);
        Check(Active()==2,"火势减弱");
        Update(5,0);
        Check(Active()==0 && !city.units.Any(a=>allow(a)), "火灭撤回");
        Check(VillageFireResponse.Limit(50,12)==3, "小村留人");
        city.neighbour_zones.Add(new TileZone{fires=1,tiles=new[]{tiles[30]}});
        Update(6,0);
        Check(Active()==2 && allow(World.world.get(30)), "邻近无主地火情");
        var sites=new DutySites();
        city.buildings.Add(new Building{asset=new Asset{type="type_barracks"},current_tile=tiles[40]});
        city.buildings.Add(new Building{asset=new Asset{type="type_watch_tower"},current_tile=tiles[60]});
        tiles[65].top_type=new Surface{wall=true};
        tiles[65].neighbours=new[]{tiles[66]};
        city.border_zones.Add(new TileZone{centerTile=tiles[80]});
        var leader=World.world.get(10);
        var squad=new VillageSquad{DutyLeader=10,TargetTile=40,Id=2};
        int Site(int type){squad.Routine=type;return sites.Select(city,squad,leader).x;}
        Check(Site(0)==40,"军营操练");
        Check(Site(2)==60 && Site(2)==66,"哨塔和城门轮岗");
        Check(Site(1)==80 && Site(1)==60,"巡逻覆盖外围和门岗");
        var timing=new DispatchChecks();
        var ctx=new CoordinationUpdateContext{Now=45,MeetsReadinessRequirements=true};
        bool Done()=>timing.ShiftEnded(city,squad,ctx);
        Check(!Done() && squad.NextRoutine==0,"赶路不可提前轮换");
        leader.current_tile=tiles[40];
        ctx.MeetsReadinessRequirements=false;
        Check(!Done() && squad.NextRoutine==0,"未集齐不得计时");
        ctx.MeetsReadinessRequirements=true;
        for(int type=0;type<3;type++){
            var times=new HashSet<double>();
            for(int id=1;id<=11;id++){
                squad.Routine=type; squad.Id=id; squad.NextRoutine=0; ctx.Now=80;
                Check(!Done() && squad.NextRoutine>=104 && times.Add(squad.NextRoutine),"到岗后错峰计时");
                ctx.Now=squad.NextRoutine-.1;
                Check(!Done(),"提前结束");
                ctx.Now+=.1;
                Check(Done(),"按时结束");
            }
        }
        leader.current_tile=tiles[10]; squad.NextRoutine=0;ctx.Now=90;
        Check(Done(),"不可达时超时");
        timing=new DispatchChecks();
        for(int i=40;i<=47;i++) tiles[i].neighbours=new[]{tiles[i+1]};
        leader.current_tile=tiles[40]; squad.Routine=1; squad.NextRoutine=0;
        squad.TargetTile=40; ctx.Now=50;
        Check(!Done() && squad.TargetTile==40,"到岗先停留");
        ctx.Now=52;
        Check(!Done() && squad.TargetTile==40,"没有下一处边防岗时原地留守");
        timing=new DispatchChecks();
        city.border_zones.Add(zone);
        ctx.Now=53;
        Check(!Done() && squad.TargetTile==40,"边防岗不可跳过停留");
        ctx.Now=55;
        Check(!Done() && squad.TargetTile==48,"沿可达边界选择下一岗");
        return passed;
    }
}
'@
$classes = $fire.Substring($fire.IndexOf('internal sealed class VillageFireResponse')) +
    $sites.Substring($sites.IndexOf('internal sealed class DutySites'))
Add-Type -TypeDefinition ($source + $shift + $checks + $classes) -CompilerOptions '/nowarn:0649'
Write-Output ("通过 {0} 组村庄调度测试" -f [DispatchChecks]::Run())
