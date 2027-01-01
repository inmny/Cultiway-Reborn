// 书版、灵力与师徒身份预置。死亡、整具交付、孵育、设备调度和亲授调用原有入口。
Entity Trust(ActorExtend heir){
 var teacher=Human(GroundAt(-5),3,"传灯人");Focus(teacher);
 var item=Banner(heir);Wear(heir,item);Tuition(teacher,heir);Promise(item);
 Ready(teacher.Base,center-Vector2.right*45);return item;
}
void EquipSchool(ActorExtend person,int path){
 var a=person.Base;
 var capacity=new BaseStats();capacity[nameof(WorldboxGame.BaseStats.DivineSense)]=12000;capacity[BaseStatses.MaxWakan.id]=10000;
 person.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=capacity};person.MarkCultiwayStatsDirty();a.setStatsDirty();Focus(person);
 if(path==1){Trust(person);return;}
 ReadBook(person,Volume(CultivateMethods.KillAbsorb,path==0?0:path-1));Focus(person);
 if(path==0){
  person.GetOrAddComponent<PracticeReserve>()=new PracticeReserve{Day=(double)Static("PracticeShares","Today",person),Essence=20,Blood=20};
 }else{
  var provenance=Source(person);
  Check(Balance(person).Lot.Source==provenance,"未收下遗骸 "+path);
  Days(7);Complete(person);World.world.units.checkContainer();
  var pet=Partner(person);Check(pet!=null,"未成契 "+path+" "+Balance(person).Lot.Days+" "+Balance(person).Lot.Count+" "+a.isSapient()+" "+a.kingdom?.id+" "+a.current_tile.main_type.id);
  Ready(pet,a.current_position+Vector2.left*.81f);pet.setHealth(pet.getMaxHealth());
 }
 person.GetCultisys<Xian>().wakan=5000;
}
float Stock(ActorExtend person,int path){
 if(path==0)return (float)Balance(person).Essence;
 if(path==1)return person.GetItems().Where(x=>x.HasComponent<SpellPledge>()).Sum(x=>x.GetComponent<SpellPledge>().Uses);
 return Partner(person)?.getHealth()??0;
}

// 两名不同故人的来历和次数从正式拘念入口取得。
List<Entity> BindSouls(ActorExtend holder){
var strength=new BaseStats();
strength[nameof(WorldboxGame.BaseStats.DivineSense)]=260000;
strength[BaseStatses.MaxWakan.id]=10000;
holder.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=strength};
holder.MarkCultiwayStatsDirty();holder.Base.setStatsDirty();Focus(holder,260000);
ReadBook(holder,Page(CultivateMethods.DesolateDevouring));
T("ManualTraining").GetMethod("Progress",F).Invoke(null,new object[]{holder,Enum.Parse(T("PracticeEvent"),"Strike"),1f});
var items=new List<Entity>();
for(int n=0;n<2;n++){
 var item=Banner(holder);Wear(holder,item);
 var foe=Human(GroundAt(1),1,"故人"+n);Spell(foe);Focus(foe,700);
 holder.Base.addAggro(foe.Base);foe.Base.addAggro(holder.Base);
 long sourceId=foe.Base.id;
 Die(foe,holder);
 Check(Promise(item).Source==sourceId && Promise(item).Uses==2,"未拘入原幡");
 items.Add(item);
}
return items;
}
