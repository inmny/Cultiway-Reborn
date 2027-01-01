// 在暂停时模拟外部路线返回的独占资格。只替换判据，实际提交仍由正式入口处理。
await Load(initial);
var city=map.cities.list.OrderByDescending(t=>t.units.Count).First();
var tile=city.getTile();
ActorExtend Create(ActorAsset asset){
    var unit=map.units.createNewUnit(asset.id,tile,pAdultAge:true,pSpawnWithItems:false);
    map.units.checkContainer();
    unit.finishScale();unit.stopForce();unit.stopMovement();unit.cancelAllBeh();unit.clearAttackTarget();
    unit.updateStats();
    return unit.GetExtend();
}
var caster=Create(Actors.FairyDruid);
var drill=Create(AssetManager.actor_library.get("human"));
var student=Create(Actors.Tiger);
student.GetOrAddComponent<Cultiway.Core.Components.ElementRoot>()=Cultiway.Core.Components.ElementRoot.Roll();
var entry=typeof(Cultiway.Core.Progression.ProgressionService);
var gate=AccessTools.Property(entry,"ExcludesPractice");
var old=gate.GetValue(null);
var close=new Func<ActorExtend,bool>(a=>true);
var meditate=new Cultiway.Content.Behaviours.BehMagicMeditate();
Check((bool)Use("Ways","CanDrill",drill),"军中候选预检失败");
Check(meditate.execute(student.Base)==ai.behaviours.BehResult.Stop,"未修魔法的战士进入冥想");
ActorExtend denied;
try{
    gate.SetValue(null,close);
    denied=Create(Actors.FairyDruid);
    Check(denied.HasElementRoot()&&!Cultisyses.HasAnyCultisys(denied),"独占者出生授业");
    Check(!Cultisyses.RecheckAvailableCultisyses(denied) &&
        !(bool)Use("Cultisyses","AdmitMagic",denied,true) &&
        !(bool)Use("Cultisyses","AdmitXian",denied,true) &&
        !(bool)Use("Cultisyses","TrainKnight",denied,true),"独占者经灵根或师授入门");
    Check(!(bool)Use("Ways","CanDrill",drill)&&!(bool)Use("Cultisyses","AwakenKnight",drill),"军中绕过资格");
    Check(!Cultiway.Content.YaoBeasts.YaoAwakeningService.TryAwakenByRain(denied) &&
        !denied.HasComponent<YaoBody>(),"未准入就有了真身");
    Cultisyses.Magic.GrantToRealm(denied,1);
    Cultisyses.Knight.SynchronizeToRealm(denied,1);
    Cultisyses.Magic.TransferFrom(caster,denied);
    Cultisyses.Xian.GrantNextRealm(denied);
    Check(!Cultisyses.HasAnyCultisys(denied),"直接授予、同步或传承绕过资格");
}finally{gate.SetValue(null,old);}
Check((bool)Use("Cultisyses","AwakenKnight",drill)&&!(bool)Use("Cultisyses","AwakenKnight",drill),"军训重复授予");
Check(Cultisyses.RecheckAvailableCultisyses(denied) && denied.HasCultisys<Magic>(),"解除限制后不能正常入门");
// 直接授境不能绕过真身。另一位从初生妖身开始，走结课时的正式授予入口。
Cultisyses.Yao.GrantToRealm(denied,0);
Cultisyses.Yao.SynchronizeToRealm(denied,0);
Cultisyses.Yao.TransferFrom(student,denied);
Check(!denied.HasCultisys<Yao>()&&!denied.HasComponent<YaoBody>(),"无真身却拿到妖修");
Check(student.HasComponent<YaoBody>() && (bool)Use("Cultisyses","TrainKnight",student,true),"契兽入门失败");
Check((bool)Use("Ways","Choose",student,Cultisyses.Knight),"未能选主路");
Check((bool)Use("Cultisyses","AdmitXian",student,true)&&(bool)Use("Cultisyses","AdmitMagic",student,true),"师授未放行");
bool Four(ActorExtend who)=>who.HasComponent<YaoBody>() && Cultiway.Core.Progression.ProgressionService.RegisteredCultisyses.Count(p=>p.IsOwnedBy(who))==4 &&
    Cultisyses.GetDisplayCultisys(who)==Cultisyses.Knight;
Check(Four(student)&&!Cultisyses.RecheckAvailableCultisyses(student),"同修主路被重置");
caster.GetCultisys<Magic>().spirit=0;
var action=meditate.execute(caster.Base);
Check(caster.Base.city==null&&action==ai.behaviours.BehResult.RepeatStep,"无城施法者不能冥想 "+action);
map.map_stats.world_time+=WorldCalendar.DaySeconds*2;
meditate.execute(caster.Base);
float gain=caster.GetCultisys<Magic>().spirit;
Check(gain>0,"冥想没有实际恢复");
long id=student.Base.id;
var folder=Path.Combine(Path.GetDirectoryName(initial),"admission-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(folder,new JObject());
await Load(folder);
student=map.units.get(id).GetExtend();
Check(Four(student)&&Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"同修读档丢失");
return new{gain,exclusiveProbe=true,bodyRequired=true,main=Cultisyses.GetDisplayCultisys(student).id,paths=4};
