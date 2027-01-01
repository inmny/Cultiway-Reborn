// 同一发巨相第一次留下缺位时存。原地走完一次，另读回本次存档继续，不能重放开局命令。
double began=map.getCurWorldTime();
int bits=0,size=0;
long invoker=a.id,defender=b.id,warden=keeper.Base.id,castNo=spell.Id,wardNo=cover.Id;
IEnumerable<object> ListParts(object body)=>((IEnumerable)Read(Read(body,"runner"),"Parts")).Cast<object>().Where(m=>!(bool)Read(m,"Ended"));
int Lineup(object body){
  int v=0;
  foreach(object m in ListParts(body)){
    if((bool)Read(m,"IsFollowUp"))continue;
    v|=1<<(int)Read(Read(m,"Step"),"FormationIndex");
  }
  return v;
}
float Strength(object body)=>ListParts(body).Select(m=>(float)Read(m,"Barrier")).Sum();
double CutAge()=>map.getCurWorldTime()-began;
bool safe=false;
var initialHold=0f;
int before=0;
Config.paused=false;
for(int n=0;n<290&&!spell.Finished&&!cover.Finished;n++){
    await Game.NextFrame();
    double t=CutAge();
    if(t>=(frameNo-start)*.05)Collect();
    if(spell.Finished||cover.Finished)break;
    Observe(spell,t);
    float remain=Strength(cover);initialHold=Mathf.Max(initialHold,remain);
    if(Read(spell,"formationView")==null)continue;
    size=(int)Read(Read(spell,"formationView"),"Length");
    if(remain<=0 || remain>=initialHold||!spell.Facts.Any(e=>e.Phase.StartsWith("V4 Blocked")))continue;
    bits=Lineup(spell);
    if(bits==0||bits==(1<<size)-1)continue;
    before++;
    if(Call(cover,"CaptureFlight")==null || Call(spell,"CaptureFlight")==null)continue;
    safe=true;break;
}
Config.paused=true;
var prefix=spell.Facts.Select(e=>new{t=e.WorldTime-began,action=e.Phase,hp=e.HealthLost,target=e.Target}).ToArray();
var blocks=cover.Facts.Where(e=>e.Phase.Contains("Intercepted")).Select(e=>new{t=e.WorldTime-began,e.Strength}).ToArray();
FileOf("window",new{safe,size,bits,initialHold,before,prefix,blocks,watching,failures,castNo,wardNo,covered=!cover.Finished});
if(!safe)return new{dir,safe,size,bits,initialHold,before};
double cutAt=CutAge();
int cut=frameNo;
float holdAt=Strength(cover),balance=Energy(person,i),spirit=keeper.GetCultisys<Xian>().wakan;
int vitality=b.getHealth(),firstLife=a.getHealth(),otherLife=keeper.Base.getHealth();
string saveDir=await Save();
var samples=new List<object>();
var prior=watching.ToArray();
var bad=failures.ToArray();
var firstPoint=b.current_position;
foreach(bool loadBack in new[]{false,true}){
    if(loadBack){
        await Load(saveDir);
        Config.setWorldSpeed("x1",false);Time.captureFramerate=20;
        foreach(var panel in panels)if(panel)panel.enabled=false;
        Lock(camera);await Frames(4);
        a=map.units.get(invoker);b=map.units.get(defender);
        person=a.GetExtend();keeper=map.units.get(warden).GetExtend();
        var present=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().ToArray();
        spell=present.SingleOrDefault(e=>e.Id==castNo&&e.Definition==id);
        cover=present.SingleOrDefault(e=>e.Id==wardNo&&e.Definition=="v4.spirit_screen");
        Check(spell!=null && cover!=null,"读取后攻守有一方没有恢复 "+(spell!=null)+"/"+(cover!=null));
        start=frameNo;
        for(int j=0;j<cut;j++)
            System.IO.File.Copy(System.IO.Path.Combine(dir,j.ToString("D5")+".jpg"),System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".jpg"));
        watching.Clear();watching.AddRange(prior);failures.Clear();failures.AddRange(bad);previous="";
    }
    float energyAfter=Energy(person,i),wardAfter=keeper.GetCultisys<Xian>().wakan;
    var side=Read(spell,"Side")as Kingdom;
    var otherSide=Read(cover,"Side")as Kingdom;
    var relation=new{attacker=a.kingdom?.asset?.id,wall=keeper.Base.kingdom?.asset?.id,protectedUnit=b.kingdom?.asset?.id,
       originSide=side?.asset?.id,wardSide=otherSide?.asset?.id,opposed=side?.isEnemy(otherSide),
       hates=Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(a,keeper.Base,side),
       hunted=Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(a,b,side)};
    float left=Strength(cover);
    int gap=Lineup(spell);
    Check(bits==gap&&Math.Abs(left-holdAt)<.001,"阵位或余力变化 "+bits+"/"+gap+" "+holdAt+"/"+left);
    float drift=Vector2.Distance(firstPoint,b.current_position);
    int rejoined=b.getHealth(),firstBack=a.getHealth(),otherBack=keeper.Base.getHealth();
    int offset=spell.Facts.Count,fenceOffset=cover.Facts.Count;
    double resume=map.getCurWorldTime();
    began=resume-cutAt;
    Config.paused=false;
    int newBits=0;
    for(int f=0;f<780;f++){
        await Game.NextFrame();
        if(!spell.Finished){
            Observe(spell,CutAge());
            newBits|=Lineup(spell)&~bits;
        }
        if(CutAge()>=(frameNo-start)*.05)Collect();
        if(spell.Finished&&cover.Finished&&CutAge()>=2.46)break;
    }
    Config.paused=true;
    var marks=prefix.Concat(spell.Facts.Skip(offset).Select(e=>new{t=e.WorldTime-began,action=e.Phase,hp=e.HealthLost,target=e.Target})).ToArray();
    var later=cover.Facts.Skip(fenceOffset).Where(e=>e.Phase.Contains("Intercepted")).Select(e=>new{t=e.WorldTime-began,e.Strength}).ToArray();
    var ended=spell.Finished&&cover.Finished;
    var row=new{sample,words,scale,camera=framed,rise=upward,school,slot,tier,id,basis,practiced,title=Heading(id),aid="v4.spirit_screen",start,frameNo,
      relation,cut,cutAt,castNo,wardNo,invoker,defender,warden,loadBack,initialHold,holdAt,left,gap,size,bits,newBits,paid,balance,energyAfter,wardAfter,spirit,
      net=energy-Energy(person,i),vitality,rejoined,firstLife,otherLife,firstBack,otherBack,drift,loss=health-b.getHealth(),ended,marks,later,blocks,elapsed=CutAge(),
      watching=watching.ToArray(),failures=failures.ToArray()};
    samples.Add(row);FileOf("proof",samples);
    Check(ended&&newBits==0,"读回后阵位重生或未收势");
}
return new{dir,cutAt,size,bits,initialHold,holdAt,castNo,wardNo,frameNo};
