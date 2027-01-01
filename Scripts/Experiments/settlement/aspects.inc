// 同一双村的六名成人，按途径编号站定。预置主材、消化和仪式进度，权柄归属由正式账本判定。
var camera=map.camera;
var dir=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"forms-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
var ground=map.tiles_list.First(t=>t.x>38&&t.y>38&&t.x<MapBox.width-37&&t.y<MapBox.height-32&&t.zone_city==null&&
    Enumerable.Range(-16,33).All(i=>map.GetTile(t.x+i,t.y).Type.ground&&!map.GetTile(t.x+i,t.y).Type.block));
for(int x=-21;x<=21;x++)for(int y=-12;y<=12;y++){
    var t=map.GetTile(ground.x+x,ground.y+y);
    if(t.hasBuilding()&&t.zone_city==null)t.building.removeBuildingFinal();
    if(t.zone_city==null)t.setTileTypes(TileLibrary.soil_low,null);
}
Refresh();
var team=Enumerable.Range(0,6).Select(Person).ToArray();
var ids=team.Select(a=>a.id).ToArray();
WorldTile Stand(int i)=>map.GetTile(ground.x+(i%3-1)*10,ground.y+(i<3?2:-7));
var renderer=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==Part("Systems.Render.RealmDisplayRenderSystem"));
var presence=Read(renderer,"presence");
var ink=Read(presence,"batch");
var verify=AccessTools.Property(ink.GetType(),"Verify");
IDictionary Tracks()=>(IDictionary)AccessTools.Field(presence.GetType(),"previous").GetValue(null);
var canvas=Resources.FindObjectsOfTypeAll<Canvas>().Where(b=>b.enabled).ToArray();
var shots=new List<object>();int frames=0,peak=0;
void Focus(){
    camera.transform.position=new Vector3(ground.x+.5f,ground.y+.5f,camera.transform.position.z);
    MoveCamera.instance.forceZoom(10);map.setZoomOrthographic(10);map.console.Hide();
    Config.ui_main_hidden=true;Tooltip.hideTooltipNow();
}
async Task Take(string label,string expected,int length){
    int first=frames;
    for(int j=-3;j<length;j++){
        Focus();
        map.map_stats.world_time+=.04;
        await Game.NextFrame();
        if(j<0)continue;
        if(j==3){
            var tracks=Tracks();
            foreach(var a in team){
                var state=Read(Use(domain+"PotionAspects","Read",a),"State");
                Check(tracks.Contains(a.id),"未入镜 "+label+"/"+a.id+" "+a.is_visible+" "+a.cur_transform_position+" "+tracks.Count+" 刻画 "+Read(renderer,"drawAura"));
                var line=tracks[a.id];
                Check(Number(line,"Level")==Number(state,"Step")&&Read(line,"Seal").ToString()==expected,
                     "章位不符 "+label+"/"+a.id+" "+Read(line,"Seal")+" "+Read(line,"Level"));
            }
        }
        peak=Math.Max(peak,Number(ink,"LastMarks"));
        Screen.Capture(Path.Combine(dir,frames.ToString("D4")+".png"));frames++;
    }
    shots.Add(new{label,expected,first,length});
}
void Return(int i){
    Place(team[i],Stand(i));
    team[i].setStatsDirty();team[i].updateStats();
}
void Promote(int to){
    for(int i=0;i<6;i++){
        var a=team[i];Place(a,spot);
        for(int k=Profile(a)==null?9:Number(Profile(a),"Rank")-1;k>=to;k--){
            Check(Supply(i,k)&&Drink(a,i,k,true),"升序失败 "+i+"/"+k);
            Set(Profile(a),"Digestion",100);
        }
        Return(i);
    }
}
try{
    foreach(var b in canvas)if(b)b.enabled=false;
    Focus();Promote(9);await ResumeFor(6);
    for(int i=0;i<6;i++)Return(i);
    verify.SetValue(ink,true);
    int start=Number(ink,"Compared");
    await Take("入门 · 序列九","None",30);
    Promote(8);await Take("序列八","None",28);
    Promote(7);await Take("序列七","None",28);
    Promote(6);await Take("序列六","None",28);
    Promote(5);await Take("成形 · 序列五","None",30);
    Promote(4);await Take("半神 · 序列四","None",32);
    Promote(3);await Take("序列三","None",30);
    Promote(2);await Take("天使 · 序列二","None",32);
    Promote(1);await Take("持有唯一性 · 序列一","Held",35);
    for(int i=0;i<6;i++){
        var a=team[i];
        Check(Supply(i,1)&&Supply(i,1)&&(bool)Use(domain+"PotionRites","Begin",a),"仪式失败 "+i);
        Check((bool)Book("Attune",a.id,3),"容纳失败 "+i);
        Call(Profile(a),"AdvanceAuthority",53);
    }
    await Take("容纳五成 · 仪式中","Binding",36);
    foreach(var a in team)Call(Profile(a),"AdvanceAuthority",103);
    await Take("掌握权柄 · 未登神","Bound",36);
    foreach(var a in team){
        var p=Profile(a);Set(p,"Progress",Number(p,"Goal"));
        Check((bool)Book("Ascend",a.id),"登神失败");
    }
    await Take("真神 · 序列零","Throne",55);
    int compared=Number(ink,"Compared")-start;
    Check(compared>0&&!(bool)Read(ink,"Mismatch"),"并行绘制不符 "+compared);
    await Reload("aspects");
    foreach(var id in ids)Check(Read(Read(Use(domain+"PotionAspects","Read",map.units.get(id)),"State"),"Seal").ToString()=="Throne","重读神位丢失");
    return new{dir,frames,peak,compared,ids,shots};
}finally{
    verify.SetValue(ink,false);Config.ui_main_hidden=false;
    foreach(var b in canvas)if(b)b.enabled=true;
}
