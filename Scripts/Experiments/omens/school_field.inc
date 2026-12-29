var openTag=Cultiway.Content.ActorTraits.OpenSource.id;
var waitTag=Cultiway.Content.ActorTraits.Seeker.id;
var blackTag=Cultiway.Content.ActorTraits.Strategist.id;
var musicTag=Cultiway.Content.ActorTraits.StringHeart.id;
var penTag=Cultiway.Content.ActorTraits.PenHeart.id;
var paintTag=Cultiway.Content.ActorTraits.Painter.id;
var school=T("SchoolPractice");
SchoolRecord Line(ActorExtend owner)=>owner.TryGetComponent(out ActorCultibookState reading)?reading.Notes?.Current?.School:null;
ManualStudy LessonOf(ActorExtend owner)=>owner.TryGetComponent(out ActorCultibookState reading)?reading.Notes?.Current:null;
bool Ask(ActorExtend owner,string action,bool commit=true)=>(bool)school.GetMethod(action,F).Invoke(null,new object[]{owner,commit});
void Arrange(ActorExtend person,int x,int y,string name,string path,bool seek,bool allow){
 var a=person.Base;
 a.subspecies.removeTrait("stomach");
 foreach(var tag in new[]{blackTag,musicTag,penTag,paintTag,openTag,waitTag,Cultiway.Content.ActorTraits.Mercy.id,Cultiway.Content.ActorTraits.Wanderer.id,Cultiway.Content.ActorTraits.Publisher.id})
  if(a.hasTrait(tag))a.removeTrait(tag);
 foreach(string trait in new[]{"immortal","super_health","regeneration","genius","lucky",Cultiway.Content.ActorTraits.Cultivator.id,path})if(!a.hasTrait(trait))a.addTrait(trait);
 if(allow)a.addTrait(openTag);
 if(seek)a.addTrait(waitTag);
 a.setName(name);
 person.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{2,10,7,2,2,1,1,0});
 person.MarkCultiwayStatsDirty();a.setStatsDirty();a.updateStats();a.setHealth(a.getMaxHealth());a.setNutrition(a.getMaxNutrition());
 PlaceAt(a,Here(x,y));
 person.GetCultisys<Xian>().wakan=0;
 Check(person.GetMainCultibook()==null,"起步已有主篇");
}
void TrainFor(ActorExtend person,int n,float days=15){
 for(int i=0;i<n;i++){person.GetCultisys<Xian>().wakan=0;Practice(person,days);}
}
