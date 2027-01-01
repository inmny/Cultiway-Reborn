// 检查余电绑定原件。在祀雷前、换器后、御器后分别读原物的真实储藏。
Cultiway.Content.Visuals.PixelFx.PixelWorldCast Active(string query)=>Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().FirstOrDefault(v=>v.Definition==query&&Read(v,"Caster")==a);
float Power(Entity relic)=>relic.TryGetComponent(out ArtifactStorageState storage)?ArtifactStorageOperations.GetAmount(storage,ArtifactStorageOperations.Thunder):-1;
Entity Blade()=>ToolOf(person);
long artisanId=a.id,foeId=b.id;
var notes=new List<object>();
float charge=0,lost=0;
for(int i=0;i<2;i++){
 string sid=i==0?id:aid;
 var oldBlade=Blade();
 float initial=Power(oldBlade);
 Check(initial>=0,"本次锻成的法宝缺储藏组件 "+oldBlade.Pid);
 var h=ResolveMove(person,sid);
 var command=new ActiveAbilityTarget(Read(members[i==0?basis:aid],"TargetMode").ToString()=="Object"?b:null,b.current_position,attackKingdom:a.kingdom);
 Check(ActiveAbilityService.TryUse(person,h,command,ActiveAbilityUseOrigin.Script),"未出手 "+sid);
 var cast=Active(sid);Check(cast!=null,"未取得在途");
 double started=map.getCurWorldTime();
 Config.paused=false;
 await Game.WaitUntil(()=>cast.Facts.Any(m=>m.Phase.Contains("Released"))||cast.Finished||map.getCurWorldTime()-started>3.4,360);
 Config.paused=true;
 string Tag()=> (string)Read(((IEnumerable)Read(Read(cast,"runner"),"Parts")).Cast<object>().First(),"Pledge");
 string pledge=Tag();
 Check(pledge!=null,"无原件凭据");
 Check(!cast.Facts.Any(m=>m.Phase.Contains("Damage")),"未留换器间隙");
 if(exercise=="lock"){
    Check(Call(cast,"CaptureFlight")!=null,"遗失弹道 "+i);
    var checkpoint=await Save();await Load(checkpoint);
    a=map.units.get(artisanId);person=a.GetExtend();b=map.units.get(foeId);
    cast=Active(sid);
    Check(cast!=null && Tag()==pledge &&
       Mathf.Abs(Power(Blade())-initial)<.01f,"在途或原器余电失真");
 } else if(exercise=="swap"&&i==0||exercise=="turn"&&i==1){
    if(person.IsArtifactEquipped(oldBlade))person.UnequipArtifact(oldBlade,true);
    var nextOwner=Human(GroundAt(-10),1,"执器人");
    Ready(nextOwner.Base,center+Vector2.left*13);nextOwner.AddSpecialItem(oldBlade);
    var replacement=Sword(person);Wear(person,replacement);
    if(i==1){
       var storage=replacement.GetComponent<ArtifactStorageState>();
       ArtifactStorageOperations.Configure(ref storage,"thunder",18);
       ArtifactStorageOperations.Store(ref storage,"thunder",4);
       replacement.GetComponent<ArtifactStorageState>()=storage;
    }
    await RunFor(1.79f);
    Check(Mathf.Abs(Power(oldBlade)-initial)<.01f && Mathf.Abs(Power(replacement)-(i==0?0:4))<.01f &&
       cast.Facts.Any(m=>m.Phase.Contains("Damage")&&m.HealthLost>0),"转交时串账或未实伤");
    return new{exercise,pledge,oldCharge=Power(oldBlade),newCharge=Power(replacement),initial,notes};
 }
 Config.paused=false;
 await Game.WaitUntil(()=>cast.Finished||map.getCurWorldTime()-started>8.31,430);
 Config.paused=true;
 float left=Power(Blade());
 var seen=cast.Facts.Select(m=>new{m.Phase,m.Strength,m.Target,m.HealthLost}).ToArray();
 Check(cast.Finished && seen.Any(m=>m.HealthLost>0)&& (i==0?left>initial:left<initial),"交割未发生 "+i+" "+initial+" 到 "+left+" / "+cast.Finished+" / "+Newtonsoft.Json.JsonConvert.SerializeObject(seen.Where(q=>!q.Phase.Contains("Travelled"))));
 notes.Add(new{sid,initial,pledge,left,seen});
 if(i==0)charge=left;else lost=initial-left;
}
Check(charge>0 && Mathf.Abs(lost-charge)<.01f,"余电得失不合");
return new{exercise,charge,lost,notes};
