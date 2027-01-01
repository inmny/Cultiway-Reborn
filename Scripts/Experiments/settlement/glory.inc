// 以刚才登神的同一组六人施展权柄。预置伤员、敌我关系和灵性，只有命中并实际结算才可唤起巨相。
await Load(Directory.GetDirectories(Path.GetDirectoryName(initial),"aspects-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First());
var team=((IDictionary)Read(Ledger(),"People")).Keys.Cast<long>().Select(id=>map.units.get(id)).OrderBy(a=>Number(Profile(a),"Path")).ToArray();
var dir=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"glory-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
var camera=map.camera;
var centre=team[1].current_tile;
var canvas=Resources.FindObjectsOfTypeAll<Canvas>().Where(b=>b.enabled).ToArray();
var display=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==Part("Systems.Render.RealmDisplayRenderSystem"));
var presence=Read(display,"presence");
IDictionary Tracks()=>(IDictionary)AccessTools.Field(presence.GetType(),"previous").GetValue(null);
void Center(){
    camera.transform.position=new Vector3(centre.x+.5f,centre.y-1.5f,camera.transform.position.z);
    MoveCamera.instance.forceZoom(10);map.setZoomOrthographic(10);Config.ui_main_hidden=true;map.console.Hide();
}

var relation=AccessTools.Field(typeof(Cultiway.Core.Skills.Effects.SkillTargetRelationResolver),"FieldRelation");
var old=relation.GetValue(null);
var enemies=new HashSet<long>();
var batch=AccessTools.Field(Part("Visuals.PixelFx.PixelWorldCast"),"Main").GetValue(null);
var aims=new Actor[6];
var keys=new List<string>();
for(int i=0;i<6;i++){
    var a=team[i];
    var h=Arts(a).Single(x=>x.EntryId.EndsWith("0"));
    keys.Add(h.EntryId);
    bool friend=(bool)Read(Use(domain+"PotionArts","Find",h.EntryId),"Friendly");
    var at=map.GetTile(a.current_tile.x+2,a.current_tile.y);
    var target=map.units.createNewUnit(friend?"human":"wolf",at,pAdultAge:true,pSpawnWithItems:false);
    map.units.checkContainer();Place(target,at);target.finishStatusEffect("invincible");target.updateStats();
    if(!friend)enemies.Add(target.id);
    aims[i]=target;
}
try{
    foreach(var b in canvas)if(b)b.enabled=false;
    relation.SetValue(null,new Func<long,long,int>((x,y)=>enemies.Contains(y)?-1:1));
    for(int j=-12;j<60;j++){
        Center();
        if(j==6)for(int i=0;i<6;i++){
            var a=team[i];var p=Profile(a);var target=aims[i];
            var h=Arts(a).Single(x=>x.EntryId==keys[i]);
            foreach(var b in new[]{a,target}){
                foreach(var entry in new[]{"invincible","shield","dodge","spell_silence","stunned","frozen"})
                    if(b.hasStatus(entry))b.finishStatusEffect(entry);
                b.updateStats();b.data.health=b.getMaxHealth();
            }
            if(!enemies.Contains(target.id)){
                target.data.health=Math.Max(1,target.getMaxHealth()/4);
                target.addStatusEffect(i==0?"burning":"poisoned",4);
            }
            var aim=new ActiveAbilityTarget(target,target.current_position);
            Set(p,"Updated",map.getCurWorldTime());
            ((IDictionary)Read(p,"Ready")).Clear();
            Set(p,"Spirit",100d);Set(p,"Next",map.getCurWorldTime()+1d);
            Check(Tracks().Contains(a.id)&&!ActiveAbilityService.TryUse(a.GetExtend(),h,aim,ActiveAbilityUseOrigin.Autonomous)
                &&!(bool)Read(Tracks()[a.id],"Invoke"),"冷却误触 "+keys[i]);
            Set(p,"Next",0d);
            bool usable=ActiveAbilityService.CanUse(a.GetExtend(),h,aim);
            bool valid=(bool)Use(domain+"PotionEffects","Valid",a,h.EntryId,aim);
            bool ok=ActiveAbilityService.TryUse(a.GetExtend(),h,aim,ActiveAbilityUseOrigin.Autonomous);
            Check(ok&&(bool)Read(Tracks()[a.id],"Invoke"),"未能响应 "+keys[i]+" 可用 "+usable+" 合法 "+valid+
                " 出手 "+ok+" 距离 "+(target.current_position-a.current_position).magnitude+" 气血 "+target.getHealth()+"/"+target.getMaxHealth());
        }
        map.map_stats.world_time+=.04;
        Call(batch,"AdvanceTo",map.getCurWorldTime());
        await Game.NextFrame();
        if(j>=0)Screen.Capture(Path.Combine(dir,j.ToString("D4")+".png"));
    }
    for(int j=0;j<5;j++)await Game.NextFrame();
    foreach(var a in team)Check(!(bool)Read(Tracks()[a.id],"Invoke")&&map.getCurWorldTime()-Convert.ToDouble(Read(Tracks()[a.id],"Fired"))>1.16,"未收势 "+a.id);
    return new{dir,frames=60,keys};
}finally{
    relation.SetValue(null,old);
    foreach(var b in canvas)if(b)b.enabled=true;
    Config.ui_main_hidden=false;
}
