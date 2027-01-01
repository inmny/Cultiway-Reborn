// 只读正式道统目录。演示者依次学齐原术及所需后招。
var paths=(IDictionary)T("Combat.SkillV4.HeavenScrolls").GetField("All",F).GetValue(null);
string[] elements={"metal","wood","water","fire","earth","lightning","wind","ice","poison","yin","yang","space","time","chaos"};
object LineAt(int n)=>paths[elements[n]];
string BookAt(int n,int grade)=>((string[])Read(LineAt(n),"Keys"))[grade];
string Initiate(ActorExtend disciple,int n,int grade){
 var line=LineAt(n);
 var known=(HashSet<string>)Static("Combat.SkillV4.LearnedSpellV4Abilities","KnownRecipes",disciple,false);
 for(int j=0;j<7;j++){
  int rank=(int)Call(line,"Next",known,grade);
  if(rank==int.MinValue)break;
  var key=(string)Call(line,"Teach",disciple,rank);
  Check(key!=null,"未能参悟 "+elements[n]+" "+rank);
  known.Add(key);
 }
 string final=BookAt(n,grade);Check(known.Contains(final),"未得到 "+final);
 return final;
}
ActiveAbilityHandle ResolveMove(ActorExtend owner,string id){
 var handles=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(owner,handles);
 return handles.Single(x=>x.EntryId==id);
}
ActorExtend Adept(int n,int tier){
 var student=Human(GroundAt(-4),tier,"问道人"+n);
 Grant(student,-1,-1);Focus(student);
 student.SetPowerLevel(Cultisyses.Xian.PowerLevels[tier]);
 student.GetCultisys<Xian>().wakan=5000;
 return student;
}
