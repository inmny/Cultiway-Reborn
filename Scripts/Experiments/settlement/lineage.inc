// 按实际注册表逐种出生，用代表个体核对换身、双亲、职责和读回。
await Load(initial);
var assets=AssetManager.actor_library.list.Where(a=>a.GetExtend<ActorAssetExtend>().birth_cultisys_id!=null).ToArray();
var spot=map.tiles_list.First(t=>t.Type.ground && !t.hasBuilding() && t.zone_city==null && t.x>45 && t.y>45);
Actor Spawn(ActorAsset species)=>map.units.createNewUnit(species.id,spot,pAdultAge:true,pSpawnWithItems:false);
string PathOf(Actor a)=>Cultisyses.GetDisplayCultisys(a.GetExtend())?.id;
var paths=Cultiway.Core.Progression.ProgressionService.RegisteredCultisyses;
var born=new Dictionary<long,string>();
var counts=assets.GroupBy(a=>a.GetExtend<ActorAssetExtend>().birth_cultisys_id).ToDictionary(g=>g.Key,g=>g.Count());
Check(counts.Count==4&&assets.Length>=110,"未登记四类初生候选 "+assets.Length);
var jobs=new Dictionary<string,string>{{"Xian",ActorJobs.PlantXianCultivator.id},{"Yao",ActorJobs.YaoLife.id},
    {"Magic",ActorJobs.MagicCultivator.id},{"Knight",ActorJobs.CultivationProgression.id}};
foreach(var asset in assets){
    var actor=Spawn(asset);
    var owner=actor.GetExtend();
    var path=asset.GetExtend<ActorAssetExtend>().birth_cultisys_id;
    Check(PathOf(actor)==path && paths.Count(x=>x.IsOwnedBy(owner))==1,asset.id+" 出生 "+PathOf(actor)+" 期待 "+path);
    Check(asset.job.Contains(jobs[path]),"未追加本职 "+asset.id);
    if(path=="Xian" || path=="Magic")Check(owner.HasElementRoot(),"缺灵根 "+asset.id);
    if(path=="Yao")Check(owner.HasComponent<YaoBody>()&&owner.HasComponent<YaoGenome>()&&!owner.HasComponent<YaoAwakeningPotential>(),"妖身 "+asset.id);
    Check(!Cultisyses.RecheckAvailableCultisyses(owner),"重复入门 "+asset.id);
    born.Add(actor.id,path);
}
map.units.checkContainer();
Check(Actors.FairyDruid.job.Contains(ActorJobs.SpawnedUnit.id) &&
    Actors.Skaven_LV1.job.Contains(ActorJobs.SkavenGroup.id) &&
    Actors.BloodletterKhorne.job.Contains(ActorJobs.ChaosWarband.id),"原有职责丢失");
var dam=Spawn(Actors.Tiger);
var sire=Spawn(Actors.Tiger);
map.units.checkContainer();
var young=BabyMaker.makeBaby(dam,sire);
map.units.checkContainer();
long childId=young.id;
bool Family(Actor child){
    var childOwner=child.GetExtend();
    return childOwner.TryGetComponent(out YaoGenome genes) && genes.ParentId1==dam.id && genes.ParentId2==sire.id &&
        genes.GenomeGeneration==1 && childOwner.HasComponent<YaoBody>() && childOwner.GetCultisys<Yao>().CurrLevel==0;
}
Check(Family(young),"双亲未记入家谱");
Cultiway.Content.YaoBeasts.YaoInheritanceService.ResolveBirth(young,sire,dam);
Check(Family(young),"重复回写双亲");
long one=dam.id,two=sire.id;
var fighter=Spawn(Actors.GuardKnight);
map.units.checkContainer();
var trained=fighter.GetExtend();
trained.GetCultisys<Knight>().vigor=7;
var fighterId=fighter.id;
bool rooted=trained.HasElementRoot();
ActorTransformationService.TransformInPlace(fighter,Actors.FairyDruid,ActorTransformationOptions.Default);
Check(PathOf(fighter)=="Knight"&&!trained.HasCultisys<Magic>() && trained.HasElementRoot()==rooted && !Cultisyses.RecheckAvailableCultisyses(trained) &&
    trained.GetCultisys<Knight>().vigor==7,"换身重复授业");
var folder=Path.Combine(Path.GetDirectoryName(initial),"lineage-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(folder,new JObject());
await Load(folder);
foreach(var pair in born){
    var actor=map.units.get(pair.Key);
    Check(actor!=null&&PathOf(actor)==pair.Value&&paths.Count(x=>x.IsOwnedBy(actor.GetExtend()))==1,"读回主路 "+pair.Key+" "+pair.Value);
    if(pair.Value=="Yao")Check(actor.GetExtend().HasComponent<YaoBody>(),"读回失去真身 "+pair.Key);
}
dam=map.units.get(one);sire=map.units.get(two);fighter=map.units.get(fighterId);
Check(Family(map.units.get(childId)),"读回家谱不符");
Check(fighter.asset==Actors.FairyDruid&&PathOf(fighter)=="Knight"&&!fighter.GetExtend().HasCultisys<Magic>(),"读档按外形重授");
var skipped=Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count;
Check(skipped==0,"存档跳项 "+skipped);
return new{tested=born.Count,counts,skipped,childId,one,two,original=PathOf(fighter),body=fighter.asset.id};
