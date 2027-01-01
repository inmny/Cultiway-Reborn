await Load(initial);
var towns=map.cities.list.OrderByDescending(c=>c.units.Count).Take(2).ToArray();
var city=towns[0];var other=towns[1];
var all=(Kingdom[])Use("KingdomPolicies.KingdomPolicyService","Nations");
Check(all.Length==2,"需要两国 "+all.Length);
var template=KingdomPolicyService.Get(city.kingdom).Copy();
template.SchoolAdmissionAge=9;
template.Cards^=KingdomPolicyCard.SeasonalFarming;
int Apply()=> (int)Use("KingdomPolicies.KingdomPolicyService","ApplyToNations",all,template);
int changed=Apply();
Check(changed==2 && Apply()==0 && all.All(country=>KingdomPolicyService.Get(country).Cards==template.Cards),"全图政策未一致或重复签发");
var source=city.units.First().culture;
var target=other.units.First().culture;
var skin=target.hasTrait(CultureTraits.CultureSkin);
var own=source.hasTrait(CultureTraits.DistantFrontier);
if(own!=target.hasTrait(CultureTraits.DistantFrontier)){
    if(own)target.addTrait(CultureTraits.DistantFrontier);else target.removeTrait(CultureTraits.DistantFrontier);
}
if(own)source.removeTrait(CultureTraits.DistantFrontier);else source.addTrait(CultureTraits.DistantFrontier);
int traits=(int)Use("CultureTraits","SyncToCultures",source,new[]{target});
Check(traits==1 && source.hasTrait(CultureTraits.DistantFrontier)==target.hasTrait(CultureTraits.DistantFrontier) &&
    target.hasTrait(CultureTraits.CultureSkin)==skin,"文化同步覆盖外观或未应用");
var first=new Cultiway.Content.FamilyFarming.FamilyFarmPlot{Owner=1,X=40,Y=64,Width=4,Height=4};
var extra=new Cultiway.Content.FamilyFarming.FamilyFarmPlot{Owner=2,X=44,Y=64,Width=3,Height=4};
bool Join()=> (bool)Use("FamilyFarming.FamilyFarmGeometry","TryJoin",first,extra);
Check(!Join()&&first.Width==4,"跨户并地");
extra.Owner=1;
Check(Join() && first.Width==7 && first.Height==4,"连片扩田失败");
var sites=map.tiles_list.Where(t=>t.zone_city==city && t.Type.ground && !t.Type.block&&!t.Type.road&&!t.hasBuilding()
    && t.neighbours.All(n=>!n.hasBuilding() && n.Type.ground)).ToList();
var corners=new List<WorldTile>();
foreach(var t in sites){
    if(corners.All(a=>Toolbox.SquaredDistTile(a,t)>24))corners.Add(t);
    if(corners.Count>=5)break;
}
Check(corners.Count==5,"测试用地不足");
var dug=corners[0];var natural=corners[1];var taken=corners[2];
dug.setTileTypes(TileLibrary.soil_high,TopTileLibrary.grass_high);
natural.setTileTypes(TileLibrary.shallow_waters,null);
taken.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
var water=new HashSet<WorldTile>{dug,natural,taken};
Use("Plots","BuildStoneWallMoat",city,(water,new HashSet<WorldTile>()));
Check(water.All(t=>t.main_type==TileLibrary.shallow_waters),"开挖未生效");
taken.setTileTypes(TileLibrary.soil_high,null);
var plain=BuildAt("mineral_stone",corners[3]);
var spirit=BuildAt("mineral_stone",corners[4]);
const string mineral="Crafting.MineralDeposits";
Use(mineral,"MarkPlacement",corners[3],null,false);
Use(mineral,"MarkPlacement",corners[4],null,true);
Use(mineral,"MarkPlacement",corners[3],plain,true);
void Minerals(Building raw,Building special){
    Check(!(bool)Read(Use(mineral,"Read",raw),"Valid") && !(bool)Use(mineral,"Independent",raw) &&
        (bool)Use(mineral,"Independent",special) && (bool)Read(Use(mineral,"Read",special),"Valid"),"原矿与灵矿来源错误");
}
Minerals(plain,spirit);
var cityId=city.id;long[] ids=all.Select(c=>c.id).ToArray();
var positions=corners.Select(c=>c.pos).ToArray();
var save=Path.Combine(Path.GetDirectoryName(initial),"business-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(save,new JObject());
await Load(save);
city=map.cities.get(cityId);
WorldTile At(int j)=>map.GetTile(positions[j].x,positions[j].y);
Check(ids.All(id=>KingdomPolicyService.Get(map.kingdoms.get(id)).Cards==template.Cards &&
    KingdomPolicyService.Get(map.kingdoms.get(id)).SchoolAdmissionAge==9),"政策读回错误");
Minerals(At(3).building,At(4).building);
Plots.FillDestroyedCityMoats(city);
Plots.FillDestroyedCityMoats(city);
Check(At(0).main_type==TileLibrary.soil_high && At(1).main_type==TileLibrary.shallow_waters && At(2).main_type==TileLibrary.soil_high,"回填越界或未复原");
int skipped=Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count;
Check(skipped==0,"存档有跳过");
return new{changed,traits,skin,fields=first.Width,dug=At(0).main_type.id,natural=At(1).main_type.id,repurposed=At(2).main_type.id,skipped};
