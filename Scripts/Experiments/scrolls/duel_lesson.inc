// 完整门路按登记的原术和定稿身份逐条核验。持械传授已经由装备、流派和正式训练处理。
var indexOfPages=new Dictionary<string,string[]>{__REQUIRED__};
string[] Master(ActorExtend disciple,int n){
 var book=elements[n];
 var required=indexOfPages[book];
 var volume=paths[book];
 foreach(string key in required)
   if(key.StartsWith("v4.")&&!key.StartsWith("v4.created.")&&!Learned(disciple).Contains(key))Learn(disciple,key);
 if(volume!=null){
   var grades=(string[])Read(volume,"Keys");
   for(int level=1;level<grades.Length;level++)
    if(!Learned(disciple).Contains(grades[level]))
        Call(volume,"Teach",disciple,level);
   foreach(object b in (IEnumerable)Read(volume,"Branches")){
      string exact=(string)Read(b,"Key");
      if(!Learned(disciple).Contains(exact))Static(V4+"HeavenScrolls","Pass",disciple,Read(b,"Draft"),exact);
   }
   foreach(object v in (IEnumerable)Read(volume,"Variations")){
      string exact=(string)Call(v,"Identity");
      if(!Learned(disciple).Contains(exact))Static(V4+"HeavenScrolls","Pass",disciple,v,exact);
   }
 }
 var list=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(disciple,list);
 var present=new HashSet<string>(list.Select(h=>h.EntryId));
 var missed=required.Where(k=>!present.Contains(k)).ToArray();
 Check(missed.Length==0,"缺招 "+book+" "+string.Join(" ",missed));
 return required;
}
