// 相同工作量下复核工作池、忙时回退和同一批永久编号。最后一项重建试验城册，必须在人物交还后执行。
(int initial,List<long> slots,long nested,List<object> counts) ComparePopulation(City city,Actor live,int tile){
 var registry=T("Autonomy.PopulationRegister");
 object Roll(string name,params object[] args)=>registry.GetMethod(name,F).Invoke(null,args);
 var map=World.world;
 var batch=Activator.CreateInstance(T("RefinementBatch"),F,null,new object[]{4096},null);
 var input=(PracticeReserve[])Read(batch,"Inputs");
 var output=(PracticeReserve[])Read(batch,"Results");
 var poolType=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Performance.SimulationWorkerPool");
 var pool=poolType.GetProperty("Instance",F).GetValue(null);
 for(int i=0;i<input.Length;i++)input[i]=new PracticeReserve{Lot=new PracticeLot{Days=6,Count=4,Source=i+1,Edition="trial",Strength=2,Use=PracticeUse.Incubate},Unsettled=i%3,Repose=i%12,Raw=i%20,Essence=i%4,Pending=i%9,Burden=i%101,Day=i%32};
 Call(batch,"Evaluate",input.Length,32d,1);
 var expected=output.ToArray();
 var slots=new List<long>();
 foreach(int n in new[]{4,8}){
  Array.Clear(output,0,output.Length);
  var before=Call(pool,"ReadActivity");
  Call(batch,"Evaluate",input.Length,32d,n);
  var after=Call(pool,"ReadActivity");
  Check(output.SequenceEqual(expected),"并行提纯不一致");
  slots.Add((long)Read(after,"Item7")-(long)Read(before,"Item7"));
 }
 // 倒序重放并让共享池忙碌，内层必须就地完成，不能因再次申请并行席位而阻塞。
 Array.Reverse(input);Array.Clear(output,0,output.Length);
 var run=T("RefinementBatch").GetMethod("Evaluate",F);
 var prior=Call(pool,"ReadActivity");
 Call(pool,"RunIndexed",0,1,(Action<int>)(_=>run.Invoke(batch,new object[]{input.Length,32d,8})));
 var current=Call(pool,"ReadActivity");
 var nested=(long)Read(current,"Item1")-(long)Read(prior,"Item1");
 Check(nested==1&&output.Reverse().SequenceEqual(expected),"逆序或线程池忙时结果变化");
 var initial=map.units.Count;
 var counts=new List<object>();
 const long first=6500000000L;
 const int count=100000000;
 foreach(int groups in new[]{1,10,1000}){
  var rows=Enumerable.Range(0,groups).Select(i=>new{People=count/groups,Year=-25,Adult=16,Lifespan=120,
   Species=live.asset.id,Subspecies=live.subspecies.id,Edition=2,Units=new[]{new{First=first+i*(count/groups),Length=count/groups}}}).ToArray();
  city.data.set("Cultiway.Residents.V1",Newtonsoft.Json.JsonConvert.SerializeObject(new{Month=1,Residents=rows}));
  Roll("Clear");
  var census=Roll("Local",city);
  var group=((IList)Read(census,"Residents")).Cast<object>().OrderByDescending(r=>(long)Call(r,"IdAt",0)).First();
  var sample=Call(group,"Take",1000);
  for(int i=0;i<1000;i++)
   Check((long)Call(sample,"IdAt",i)==first+count-1000+i,"分段改变死亡编号");
  WorldWakanService.SetDirty(tile,0);
  Roll("Injure",census,sample,120,tile);
  Roll("Injure",census,sample,120,tile);
  var fallen=(long)Read(census,"Fallen");
  float emitted=WorldWakanService.GetDirty(tile);
  Check(fallen==1000&&Math.Abs(emitted-1000*CultivationResources.DeathDirtyWakanYield)<.01&&map.units.Count==initial,"分段死亡 "+fallen+"/"+emitted);
  counts.Add(new{groups,fallen,emitted});
 }
 return (initial,slots,nested,counts);
}
