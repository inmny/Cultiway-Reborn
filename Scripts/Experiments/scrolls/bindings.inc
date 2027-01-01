// 仅读游戏已经装配的画法和真实成品。编号核对覆盖，行笔是否易认另看实拍。
var binding=T(V4+"SchoolGestures");
var pages=(IDictionary)binding.GetField("album",F).GetValue(null);
var prior=(IDictionary)binding.GetField("figures",F).GetValue(null);
var identities=new Dictionary<string,object>();
var classes=new HashSet<string>();
foreach(string key in originals.Keys){
    var recipe=Recipe(key);
    var shape=Read(recipe,"Shape");
    var paper=pages[key];var early=prior[key];
    Check((paper!=null)!=(early!=null),"原术登记交叠或缺失 "+key);
    Check(Read(recipe,"Illustration")!=null,"没有挂接画稿 "+key);
    var fn=(Delegate)(paper==null?Read(early,"Lines"):Read(paper,"<draw>P"));
    string attachment=paper==null?"Prior":Read(paper,"<seat>P").ToString();
    var kind=shape.GetType().Name;
    var front=kind=="BeatShape"?Read(shape,"<front>P").ToString():"";
    string motion=fn?.Method.Name;
    if(paper!=null)Check(motion!=null&&classes.Add(motion),"主画稿重名 "+key+" "+motion);
    identities.Add(key,new{kind,front,motion,attachment});
}
var skins=new Dictionary<string,object>();
var gripped=new Dictionary<string,string>();
foreach(string group in new[]{"sword","spear","shield","axe","hammer","bow"}){
 foreach(var technique in Cultiway.Content.KnightCombat.KnightTechniqueCatalog.GetByWeaponGroup(group)){
    var detail=Read(technique,"Accent");
    var path=(Delegate)Read(detail,"Motion");
    Check(path!=null&&Read(detail,"Reflection")!=null,"战魂少了一笔 "+technique.id);
    gripped[technique.id]=path.Method.Name;
 }
}
var covers=new HashSet<string>();var branches=new HashSet<string>();
foreach(string route in paths.Keys){
   var line=paths[route];string last=null;int amount=0;
   foreach(var key in ((string[])Read(line,"Keys")).Skip(1)){
      var emblem=Static(V4+"HeavenScrolls","Cover",key);
      Check(emblem!=null,"成品缺主形 "+route+" "+key);
      var name=((Delegate)Read(emblem,"<paint>P")).Method.Name;
      Check(last==null||name==last,"同卷错接 "+route);
      last=name;
      skins.Add(key,new{route,motion=name,step=++amount});
   }
   if(last!=null)covers.Add(last);
   foreach(object side in (IEnumerable)Read(line,"Branches")){
      var key=(string)Read(side,"Key");
      var tint=(Delegate)Static(V4+"HeavenScrolls","Emphasis",key);
      Check(tint!=null,"旁支缺画稿 "+route);
      branches.Add(tint.Method.Name);skins.Add(key,new{route,motion=tint.Method.Name,step=0});
   }
}
var sharedSections=(string[][])T(V4+"HeavenScrolls").GetField("Common",F).GetValue(null);
var common=sharedSections.Select(row=>row.Select(term=>"v4."+term).ToArray()).ToArray();
Check(common.SelectMany(row=>row).All(identities.ContainsKey),"通用术未登记");
FileOf("shapes",new{identities,skins,gripped,common});
return new{dir,total=identities.Count,prior=prior.Count,fresh=classes.Count,emblems=covers.Count,branches=branches.Count,forms=skins.Count,weapons=gripped.Count,weaponArts=gripped.Values.Distinct().Count(),issues};
