// 两边都安放这位守关人。只改他有没有出手和灵屏落在哪里。
var keeper=Human(GroundAt(5,2),2,"守关人");
Focus(keeper);
keeper.GetCultisys<Xian>().wakan=1700;
keeper.Base.setKingdom(b.kingdom);
keeper.Base.addTrait("super_health");
Learn(keeper,"v4.spirit_screen");
var pane=ResolveMove(keeper,"v4.spirit_screen");
Stay(keeper.Base,center+new Vector2(5.87f,1.63f));
bool fence=__FENCE__;
var boundary=center+new Vector2(__SIDE__,__GAP__);
var watching=new List<object>();
var failures=new List<string>();
Cultiway.Content.Visuals.PixelFx.PixelWorldCast cover=null;
if(fence){
 bool active=ActiveAbilityService.TryUse(keeper,pane,
    new ActiveAbilityTarget(null,boundary,attackKingdom:keeper.Base.kingdom),ActiveAbilityUseOrigin.Script);
 Check(active,"未能架起有效灵屏 "+ActiveAbilityService.ResolveControlState(keeper,pane).BlockReason);
 cover=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().Single(x=>x.Definition=="v4.spirit_screen"&&Read(x,"Caster")==keeper.Base);
}
string previous="";
void Observe(Cultiway.Content.Visuals.PixelFx.PixelWorldCast body,double elapsed){
 var layer=Read(body,"formationView");
 if(layer==null)return;
 int length=(int)Read(layer,"Length");
 var index=layer.GetType().GetProperty("Item",F);
 int live=0,sent=0,actual=0,issued=0;
 for(int n=0;n<length;n++){
    var shape=index.GetValue(layer,new object[]{n});
    if((bool)Read(shape,"Present"))live|=1<<n;
    if((bool)Read(shape,"Released"))sent|=1<<n;
 }
 float now=(float)Read(body,"elapsed");
 foreach(object member in (IEnumerable)Read(Read(body,"runner"),"Parts")){
    if((bool)Read(member,"Ended")||(bool)Read(member,"InTransit")||(bool)Read(member,"IsFollowUp"))continue;
    if(now-(float)Read(member,"PreparationAt")-(float)Read(member,"PausedSeconds")<0)continue;
    int n=(int)Read(Read(member,"Step"),"FormationIndex");
    actual|=1<<n;
    if((bool)Read(member,"Released"))issued|=1<<n;
 }
 if(live!=actual||sent!=issued)failures.Add(elapsed+" "+live+"/"+actual+" "+sent+"/"+issued);
 var sig=live+"."+sent+"."+issued+"."+actual;
 if(sig==previous)return;
 watching.Add(new{t=elapsed,live,sent,issued,actual,length});previous=sig;
}
