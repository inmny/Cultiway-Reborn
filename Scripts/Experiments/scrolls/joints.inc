// 全部合参都从现有正式卷册编译，复核成品题名、可读性、身份及接续条件。
var links=(IDictionary)T(V4+"HeavenScrolls").GetField("Links",F).GetValue(null);
var entries=new List<object>();var failed=new List<string>();
foreach(string key in links.Keys){
 try{
  var draft=links[key];var stage=((Array)Read(draft,"Stages")).GetValue(0);
  var compiled=Static(V4+"SpellV4Catalog","CompileDesign",draft);
  string id=(string)Read(compiled,"Id");
  var recipe=Read(compiled,"Recipe");
  bool joint=(bool)Read(recipe,"Joint");
  Check(joint==(Read(stage,"Use").ToString()!="Follow"),"同修标记");
  var duplicate=Call(draft,"CopyForEdit");
  Check((string)Call(duplicate,"Identity")==id,"副本异名");
  Check(ComposeArt(duplicate)==id,"存档身份");
  var book=Static(V4+"SkillReading","Spell",id,null);
  var name=Heading(id);var note=(string)Read(book,"Body");
  entries.Add(new{key,id,name,note,joint,basis=Read(draft,"Basis"),aid=Read(stage,"Spell"),mode=Read(stage,"Use").ToString(),when=Read(stage,"On").ToString(),amount=Read(recipe,"UpfrontCost")});
  if(string.IsNullOrWhiteSpace(name)||name.Contains("Cultiway.")||note.Contains("Cultiway.")||note.Contains("v4."))failed.Add(key+" 题名或正文 "+name+note);
 }catch(Exception problem){failed.Add(key+" "+problem.GetBaseException().Message);}
}
FileOf("joints",entries);
return new{dir,count=entries.Count,failed};
