var checks=new List<object>();
var failed=new List<string>();
foreach(string group in groups)
foreach(var move in KnightTechniqueCatalog.GetByWeaponGroup(group)){
 var motion=Call(Read(move,"ActiveUse"),"ConstructionFor",group);
 if(motion==null)continue;
 int limit=(int)Static("KnightCombat.KnightSpellV4","TempoLimit",motion);
 bool TrySpeed(int shorter,out string reason){
   try{
     var spec=new{Rules=4,Basis=move.id,WeaponGroup=group,Cadence=new{Layout=0,Extent=shorter}};
     var design=Newtonsoft.Json.Linq.JObject.FromObject(spec).ToObject(T(V4+"SpellV4Design"));
     Static("KnightCombat.KnightSpellV4","Compile",design);
     reason="";return true;
   }catch(Exception ex){reason=ex.GetBaseException().Message;return false;}
 }
 string note="";
 bool edge=limit<20||TrySpeed(limit,out note);
 bool slow=TrySpeed(Math.Max(20,limit+1),out var why);
 if(!edge||slow||!why.Contains("起手节拍"))failed.Add(move.id+" "+limit+" "+note+" "+why);
 checks.Add(new{group,move.id,limit,valid=edge,denied=!slow,why,note});
}
FileOf("rates",checks);
return new{dir,count=checks.Count,failed};
