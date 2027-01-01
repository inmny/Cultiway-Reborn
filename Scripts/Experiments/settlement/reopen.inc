// 重启副本后直接读入。先前运行时动态登记的真身定义不能成为读档依赖。
string LastSave(string name)=>Directory.GetDirectories(Path.GetDirectoryName(initial),name+"-*")
    .OrderByDescending(dir=>File.GetLastWriteTimeUtc(Path.Combine(dir,"map.wbox"))).First();
int Skipped()=>Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count;
await Load(LastSave("lineage"));
Check(Skipped()==0,"重启后物种存档有跳项 "+Skipped());
var species=new HashSet<string>();
int bodies=0,descendants=0,transformed=0;
foreach(var unit in map.units.getSimpleList()){
    var path=unit.asset.GetExtend<ActorAssetExtend>().birth_cultisys_id;
    if(path==null)continue;
    var owner=unit.GetExtend();
    var main=Cultisyses.GetDisplayCultisys(owner)?.id;
    if(unit.asset==Actors.FairyDruid&&main=="Knight"){
        transformed++;
        Check(!owner.HasCultisys<Magic>(),"换身后重复授业");
        continue;
    }
    Check(main==path,"出生修法缺失 "+unit.asset.id);
    species.Add(unit.asset.id);
    if(path!="Yao")continue;
    Check(owner.TryGetComponent(out YaoBody body)&&body.TryGetActiveForm(out var shape)&&shape.Organs.Length>0,
        "没有恢复活动真身 "+unit.asset.id);
    bodies++;
    if(owner.TryGetComponent(out YaoGenome genes)&&genes.ParentId1>0&&genes.ParentId2>0)descendants++;
}
int expected=AssetManager.actor_library.list.Count(a=>a.GetExtend<ActorAssetExtend>().birth_cultisys_id!=null);
Check(transformed==1&&species.Count==expected&&descendants==1,$"重启后物种 {species.Count} 换身 {transformed} 亲代 {descendants}");
await Load(LastSave("admission"));
var all=map.units.getSimpleList().Where(a=>a.asset==Actors.Tiger).Select(a=>a.GetExtend()).Single();
Check(Skipped()==0 && Cultisyses.GetDisplayCultisys(all)==Cultisyses.Knight && all.HasComponent<YaoBody>() &&
    Cultiway.Core.Progression.ProgressionService.RegisteredCultisyses.Count(p=>p.IsOwnedBy(all))==4,"重启后四系主路变化");
return new{species=species.Count,bodies,descendants,transformed,main=Cultisyses.GetDisplayCultisys(all).id,skipped=Skipped()};
