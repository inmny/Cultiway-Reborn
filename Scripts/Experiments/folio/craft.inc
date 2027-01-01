// 原料与勤修时日预置。定料、候火、刻入、装配和供养进入同一项实际功课。
CultivateMethodAsset[] pathsOfArt={CultivateMethods.Furnace,CultivateMethods.Healing,CultivateMethods.ForgeWay,
   CultivateMethods.SealWay,CultivateMethods.FieldWay,CultivateMethods.ThreadWay};
Entity ToolOf(ActorExtend p)=>p.GetItems().FirstOrDefault(it=>it.HasComponent<Cultiway.Content.Crafting.Heirloom>());
ArtStudy NotesOf(ActorExtend p)=>p.GetComponent<CultivationPracticeState>().Arts[p.GetMainCultibook().CultivateMethodId];
bool Perform(ActorExtend p,bool commit=true)=>(bool)Static("ArtCourse","Act",p,commit);
Entity Ore(ActorExtend p)=>Process(p.Base,Process(p.Base,Give(p,ItemShapes.Crystal,"星砂晶"),"Ingot"),"Tempered");
Entity Drug(ActorExtend owner){
 var raw=Give(owner,ItemShapes.Fruit,"山谷朱果","red.fruit");
 raw.GetComponent<ItemLevel>()=ItemLevel.FromValue(35);
 ref var lot=ref raw.GetComponent<MaterialLot>();lot.Units=100;lot.Activity=.94f;lot.Impurity=.08f;
 return raw;
}
object Device(ActorExtend person){
 var args=new object[]{null};
 var test=typeof(Entity).GetMethods(F).Single(m=>m.Name=="TryGetComponent"&&m.IsGenericMethodDefinition&&m.GetGenericArguments().Length==1&&m.GetParameters().Length==1);
 return (bool)test.MakeGenericMethod(T("Crafting.InscribedDevice")).Invoke(ToolOf(person),args)?args[0]:null;
}
Actor Doll(ActorExtend p)=>(Actor)Static("Crafting.InscribedDevices","Carrier",ToolOf(p),(long)Read(Device(p),"Carrier"));
void EquipSchool(ActorExtend person,int index){
 var method=pathsOfArt[index];
 Vector2 former=person.Base.current_position;
 if(index==0||index==2){var cell=GroundAt(-42);cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);Ready(person.Base,center-Vector2.right*42);}
 PracticeBook(person,method);
 person.GetOrAddComponent<CultivationPracticeState>().Arts=new Dictionary<string,ArtStudy>{{method.id,new ArtStudy{Days=54,Received=120}}};
 if(index>=2)Learn(person,"v4.fireball");
 if(index==1)return;
 if(index==0)Drug(person);else Ore(person);
 Check(Perform(person),"定料 "+index);
 NotesOf(person).Days+=135;Focus(person);
 Check(Perform(person),"未完成原工序 "+index+" "+NotesOf(person).Batch);
 NotesOf(person).Days+=70;
 if(index==3)Check(Perform(person),"未拓符");
 NotesOf(person).Days+=70;
 if(index==4||index==5)map.units.checkContainer();
 if(index==0||index==2)Ready(person.Base,former);
 Focus(person);person.GetCultisys<Xian>().wakan=5000;
}
