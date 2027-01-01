// 以真实的敌方剑芒去撞一条阵边。两名受术者留在阵内相反两侧。读档后不重发任何一招。
string basis="v4.__SPELL__";
const bool persist=__PERSIST__;
var waller=Adept(0,2);var archer=Adept(1,2);
var hero=waller.Base;var rival=archer.Base;
var camp=map.kingdoms_wild.get("mad");
rival.setKingdom(camp);
var close=PartnerAt(1,0);var far=PartnerAt(-1,0);
close.setKingdom(camp);far.setKingdom(camp);
long first=close.id,other=far.id,caster=hero.id,archId=rival.id;
var target=center;
int panelsInArt=(int)Read(Read(Recipe(basis),"Shape"),"Size");
float yaw=Mathf.PI/panelsInArt;
var axis=new Vector2(Mathf.Cos(yaw),Mathf.Sin(yaw));
var left=target+axis*.85f;var right=target-axis*.85f;
var start=target-Vector2.right*5.4f;
var enemy=target+axis*5.6f;
foreach(var unit in new[]{rival,close,far}){
 hero.addAggro(unit);unit.addAggro(hero);
}
Stay(hero,start);Stay(rival,enemy);Stay(close,left);Stay(far,right);
Learn(waller,basis);Learn(archer,"v4.spirit_blade");
await Frames(4);Focus(waller);Focus(archer);
bool Send(ActorExtend p,string key,Vector2 aim)=>ActiveAbilityService.TryUse(p,ResolveMove(p,key),
 new ActiveAbilityTarget(null,aim,attackKingdom:p.Base.kingdom),ActiveAbilityUseOrigin.Script);
Cultiway.Content.Visuals.PixelFx.PixelWorldCast Flight(string key)=>Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().SingleOrDefault(x=>x.Definition==key);
int Cell(object cast,string name){
 var seq=Call(cast,"ReadPulse",0);return seq==null?-1:(int)Read(seq,name);
}
double started=map.getCurWorldTime();
Check(Send(waller,basis,target),"未受理落区 "+basis);
var ring=Flight(basis);
await RunFor(.25f);
Check(Send(archer,"v4.spirit_blade",target-axis*3.3f),"对方不能出手");
var shot=Flight("v4.spirit_blade");
Config.paused=false;
await Game.WaitUntil(()=>Cell(ring,"Mask")>0||map.getCurWorldTime()-started>1.01,300);
Config.paused=true;
var contact=ring.Facts.Select(x=>new{x.Phase,x.Target,x.Strength,t=x.WorldTime-started}).ToArray();
var attack=shot.Facts.Select(x=>new{x.Phase,x.Strength,x.Target,t=x.WorldTime-started}).ToArray();
int mask=Cell(ring,"Mask");
int placed=Cell(ring,"Count");
Check(mask==1,"只应失去受击侧的一边 "+mask+" "+Newtonsoft.Json.JsonConvert.SerializeObject(new{contact,attack}));
float paid=waller.GetCultisys<Xian>().wakan;
int before=close.getHealth(),opposing=far.getHealth();
var entry=Call(ring,"CaptureFlight");
Check(entry!=null,"在场阵法未入存档");
double now=map.getCurWorldTime();
Vector2 startFoot=close.current_position,opposingFoot=far.current_position;
var part=((IEnumerable)Read(Read(ring,"runner"),"Parts")).Cast<object>().First();
float leftGuard=(float)Read(part,"Barrier");
if(persist){
 string checkpoint=await Save();await Load(checkpoint);
 ring=Flight(basis);
 Check(ring!=null&&Cell(ring,"Mask")==mask&&Cell(ring,"Count")==placed,"断边或阵位重生 "+basis);
 var back=((IEnumerable)Read(Read(ring,"runner"),"Parts")).Cast<object>().First();
 hero=map.units.get(caster);rival=map.units.get(archId);close=map.units.get(first);far=map.units.get(other);
 var reloaded=hero.GetExtend();
 Check((float)Read(back,"Barrier")==leftGuard && Mathf.Abs(reloaded.GetCultisys<Xian>().wakan-paid)<.01f,"读档后挡力或扣费变化");
 Check(close.getHealth()==before&&far.getHealth()==opposing,"读回时多结一次伤害");
}
float moved=(close.current_position-startFoot).magnitude,opposingMoved=(far.current_position-opposingFoot).magnitude;
Check(moved<.005f&&opposingMoved<.005f,"阵内脚点发生变化 "+startFoot+" => "+close.current_position+" / "+opposingFoot+" => "+far.current_position);
var id=ring.Id;
int lower=ring.Facts.Count;
await RunFor(3.59f);
var later=ring.Facts.Skip(lower).Where(e=>e.Phase.Contains("Damage")).Select(e=>new{e.Target,e.HealthLost,t=e.WorldTime-now}).ToArray();
var proof=new{basis,persist,mask,placed,paid,leftGuard,first,other,moved,opposingMoved,before,opposing,safe=before-close.getHealth(),
 hurt=opposing-far.getHealth(),ended=ring.Finished,attack,contact,later};
Check(ring.Finished&&!later.Any(e=>e.Target==first)&&later.Any(e=>e.Target==other&&e.HealthLost>0),
 "缺口后不应再压住这一侧 "+Newtonsoft.Json.JsonConvert.SerializeObject(proof));
return proof;
