# 在模拟城墙上运行实际的分兵、落脚点和战斗候选选择代码。
$ErrorActionPreference = 'Stop'
$content = Get-Content -Raw -LiteralPath "$PSScriptRoot/../Source/Content/VillageMilitary/VillageMilitaryActivities.Towers.cs"
$combat = Get-Content -Raw -LiteralPath "$PSScriptRoot/../Source/Core/Combat/Tactical/CombatWorldService.cs"
$start = $combat.IndexOf('private static int IncludePriorityBuilding(')
$priority = $combat.Substring($start, $combat.IndexOf('private static CombatPlanningSnapshot BuildSnapshot(', $start) - $start)
$mock = @'
using System;
using System.Collections.Generic;
using System.Linq;
namespace TowerChecks {
class Kingdom {
    public bool war=true;
    public bool isEnemy(Kingdom k)=>war && k!=this;
}
class Zone { public City city; }
class City {
    public long id;
    public Kingdom kingdom=new();
    public Army army=new();
    public Zone target_attack_zone;
    public List<Building> towers=new();
    public List<Building> getBuildingListOfType(string type)=>type=="type_watch_tower"?towers:null;
}
class Army { public List<Actor> units=new(); public Actor getCaptain()=>units[0]; }
class Region { public object island=1; }
class WorldTile(int x,int y) {
    public int x=x,y=y;
    public Zone zone=new();
    public Region region=new();
    public Asset top_type=new();
    public Building building;
    public bool isSameIsland(WorldTile t)=>Equals(region.island,t.region.island);
}
class World {
    public static World world=new();
    public double now;
    public double getCurWorldTime()=>now;
    public Dictionary<(int,int),WorldTile> map=new();
    public WorldTile GetTile(int x,int y)=>map.TryGetValue((x,y),out var t)?t:null;
}
class RailTrackRoutePlanner { public static bool IsSafeGround(WorldTile t)=>t!=null; }
class Toolbox { public static int SquaredDistTile(WorldTile a,WorldTile b)=>(a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y); }
class Asset { public bool can_attack_buildings=true,flora,wall; public string type="type_watch_tower"; }
class BaseSimObject {
    public long id;
    public Kingdom kingdom;
    public City city;
    public WorldTile current_tile;
    public Asset asset=new();
    public Actor a=>this as Actor;
    public bool isActor()=>this is Actor;
}
class Building:BaseSimObject {
    public bool removed,construction;
    public int hp=100;
    public long getID()=>id;
    public int getHealth()=>hp;
    public bool isOnRemove()=>removed;
    public bool isUnderConstruction()=>construction;
    public bool isAlive()=>hp>0;
}
class Actor:BaseSimObject {
    public Army army;
    public object profession_asset=new();
    public bool ignored,controlled;
    public bool isWarrior()=>true;
    public bool shouldIgnoreTarget(Building b)=>ignored;
    public double distanceToObjectTarget(BaseSimObject e)=>Math.Sqrt(Toolbox.SquaredDistTile(current_tile,e.current_tile));
}
class Squad {
    public Squad Battle=>this;
    public bool Manual,Routed;
    public Squad Contact;
    public bool Active(City c,double now)=>true;
}
class VillageMilitaryData {
    public VillageMilitaryActivities.TowerParty TowerParty;
    public long AttackAssemblyId;
    public Dictionary<long,Squad> Memberships=new();
}
class VillageMilitaryService {
    public static VillageMilitaryData data=new();
    public static VillageMilitaryData FindCachedState(long id)=>data;
}
class CombatWorldService {
    public static bool CanDamageTarget(Actor a,Building b)=>a.kingdom.isEnemy(b.kingdom);
'@
$cases = @'
    public static int Pick(Actor a,Building b,List<BaseSimObject> list)=>IncludePriorityBuilding(a,b,list,2);
}
public static partial class VillageMilitaryActivities {
    static bool attack=true;
    static bool IsAttackOrder(City c)=>attack;
    static bool Eligible(Actor a,City home,bool ordered,WorldTile t)=>a.army==home.army && !a.controlled;
    public static int Run() {
        int passed=0;
        void Check(bool valid,string message){if(!valid) throw new Exception(message); passed++;}
        var d=VillageMilitaryService.data;
        var w=World.world;
        var city=new City();
        var home=new City{target_attack_zone=new Zone{city=city}};
        for(int x=0;x<=80;x++) w.map[(x,0)]=new WorldTile(x,0){zone=home.target_attack_zone};
        Building Tower(int x) {
            var t=w.GetTile(x,0);
            t.region.island=2; t.top_type.wall=true;
            var b=new Building{city=city,kingdom=city.kingdom,current_tile=t,id=x};
            t.building=b;city.towers.Add(b);return b;
        }
        var unfinished=Tower(10);unfinished.construction=true;
        var wrong=Tower(11);wrong.asset.type="type_house";
        var separate=Tower(16);
        for(int i=13;i<=19;i++) w.GetTile(i,0).region.island=2;
        var first=Tower(22);var second=Tower(80);
        var army=home.army.units;
        for(int i=0;i<14;i++) {
            army.Add(new Actor{id=i,city=home,army=home.army,kingdom=home.kingdom,current_tile=new WorldTile(i,0)});
            d.Memberships[i]=new Squad();
        }
        void Update()=>UpdateTowerParty(home,d);
        Update();Check(d.TowerParty==null,"未进城就清塔");
        foreach(var a in army) a.current_tile=w.GetTile((int)a.id%9,0);
        d.AttackAssemblyId=1;Update();Check(d.TowerParty==null,"打断集结");
        d.AttackAssemblyId=0;Update();
        Check(d.TowerParty.Tower==first && d.TowerParty.Approach.x==21,"未找到可达墙塔");
        Check(army.Count(a=>TowerTarget(a)==first)==7 && TowerTarget(army[0])==null,"未保留占领人员");
        var soldier=army.First(a=>TowerTarget(a)!=null);
        var squad=d.Memberships[soldier.id];
        squad.Manual=true;Check(TowerTarget(soldier)==null,"接管");squad.Manual=false;
        squad.Contact=squad;Check(TowerTarget(soldier)==null,"接敌");squad.Contact=null;
        squad.Routed=true;Check(TowerTarget(soldier)==null,"溃退");squad.Routed=false;
        soldier.controlled=true;Check(TowerTarget(soldier)==null,"直接控制");soldier.controlled=false;
        soldier.ignored=true;Check(TowerTarget(soldier)==null,"忽略目标");soldier.ignored=false;
        attack=false;Check(TowerTarget(soldier)==null,"撤军");attack=true;
        home.kingdom.war=false;Check(TowerTarget(soldier)==null,"停战");home.kingdom.war=true;
        var list=new List<BaseSimObject>();
        int Pick()=>CombatWorldService.Pick(soldier,first,list);
        Check(Pick()==0 && list[0]==first,"附近无敌时漏塔");
        Check(Pick()==0 && list.Count==1,"重复加入");
        var guard=new Actor{current_tile=soldier.current_tile};list.Add(guard);
        Check(Pick()==-1,"没有优先迎敌");
        guard.current_tile=second.current_tile;list[0]=second;
        Check(Pick()==1 && list.Count==2 && list[1]==first,"候选已满时漏塔");
        w.now=10;first.hp--;Update();w.now=14;Update();
        Check(d.TowerParty.Tower==first,"正在受损的塔被放弃");
        w.now=23;Update();Check(d.TowerParty.Tower==second,"清塔无进展时未绕过");
        w.now=39;second.removed=true;Update();Check(d.TowerParty.Tower==first,"未重新尝试");
        first.hp=0;Check(TowerTarget(soldier)==null,"已摧毁仍追击");
        Update();Check(d.TowerParty.Members.Count==0,"未回归占领");
        second.removed=false;Update();Check(d.TowerParty.Tower==second,"未转向下一座塔");
        city.kingdom=home.kingdom;Check(TowerTarget(soldier)==null,"城市易主");
        Update();Check(d.TowerParty==null,"易主后仍保留任务");
        return passed;
    }
}
'@
Add-Type -TypeDefinition ($mock + $priority + $cases + $content.Split('namespace Cultiway.Content.VillageMilitary;')[-1] + '}') -CompilerOptions '/nowarn:0649'
Write-Output ("通过 {0} 项入城清塔检查" -f [TowerChecks.VillageMilitaryActivities]::Run())
