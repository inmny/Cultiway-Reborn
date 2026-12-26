# 使用正式分区与调度算法，在内存里模拟殖民地成长和跨村增援。
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Source/Content/Administration'
$rules = Get-Content -LiteralPath "$root/AdministrationRules.cs" -Raw
$planner = Get-Content -LiteralPath "$root/DistrictPlanner.cs" -Raw
$checks = @'
public static class AdministrationChecks
{
    static int passed;
    static void Check(bool ok,string reason) {
        if(!ok) throw new Exception(reason);
        passed++;
    }
    public static int Run() {
        var r=new AdministrationRules();
        var near=DistrictBlock.GrowthRank(1,0,32,true,1,true,true);
        Check(near.CompareTo(DistrictBlock.GrowthRank(2,0,64,true,3,true,true))<0,"跳过内圈空地");
        Check(near.CompareTo(DistrictBlock.GrowthRank(0,-1,31,true,3,true,true))<0,"半数陆地判定错误");
        Check(DistrictBlock.GrowthRank(-1,1,35,true,2,true,true).CompareTo(near)<0,"同圈未优先补凹口");
        Check(DistrictBlock.GrowthRank(0,-2,48,true,1,true,true).CompareTo(
            DistrictBlock.GrowthRank(1,0,48,false,2,true,true))<0,"未优先选择附近可建房土地");
        Check(DistrictBlock.GrowthRank(1,0,48,false,2,true,true).CompareTo(
            DistrictBlock.GrowthRank(3,0,64,true,1,true,true))<0,"为了建房跳过过多内圈土地");
        Check(near.CompareTo(DistrictBlock.GrowthRank(-1,0,32,true,1,true,true))==0,"方向影响选地");
        Check(DistrictBlock.GrowthRank(1,1,9,false,1,true,true,true,2).CompareTo(near)<0,"同圈海岸缺口未优先补齐");
        Check(DistrictBlock.GrowthRank(1,1,32,false,1,true,true,false,3).CompareTo(near)<0,"内侧三面接壤缺口被跳过");
        Check(DistrictBlock.GrowthRank(2,1,9,false,1,true,true,true,2).CompareTo(near)>0,"为沿海缺口跳过内圈有效土地");
        Check(DistrictBlock.GrowthRank(1,1,9,false,1,true,true,true,1).CompareTo(near)>0,"普通海岸挤占建房用地");
        Check(near.CompareTo(DistrictBlock.GrowthRank(1,0,32,true,1,false,true))<0,"忽略本地需求");
        Check(DistrictBlock.GrowthRank(1,0,32,true,1,false,true).CompareTo(
            DistrictBlock.GrowthRank(1,0,32,true,1,true,false))<0,"未照顾缺地村");
        int[] rows={0,0,0,254,254,254,254,254};
        Check(DistrictBlock.FitsHouse(rows,7,5) && !DistrictBlock.FitsHouse(rows,8,5),"未正确识别边角地基");
        rows[5]=127;
        Check(!DistrictBlock.FitsHouse(rows,7,5) && DistrictBlock.FitsHouse(rows,6,5),"错把错位空地当整块");
        rows[5]=0;
        Check(!DistrictBlock.FitsHouse(rows,3,3),"地基跨过断开的空地");
        Check(DistrictBlock.FitsHouse(Enumerable.Repeat(255,8).ToArray(),8,8),"未识别全空区块");
        var blocks=new Dictionary<int,DistrictBlock>();
        void Line(int count,int gap=-1) {
            blocks.Clear();
            for(int i=0;i<count;i++) {
                if(i==gap)continue;
                blocks[i]=new DistrictBlock { Id=i,X=i,Y=0,Residents=1,Built=true,Fire=false,Effective=true,Road=true,
                    Neighbours=new[]{i-1,i+1}.Where(j=>j>=0 && j<count && j!=gap).ToArray() };
            }
        }
        DistrictPlanner Planner(DistrictMap m)=>new DistrictPlanner(blocks,0,"江陵",r,m);
        void Organize(DistrictMap m,int leadership=0,long start=1){
            var planner=Planner(m);
            planner.Retain();
            planner.Organize(m.Areas.Where(a=>a.Level==0).SelectMany(a=>new[]{
                (start+10L*a.Id,a.Id,leadership),(start+10L*a.Id+1,a.Id,leadership)}));
            planner.Develop(m,1,true);
        }
        DistrictMap Villages(int n,int skill=0){
            Line(20*n);
            var m=new DistrictMap();
            for(int i=0;i<n;i++){
                var v=m.Found(20*i,"地名"+i);
                v.Parts.AddRange(Enumerable.Range(20*i+1,19));
            }
            Organize(m,skill);
            return m;
        }
        Check(r.Valid() && !r.Enabled && r.ColonyDistance==4 && r.Village==12 && r.VillageMaximum==40,"默认值不符");
        r.Enabled=true;
        Check(r.Copy().Enabled && !new AdministrationRules().Enabled,"手动启用未保留或影响新国家");
        Check(!r.Direct && !r.Flat && !r.Joint && r.Defence==DefenceAuthority.Village,"默认层级或防卫权限不符");
        var small=r.Copy();
        small.ColonyDistance=0;
        Check(!small.Valid() && !small.SamePlan(r),"殖民距离校验失效");
        small.ColonyDistance=7;
        Check(small.Valid() && !small.SameLand(r),"修改距离未生效");
        Check(!new AdministrationRules{Village=5,VillageMaximum=4}.Valid(),"村级上限无效");
        Check(!AdministrationRules.FarEnough(23,0) && !AdministrationRules.FarEnough(16,16) &&
              AdministrationRules.FarEnough(24,0) && AdministrationRules.FarEnough(0,-24),"篝火间距错误");
        var one=new DistrictMap();
        for(int n=1;n<=180;n++){
            Line(n);
            Organize(one);
            Check(one.Areas.Count==1 && one.Root().Parts.Count==n && one.Root().Id==1,"扩地切村 "+n);
            Check(Planner(one).Mature(one.Root())==(n>=12),"连片下限错误 "+n);
        }
        blocks[7].Fire=true;
        one.Locked.Add(37);
        Planner(one).Retain();
        Check(one.Root().Center==7 && one.Locked.Contains(37),"村火或锁定丢失");
        // 以下场景按玩家自定义的每村二十块测试。
        r.Village=20;
        Line(21,19);
        var m=new DistrictMap();
        var a=m.Found(0,"江陵");
        var b=m.Found(20,null,a.Id);
        Organize(m);
        Check(m.Areas.Count==2 && b.Parent==0 && m.AtLevel(b,1)==null,"未接壤提前升镇");
        Check(!Planner(m).Mature(a) && !Planner(m).Mature(b),"飞地计入村下限");
        Line(21);
        m.Locked.Add(18);
        var joined=Planner(m);
        joined.Retain();
        joined.Organize(new[]{(1L,a.Id,4),(2L,b.Id,12)});
        var town=m.Root();
        Check(town.Level==1 && town.Chief==2 && town.Center==20 && town.Capacity==4,"未选高治理居民或驻地错误");
        Check(m.Manager(b)==town && m.Manager(a)==a && m.At(18)==a && m.Locked.Contains(18),"镇治未接管或村界变动");
        Check(m.Settlements().Count()==2 && m.Links().Count()==1 && !m.InCountySeat(b),"镇区重复建设");
        m.NamePlaces("江陵",(v,i)=>i==0?"江陵":v.Level==0?"南浦":"东阳");
        Check(m.Label("江陵",b)=="南浦村" && m.Label("江陵",town)=="江陵镇","村镇地名或后缀错误");
        Check(m.Label("江陵")=="江陵镇" && m.Label("江陵镇",town,true)=="江陵镇","直辖镇名牌与驻地不一致");
        var villageLabels=m.MapRegions("江陵镇",0).ToList();
        Check(villageLabels.Count==2 && villageLabels.Single(x=>x.area==a).name=="江陵村" &&
              villageLabels.Single(x=>x.area==town).name=="江陵镇区","村域没有区分普通村和镇区");
        Check(m.MapRegions("江陵",1).Single().name=="江陵镇" && !m.MapRegions("江陵",2).Any(),
              "镇域重复显示村名或提前出现县名");
        Check(m.IsDirectTown(town) && m.AllowsPublicBuildings(m.Manager(b)) && !m.AllowsPublicBuildings(m.Manager(a)),
              "县级公建越过直辖镇镇区");
        m.Applied.TownSuffix="市";
        Check(m.MapRegions("江陵镇",0).Single(x=>x.area==town).name=="江陵市区","驻地名称没有跟随后缀");
        Check(m.Label("江陵镇")=="江陵市" && m.Label("新城",town)=="新城市","自定义后缀或改名失效");
        m.Applied.TownSuffix="";
        Check(m.Label("江陵镇")=="江陵","空后缀仍残留旧行政名");
        m.Applied.TownSuffix="镇";
        b.Name="江陵·"+b.Id;
        m.NamePlaces("江陵",(v,i)=>"永安村");
        Check(m.Label("江陵",b)=="永安村" && town.Name=="东阳" && a.Name=="江陵","显示城市名覆盖了原地名");
        Line(1);
        var promotion=new DistrictMap();
        var capitalVillage=promotion.Found(0,"巨鹿");
        Organize(promotion);
        Check(promotion.Label("巨鹿")=="巨鹿村" && !promotion.AllowsPublicBuildings(capitalVillage),"村级命名或建设权限错误");
        Line(5,2);
        promotion.Found(1,"南乡",capitalVillage.Id);
        promotion.Found(3,"北乡",capitalVillage.Id);
        promotion.Found(4,"东乡",capitalVillage.Id);
        Organize(promotion);
        var directTown=promotion.Root();
        directTown.Name="邕都";
        Check(promotion.Label("巨鹿镇",directTown)=="巨鹿镇" && promotion.Areas.Count(promotion.IsDirectTown)==1 &&
              directTown.Level==1,"未接壤的两镇提前升县或同时直辖");
        Line(5);
        Organize(promotion);
        Check(promotion.Root().Level==2 && promotion.Label("巨鹿镇")=="巨鹿县" &&
              promotion.Label("巨鹿镇",promotion.Root(),true)=="巨鹿县","两镇接壤未同步升县");
        Check(!promotion.IsDirectTown(directTown) && !promotion.AllowsPublicBuildings(directTown) &&
              promotion.AllowsPublicBuildings(promotion.Manager(capitalVillage)) && promotion.Label("巨鹿镇",directTown)=="邕都镇",
              "升县未移交公建或改写了原镇名");
        promotion.Applied.Enabled=false;
        Check(promotion.Label("巨鹿")=="巨鹿","关闭行政未还原名牌");
        var preview=town.CopyBoundary();
        preview.Seat.Clear();
        Check(town.Seat.Count==1,"预览修改原驻地");
        var two=Villages(2);
        var needs=new Dictionary<int,int>{{two.Root().Id,6},{two.At(20).Id,4}};
        var beds=new Dictionary<int,int>{{two.Root().Id,20},{two.At(20).Id,3}};
        Check(two.HousingOrder(needs,beds,true).Single()==two.At(20),"主城空床阻止远村建房");
        var core=new SettlementBalance{People=105,Adults=20,Land=113,Beds=108};
        var young=new SettlementBalance{People=3,Adults=0,Land=20,Beds=4};
        var remote=new SettlementBalance{People=2,Adults=1,Land=23,Beds=0};
        var other=new SettlementBalance{People=14,Adults=5,Land=135,Beds=35};
        SettlementBalance.Allocate(new[]{core,young,remote,other});
        Check(core.Target<core.People && young.Target>3 && remote.Target>2,"县城已有住房掩盖了村庄需求");
        Check(young.CanReceive(core,2) && remote.CanReceive(core,3),"无人或少人村没有获得扶持");
        Check(!core.CanReceive(young,1) && !young.CanReceive(young,1),"迁出地不足两人或原地迁居");
        young.Adults=2;
        Check(young.CanReceive(core,3),"已有两名成人但人口偏少的村未继续补员");
        var left=new SettlementBalance{People=6,Adults=3,Target=5};
        var right=new SettlementBalance{People=4,Adults=2,Target=5};
        Check(!right.CanReceive(left,2) && right.CanReceive(left,1),"整户迁居未减少人口差距");
        SettlementBalance.Allocate(new[]{left,right});
        Check(left.Target==5 && right.Target==5,"缺少住宅和土地资料时目标人口无效");
        var three=Villages(3,4);
        Check(three.At(40).Parent==0 && three.Root().Parts.Count==2,"低领导力超额接村");
        Organize(three,5);
        Check(three.Root().Parts.Count==3 && three.Root().Capacity==3,"未按领导力接村");
        var chief=three.Root().Chief;
        Organize(three,0,1000);
        Check(three.Root().Chief!=chief && three.Root().Capacity==2 && three.Root().Parts.Count==3,"换任强拆或未补任");
        var six=Villages(6);
        Check(six.Root().Parts.Count==2 && six.Top(six.At(101)).Level==1,"县长超额接镇");
        Organize(six,5);
        Check(six.Root().Parts.Count==3 && six.Root().Chief!=0,"县长未随治理能力接镇");
        var four=Villages(4);
        var p=Planner(four);
        var inland=Villages(4);
        var districts=Planner(inland);
        var capital=inland.At(0);
        var neighbour=inland.At(20);
        var county=inland.Root();
        county.Seat.Clear();
        county.Center=neighbour.Center;
        county.Seat.Add(neighbour.Id);
        var officials=new[]{(31L,capital.Id,6),(32L,neighbour.Id,12),(33L,neighbour.Id,16),
            (34L,neighbour.Id,2),(35L,inland.At(40).Id,3),(36L,inland.At(60).Id,4)};
        districts.Organize(officials);
        districts.Develop(inland,1,true);
        districts.ElectVillages(officials);
        Check(county.Chief==32 && county.Center==capital.Center && inland.InCountySeat(capital) &&
              !inland.InCountySeat(neighbour),"异地县长把县治迁到自己所在村");
        Check(neighbour.Chief==34 && capital.Chief==0 && inland.Areas.Where(d=>d.Chief!=0)
              .GroupBy(d=>d.Chief).All(g=>g.Count()==1),"村长兼任上级或撤村后重复任职");
        Check(districts.CanGrow(neighbour,neighbour) && !districts.CanGrow(neighbour,capital) &&
              districts.CanGrow(inland.Get(neighbour.Parent),neighbour) &&
              !districts.CanGrow(inland.Get(neighbour.Parent),inland.At(60)) &&
              districts.CanGrow(county,capital),"越界占地或本地负责人无法占地");
        r.VillageMaximum=20;
        Check(!districts.CanGrow(neighbour,neighbour) && !districts.CanGrow(county,neighbour) &&
              districts.CanGrow(county,capital),"村域上限未生效或误限制县城");
        Check(districts.CanGrow(neighbour,neighbour,1,true) && districts.CanGrow(county,neighbour,31,true),
              "满额村不能由村长或县长补占零碎海岸");
        Check(!districts.CanGrow(county,neighbour,32,true) && !districts.CanGrow(neighbour,neighbour,31,false),
              "达到上限后越额占据有效陆地或内陆碎地");
        Check(!districts.CanGrow(county,capital,0,true) && !districts.CanGrow(neighbour,capital,12,true),
              "海岸例外允许占纯海面或越权占地");
        Check(districts.CanGrow(county,neighbour,32,true,i=>i!=20) &&
              !districts.CanGrow(county,neighbour,32,true,i=>true),"举旗时未采用最新有效面积");
        r.VillageMaximum=40;
        Line(6,1);
        var isolated=new DistrictMap();
        var original=isolated.Found(0,"江陵");
        for(int i=2;i<6;i++)isolated.Found(i,"远村"+i,original.Id);
        Organize(isolated);
        Check(isolated.Root().Level==2 && isolated.Root().Name!="江陵" && isolated.Manager(original)==original,
              "不相连的远县占用原城名或吞并建城村");
        Line(80);
        Check(four.Root().Level==2 && four.InCountySeat(four.At(0)) && !four.InCountySeat(four.At(79)),"县城选址错误");
        Check(four.Areas.All(v=>p.Connected(four,v)),"接壤后领土断开");
        Check(four.Links().Count()==four.Settlements().Count()-1,"同址重复修路或漏站");
        Check(p.Groups(four,10).Select(g=>g.Camp).Distinct().Count()==2,"县城另立营或撤销镇营");
        p.Develop(four,4,true);
        Check(four.InCountySeat(four.At(20)) && four.Root().Seat.Count==2,"县治未逐村扩展");
        r.Village=35;
        Check(p.CanSend(four.Root()) && !p.CanSend(four.At(60)),"县城与独立村的殖民门槛未分开");
        r.Village=20;
        Check(four.Offices().Count(d=>d.Level==1)==2 && four.Manager(four.At(20))==four.Root(),"县城扩张撤掉镇或未撤村");
        Check(four.AtLevel(four.At(20),0)==four.Root() && four.AtLevel(four.At(20),1)==four.Root(),"撤村后地图归属错误");
        var seat=four.MapRegions("江陵",0).Single(x=>x.area==four.Root());
        Check(seat.name=="江陵县区" && seat.villages.Count()==2 && seat.villages.Contains(four.At(0)) &&
              seat.villages.Contains(four.At(20)),"县区占多村后重复标名或丢失村界");
        Check(four.MapRegions("江陵",1).All(x=>x.name==null || x.area.Level==1) &&
              four.MapRegions("江陵",2).Single().name=="江陵县","镇县图层混入其他级别的名称");
        Check(p.Groups(four,10).Count==four.Settlements().Count(),"撤村重复设队");
        four.Locked.Add(40);
        p.Develop(four,5,true);
        p.Develop(four,9,true);
        Check(!four.InCountySeat(four.At(40)),"县城越过锁定的村界");
        var available=new List<ResponseUnit>{new(1,0,3,0),new(1,0,3,0),new(2,1,4,1),new(3,2,5,2)};
        foreach(int need in Enumerable.Range(1,15)){
            var sent=new HashSet<int>();
            int level=ResponsePlan.Dispatch(four,four.At(0),need,available,sent);
            Check(level==(need<=3?0:need<=7?1:2) && sent.Count==level+1,"重复派兵或跳级");
        }
        Line(60);
        Organize(four);
        Check(four.Areas.All(d=>d.Level<2) && four.At(40).Parent==0,"彻底失地后未清理空辖区");
        r.Direct=true;
        var direct=Villages(2);
        Check(direct.Root().Level==2 && direct.AtLevel(direct.At(0),1)==null,"直辖县虚构了镇");
        r.Direct=false;
        Organize(direct);
        Check(direct.Root().Level==1 && direct.At(0).Id==1 && direct.At(20).Id==2,"切换层级清空户籍");
        r.Joint=true;
        var joint=Villages(4);
        Check(Planner(joint).Groups(joint,10).Count==2,"联防重复设队");
        return passed;
    }
}
'@
Add-Type -TypeDefinition ($rules + [Environment]::NewLine + $planner.Substring($planner.IndexOf('///')) + [Environment]::NewLine + $checks)
Write-Output ("通过 {0} 项行政与驻军检查" -f [Cultiway.Content.Administration.AdministrationChecks]::Run())
