// 每场开局先按身份核对全部原术、主线、旁支与本门习谱，开战后不干预选招。
string[] Master(ActorExtend disciple,int schoolIndex){
 var volume=LineAt(schoolIndex);
 Initiate(disciple,schoolIndex,4);
 var required=new HashSet<string>((string[])Read(volume,"Basics"));
 foreach(string entry in required)
  if(!Learned(disciple).Contains(entry))Learn(disciple,entry);
 required.UnionWith((string[])Read(volume,"Keys"));
 foreach(object branch in (IEnumerable)Read(volume,"Branches")){
  string key=(string)Read(branch,"Key");
  required.Add(key);
  if(!Learned(disciple).Contains(key))Static(V4+"HeavenScrolls","Pass",disciple,Read(branch,"Draft"),key);
 }
 foreach(object form in (IEnumerable)Read(volume,"Variations")){
  string key=(string)Call(form,"Identity");
  required.Add(key);
  if(!Learned(disciple).Contains(key))Static(V4+"HeavenScrolls","Pass",disciple,form,key);
 }
 var collected=new List<ActiveAbilityHandle>();
 ActiveAbilityService.Collect(disciple,collected);
 var present=new HashSet<string>(collected.Select(x=>x.EntryId));
 var missing=required.Where(x=>!present.Contains(x)||!Learned(disciple).Contains(x)).ToArray();
 Check(missing.Length==0,"缺招 "+elements[schoolIndex]+" "+string.Join("/",missing));
 return required.OrderBy(x=>x).ToArray();
}
