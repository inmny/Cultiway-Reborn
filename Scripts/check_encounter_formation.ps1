# 在小地图上直接执行遭遇和排阵代码，不操作运行中的游戏。
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Source/Content/VillageMilitary'
function Read-EncounterClass([string]$file) {
    return (Get-Content -LiteralPath (Join-Path $root "$file.cs") -Raw).Split('namespace Cultiway.Content.VillageMilitary;')[-1]
}
$deploy = Read-EncounterClass 'BattleDeployment'
$members = $deploy.Substring($deploy.IndexOf('internal static IEnumerable<(long'))
$members = $members.Substring(0,$members.IndexOf('///'))
$pack = $deploy.Substring($deploy.IndexOf('internal static void PackArmy'))
$pack = $pack.Substring(0,$pack.IndexOf('///'))
$planner = Read-EncounterClass 'VillageRectangularFormationPlanner'
$orient = $planner.Substring($planner.IndexOf('public static Vector2Int Orient'))
$source = @'
using System;
using System.Collections.Generic;
using System.Linq;
record struct Vector2(int x,int y);
record struct Vector2Int(int x,int y)
{
    public static Vector2Int up=>new(0,1);
    public static Vector2Int operator -(Vector2Int p)=>new(-p.x,-p.y);
    public static Vector2Int operator +(Vector2Int p,Vector2Int q)=>new(p.x+q.x,p.y+q.y);
    public static Vector2Int operator *(Vector2Int p,int d)=>new(p.x*d,p.y*d);
}
class Mathf { public static int CeilToInt(float v)=>(int)Math.Ceiling(v); }
class Surface { public bool wall; }
class TopTileTypes { public static Surface TrainTrack=new(); }
class WorldTile(int x,int y) {
    public int x=x,y=y;
    public Surface top_type;
    public bool isSameIsland(WorldTile t)=>true;
}
class World {
    public static World world;
    public World units=>this;
    public Dictionary<long,Actor> roster=new();
    public Dictionary<int,WorldTile> tiles_list=new();
    public Actor get(long id)=>roster[id];
    public double now;
    public double getCurWorldTime()=>now;
    public WorldTile GetTile(int x,int y) {
        int id=y*1000+x;
        if(!tiles_list.ContainsKey(id)) tiles_list[id]=new WorldTile(x,y);
        return tiles_list[id];
    }
}
class Actor {
    public long id;
    public City city;
    public object army=>city.army; public object profession_asset=>this;
    public City kingdom=>city;
    public WorldTile current_tile;
    public bool warrior=true,is_inside_boat;
    public bool isWarrior()=>warrior;
    public bool isAlive()=>true;
    public bool isInsideSomething()=>false;
}
class City {
    public object army=>this;
    public City kingdom=>this;
    public bool isEnemy(City other)=>other!=this;
    public long id=1;
}
class CombatWorldService { public static bool IsGroupHostileTarget(Actor a, Actor b)=>a.city!=b.city; }
class ControlledTaskOrderService { public static bool TryGetActiveOrderId(long id,out long order){order=0;return false;} }
class ControllableUnit { public static bool isControllingUnit(Actor a)=>false; }
class Toolbox { public static int SquaredDistTile(WorldTile a,WorldTile b)=>(a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y); }
class VillageMilitaryService {
    public static VillageMilitaryData data;
    public static VillageMilitaryData FindCachedState(long id)=>data;
}
enum CombatDirective { Attack,Retreat }
enum SquadDuty { Line,Mobile,Ranged,Special }
class VillageSquad {
    public WorldTile Response;
    public Dictionary<long,int> Members=new();
    public Dictionary<long,int[]> Positions=new();
    public long DutyLeader;
    public SquadDuty Duty;
    public VillageSquad Battle=>this;
    public float Morale=1;
    public bool Manual=>Positions.Count>0;
    public bool Routed;
    public VillageMilitaryActivities.Encounter Contact;
}
class VillageMilitaryData {
    public bool DistrictArmy;
    public Dictionary<long,VillageSquad> Memberships=new();
    public List<VillageSquad> Squads=new();
    public Dictionary<long,VillageMilitaryData> Posts=new();
    public VillageMilitaryData Policy=>this;
    public int OrderRevision, SquadSize=6,Cells=1;
    public BattleShape Shape;
    public object CustomFormation=>null;
}
class CustomBattleGrid { public static void Pack(params object[] args)=>throw new Exception(); }
public static partial class VillageMilitaryActivities {
    static bool National(City city,VillageMilitaryData data)=>false;
    static bool retreat;
    static bool TryGetExplicitOrder(City city,out (CombatDirective directive,long t) order){
        order=(CombatDirective.Retreat,0); return retreat;
    }
    public static int Test(){
        int passed=0;
        void Check(bool ok,string reason){if(!ok) throw new Exception(reason);passed++;}
        foreach(var dir in new[]{(1,0),(-1,0),(0,1),(0,-1)})
        foreach(BattleShape shape in Enum.GetValues(typeof(BattleShape))){
            var w=World.world=new World();
            var c=new City();
            var d=VillageMilitaryService.data=new VillageMilitaryData{Shape=shape};
            for(int i=0;i<3;i++){
                var team=new VillageSquad{DutyLeader=i*6+1};
                d.Squads.Add(team);
                for(int j=0;j<6;j++){
                    int id=i*6+j+1;
                    team.Members.Add(id,j);
                    d.Memberships.Add(id,team);
                    w.roster.Add(id,new Actor{id=id,city=c,current_tile=w.GetTile(i==2?150:100,100)});
                }
            }
            d.Posts[1]=new VillageMilitaryData{Cells=4};
            d.Posts[2]=new VillageMilitaryData{Cells=2};
            var enemy=new Actor{city=new City(),current_tile=w.GetTile(100+dir.Item1*18,100+dir.Item2*18),warrior=false};
            var first=w.get(1);
            Check(EncounterPosition(first,enemy)==null && d.Squads[0].Contact==null,"平民误触发");
            enemy.warrior=true;
            var start=EncounterPosition(first,enemy);
            var contact=d.Squads[0].Contact;
            Check(start!=null && contact!=null && contact==d.Squads[1].Contact && d.Squads[2].Contact==null,"就地协同");
            var second=new Actor{city=enemy.city,current_tile=w.GetTile(160,100)};
            Check(EncounterPosition(w.get(13),second)!=null && d.Squads[2].Contact!=contact,"两地接敌");
            var slots=Enumerable.Range(1,12).Select(i=>contact.Slot(w.get(i),0)).ToArray();
            Check(slots.Distinct().Count()==12,"重叠");
            for(int i=0;i<12;i++) w.get(i+1).current_tile=slots[i];
            w.now=.6;
            var next=EncounterPosition(first,enemy);
            Check(next.x==start.x+dir.Item1 && next.y==start.y+dir.Item2,"推进方向");
            Check(Enumerable.Range(1,12).All(i=>contact.Slot(w.get(i),.6)==w.GetTile(slots[i-1].x+dir.Item1,slots[i-1].y+dir.Item2)),"整体移动");
            var close=new Actor{city=enemy.city,current_tile=first.current_tile};
            Check(EncounterPosition(first,close)==null && EncounterPosition(w.get(9),enemy)!=null,"前排接战和后排归位");
            d.Squads[0].Morale=0;
            Check(EncounterPosition(w.get(6),enemy)==null,"低士气队尾");
            d.Squads[0].Routed=true;
            Check(EncounterPosition(first,enemy)==null,"溃散");
            d.Squads[0].Routed=false;
            retreat=true;
            Check(EncounterPosition(first,enemy)==null,"撤退");
            retreat=false;
            d.Squads[0].Positions[first.id]=new[]{100100};
            Check(EncounterPosition(first,enemy)==w.GetTile(100,100),"手动接管");
            Check(!contact.Active(c,4),"脱离接触");
            d.OrderRevision++;
            Check(!contact.Active(c,1),"换令");
            d.Squads[0].Positions.Clear();
            d.Squads[0].Morale=1;
            for(int i=0;i<12;i++) w.get(i+1).current_tile=w.GetTile(100,100);
            w.now=10;
            start=EncounterPosition(first,enemy);
            contact=d.Squads[0].Contact;
            for(int i=0;i<12;i++) w.get(i+1).current_tile=w.GetTile(91,91);
            w.now=12;
            Check(EncounterPosition(first,enemy)==start,"未集齐提前推进");
            var blocked=contact.Slot(w.get(9),12);
            w.GetTile(blocked.x+dir.Item1,blocked.y+dir.Item2).top_type=TopTileTypes.TrainTrack;
            w.now=13;
            next=EncounterPosition(first,enemy);
            Check(next!=null && next!=start,"集结超时未放行");
            Check(contact.Slot(w.get(9),13)==null,"推进占用铁轨");
            w.now=14;
            Check(EncounterPosition(first,enemy)==next,"掉队时仍然前推");
            w.now=16;
            Check(EncounterPosition(first,enemy)==next,"阵位未保持");
            w.now=18;
            EncounterPosition(first,enemy);
            w.now=20;
            Check(EncounterPosition(first,enemy)==null,"地形受阻后未恢复个人战斗");
        }
        return passed;
    }
}
static class BattleDeployment {
    public static bool Open(WorldTile a,WorldTile b)=>a!=null;
'@
Add-Type -TypeDefinition ($source + $members + $pack + '} static class VillageRectangularFormationPlanner {' +
    $orient + (Read-EncounterClass 'BattleGrid') + (Read-EncounterClass 'VillageMilitaryActivities.Encounter')) -CompilerOptions '/nowarn:0649'
Write-Output ("通过 {0} 项接敌检查" -f [VillageMilitaryActivities]::Test())
