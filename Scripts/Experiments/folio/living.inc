// 预置双方已相识。第一株实际下种，茶、酒、膳和衣都按原工序从原批制作。
CultivateMethodAsset[] trades={CultivateMethods.SpringWay,CultivateMethods.WildWay,CultivateMethods.SwarmWay,CultivateMethods.TeaWay,
    CultivateMethods.HearthWay,CultivateMethods.VintageWay,CultivateMethods.LoomWay};
Entity SeedOf(ActorExtend p){
 var item=Give(p,ItemShapes.Fruit,"霞果","red.fruit");
 var form=Static("Crafting.NaturalForm","Create",false,2,4,2,2,3,1);
 item.GetComponent<MaterialLot>().NaturalCode=(int)Read(form,"Code");
 return item;
}
Actor Wild(string species,int dx,int dy){
 var friend=map.units.createNewUnit(species,GroundAt(dx,dy),pAdultAge:true,pSpawnWithItems:false);
 map.units.checkContainer();friend.addTrait("super_health");friend.setStatsDirty();friend.updateStats();
 Ready(friend,center+new Vector2(dx,dy));friend.setHealth(friend.getMaxHealth());
 return friend;
}
Actor ResidentOf(ActorExtend person){
 var id=NotesOf(person).Care?.Root??0;
 return id>0?map.units.get(id):null;
}
Entity Platter(ActorExtend p)=>p.GetItems().FirstOrDefault(x=>x.HasComponent<Cultiway.Content.Crafting.Serving>());
void EquipSchool(ActorExtend person,int index){
 var method=trades[index];var a=person.Base;
 PracticeBook(person,method);
 var notebook=new ArtStudy{Days=54,Received=120};
 person.GetOrAddComponent<CultivationPracticeState>().Arts=new Dictionary<string,ArtStudy>{{method.id,notebook}};
 if(index==0){
   SeedOf(person);
   Check(Perform(person),"真实母株落种失败");
   map.units.checkContainer();
 }
 if(index==1||index==2){
   var life=Wild(index==1?"rabbit":"beetle",-3,1);
   if(index==1){life.setKingdom(a.kingdom);Static("YaoBeasts.SpiritBond","Connect",a,life);}
   else life.data.set("cw.hive.keeper",a.id);
   notebook.Care=new Husbandry{Root=life.id};life.data.set("cw.living.care",4);
 }
 if(index>=3){
   if(index==6)Give(person,ItemShapes.Silk,"月蚕丝");
   else{
     Give(person,index==3?ItemShapes.Herb:ItemShapes.Fruit,"清泉枝",index==3?null:"red.fruit");
     a.addToInventory(index==5?"stone":"wheat",1);
   }
   for(int j=0;j<(index==6?5:2);j++){
     notebook.Days+=150;Focus(person);a.clearAttackTarget();
     Check(Perform(person),"山泽工序 "+index+"/"+j+" "+Newtonsoft.Json.JsonConvert.SerializeObject(notebook));
   }
   if(index==5){
     ref var jar=ref Platter(person).GetComponent<Cultiway.Content.Crafting.Serving>();
     jar.Made-=725;jar.Next-=1;
   }
 }
 notebook.Days+=120;Focus(person);person.GetCultisys<Xian>().wakan=5000;
}
