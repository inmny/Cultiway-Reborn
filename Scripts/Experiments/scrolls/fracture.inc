int cut=frameNo;
double cutAt=now-started;
var castNo=ring.Id;
string checkpoint=await Save();
int paidOnce=0;
var twin=new List<object>();
foreach(bool persist in new[]{false,true}){
 if(persist){
  await Load(checkpoint);
  Config.setWorldSpeed("x1",false);Time.captureFramerate=20;
  foreach(var v in panels)if(v)v.enabled=false;
  Lock(camera);await Frames(4);
  beginFrame=frameNo;
  for(int j=0;j<cut;j++){
   var src=System.IO.Path.Combine(dir,j.ToString("D5")+".jpg");
   var dest=System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".jpg");
   System.IO.File.Copy(src,dest);
  }
__READBACK__
 Check(ring.Id==castNo,"施放编号改变");
 int lower=ring.Facts.Count;
 double resume=map.getCurWorldTime();
 started=resume-cutAt;
 await Until(()=>(ring.Finished&&map.getCurWorldTime()-resume>=2.04)||map.getCurWorldTime()-resume>5.38);
 var later=ring.Facts.Skip(lower).Where(e=>e.Phase.Contains("Damage"))
   .Select(e=>new{e.Target,e.HealthLost,t=e.WorldTime-resume}).ToArray();
 var seals=contact.Select(m=>new{action=m.Phase,t=m.t}).ToList();
 seals.Add(new{action="断边存档",t=cutAt});
 seals.AddRange(ring.Facts.Skip(lower).Select(m=>new{action=m.Phase,t=m.WorldTime-started}));
 var film=new{persist,id=basis,basis,castNo,cut,cutAt,mask,placed,paid,leftGuard,first,other,moved,opposingMoved,
    before,opposing,safe=before-close.getHealth(),hurt=opposing-far.getHealth(),later,ended=ring.Finished,marks=seals,
    tier=2,camera=lens,rise=lookAt.y-center.y,start=beginFrame,frameNo};
 twin.Add(film);
 FileOf("proof",twin);
 Check(film.ended&&film.safe==0&&film.hurt>0&&!later.Any(e=>e.Target==first)&&later.Any(e=>e.Target==other&&e.HealthLost>0),"断口受伤或另一侧没有余力");
 if(!persist)paidOnce=film.hurt;
}
return new{dir,castNo,cut,cutAt,firstLoss=paidOnce,reloaded=opposing-far.getHealth(),frameNo};
}finally{Config.paused=true;Time.captureFramerate=rate;ReleaseView();}
}catch(Exception error){return new{dir,error=error.ToString()};}
