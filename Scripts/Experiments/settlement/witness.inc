// 同一机位六种交割。只预置序列、消化和敌我双方。每帧按本场时间推进 0.04 秒。
var dir=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"potions-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
var batch=AccessTools.Field(Part("Visuals.PixelFx.PixelWorldCast"),"Main").GetValue(null);
var ink=Read(batch,"Ink");
var camera=map.camera;
var ground=map.tiles_list.Where(t=>t.x>30&&t.y>30&&t.x<MapBox.width-30&&t.y<MapBox.height-30&&t.zone_city==null&&
    Enumerable.Range(-10,21).All(i=>map.GetTile(t.x+i,t.y).Type.ground&&!map.GetTile(t.x+i,t.y).Type.block&&!map.GetTile(t.x+i,t.y).hasBuilding()))
    .OrderBy(t=>Enumerable.Range(-9,19).Sum(x=>Enumerable.Range(-5,11).Count(y=>map.GetTile(t.x+x,t.y+y).hasBuilding()))).First();
for(int x=-12;x<=12;x++)for(int y=-7;y<=7;y++){
    var tile=map.GetTile(ground.x+x,ground.y+y);
    if(tile.hasBuilding() && Math.Abs(x)<8 && Math.Abs(y)<5)tile.building.removeBuildingFinal();
    tile.setTileTypes(TileLibrary.soil_low,null);
}
Refresh();
var at=ground.posV3+Vector3.up*.9f;
var near=map.GetTile(ground.x-2,ground.y);
var far=map.GetTile(ground.x+2,ground.y);
var ranks=new[]{2,8,6,5,2,1};
var enemies=new HashSet<long>();
var rel=AccessTools.Field(typeof(Cultiway.Core.Skills.Effects.SkillTargetRelationResolver),"FieldRelation");
var old=rel.GetValue(null);
var canvas=Resources.FindObjectsOfTypeAll<Canvas>().Where(b=>b.enabled).ToArray();
void Lock(Camera c){
    if(c==camera){c.transform.position=new Vector3(at.x,at.y,c.transform.position.z);c.orthographicSize=10f;}
}
void Frame(){
    Lock(camera);MoveCamera.instance.forceZoom(10f);map.setZoomOrthographic(10f);map.console.Hide();
    Config.ui_main_hidden=true;Tooltip.hideTooltipNow();
}
int n=0;
var shots=new List<object>();
try{
    Lock(camera);
    foreach(var b in canvas)if(b)b.enabled=false;
    Frame();await ResumeFor(5);
    rel.SetValue(null,new Func<long,long,int>((x,y)=>enemies.Contains(y)?-1:1));
    for(int i=0;i<6;i++){
        var a=Person(i);var b=map.units.createNewUnit("wolf",far,pAdultAge:true,pSpawnWithItems:false);map.units.checkContainer();
        AscendTo(a,i,ranks[i]);enemies.Add(b.id);
        b.updateStats();b.data.health=b.getMaxHealth();
        Place(a,near);Place(b,far);Frame();
        var p=Profile(a);
        Set(p,"Next",0d);Set(p,"Spirit",100d);Set(p,"Updated",map.getCurWorldTime());
        ((IDictionary)Read(p,"Ready")).Clear();
        var h=Arts(a).Single(x=>x.EntryId.EndsWith(ranks[i].ToString()));
        foreach(var actor in new[]{a,b}){
            foreach(var s in new[]{"invincible","sleeping","stunned","dodge","shield","poisoned","slowness","stunned"})actor.finishStatusEffect(s);
            actor.updateStats();
        }
        Place(a,near);Place(b,far);
        if(i==3)a.data.health=a.getMaxHealth()/2;
        int peak=0;
        for(int j=-8;j<28;j++){
            Frame();
            if(j==0){
                bool ok=ActiveAbilityService.TryUse(a.GetExtend(),h,new ActiveAbilityTarget(b,b.current_position),ActiveAbilityUseOrigin.Autonomous);
                if(!ok){
                    var provider=Activator.CreateInstance(Part(domain+"PotionAbilities"),true);
                    var aim=new ActiveAbilityTarget(b,b.current_position);
                    throw new Exception(h.EntryId+" "+a.isAlive()+"/"+b.isAlive()+" "+Use(world,"Present",a)+"/"+Use(world,"Present",b)+
                        " 是否可用 "+Call(provider,"CanUse",a.GetExtend(),h,aim)+" 可选 "+Use(domain+"PotionEffects","Valid",a,h.EntryId,aim)+" "+b.hasStatus("poisoned"));
                }
            }
            map.map_stats.world_time+=.04;
            Call(batch,"AdvanceTo",map.getCurWorldTime());
            peak=Math.Max(peak,Number(ink,"LastMarks"));
            Screen.Capture(Path.Combine(dir,n.ToString("D4")+".png"));n++;
            await Game.NextFrame();
        }
        shots.Add(new{key=h.EntryId,label=Use(domain+"PotionNames","Text",a,h.EntryId),peak,offset=i*36});
        Place(a,spot);if(b.isAlive())b.die(true,AttackType.None,false,false);
    }
    for(int j=0;j<6;j++)await Game.NextFrame();
    return new{dir,n,shots};
}finally{
    rel.SetValue(null,old);Config.ui_main_hidden=false;
    foreach(var b in canvas)if(b)b.enabled=true;
}
