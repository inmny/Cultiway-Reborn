// 持有人已按本卷学成。后辈只有真实境界、身体和武备，不能复用师父的技能容器。
string pathName="__PATH__";
string[] selected={__SPELLS__};
var heir=Adept(__N__,__STAGE__);
var reader=Adept(__N__,__STAGE__);
object School(string method,params object[] items)=>Static("Knowledge.Scholarship",method,items);
object PageOf(ActorExtend holder,string key)=>School("SpellPage",ResolveMove(holder,key).Source);
bool Has(ActorExtend holder,object page)=>(bool)School("Knows",holder,page);
bool PassPage(ActorExtend student,ActorExtend source,object chapter,string type)=>
    (bool)School("Receive",student,chapter,source,Enum.Parse(T("Knowledge.Lesson"),type));
void Settle(ActorExtend p,int offset){
 var body=p.Base;Ready(body,center+new Vector2(offset,0));
 body.joinKingdom(nation);body.setCulture(chief.culture);body.joinLanguage(chief.language);body.joinCity(city);
}
Settle(heir,-2);Settle(reader,-3);
foreach(var key in selected)Check(Learned(owner).Contains(key),"未收录 "+key+" / "+string.Join("；",Learned(owner)));
var chapters=selected.Select(k=>PageOf(owner,k)).ToArray();
var catalog=((IEnumerable)School("Sources",owner)).Cast<object>().Where(x=>Read(x,"Kind").ToString()=="Spell").ToArray();
string KeyOf(object page)=>(string)Read(page,"Id");
var channels=chapters.Select(c=>(string)School("PathOf",c)).ToArray();
Check(channels.All(s=>s==pathName),"传错了道 "+string.Join("/",channels));
foreach(var chapter in chapters){
 Check(catalog.Any(item=>KeyOf(item)==KeyOf(chapter)),"不在本人可传的卷目里 "+KeyOf(chapter));
 Check(!Has(heir,chapter)&&!Has(reader,chapter),"起手已会 "+KeyOf(chapter));
}
Check(!PassPage(heir,owner,chapters[0],"Tuition"),"未拜师便得到亲传");
bool lecture=false;
if(pathName=="Xian"){
 var manual=CultibookRuleComposer.CreateDraft(owner);
 manual.CultivateMethodId=CultivateMethods.Standard.id;
 Cultiway.Content.Libraries.Manager.CultibookLibrary.AddDynamic(manual);
 ReadBook(owner,manual);
 var sect=Cultiway.WorldboxGame.I.Sects.newObject();
 sect.Setup(person);Cultiway.WorldboxGame.I.Sects.checkLists();
 Check(sect.JoinSect(heir.Base),"未入宗");
 for(int attempt=0;attempt<24&&!heir.HasMaster();attempt++)owner.TryRecruit(heir);
 Check(heir.GetMaster()==person,"没有拜师");
 var visitor=Adept(__N__,__STAGE__);Settle(visitor,3);
 Check(!PassPage(visitor,owner,chapters[0],"Lecture"),"外人旁听拿到法门");
 Check(sect.JoinSect(visitor.Base),"听众未入宗");
 lecture=PassPage(visitor,owner,chapters[0],"Lecture");
 Check(lecture&&Has(visitor,chapters[0])&&!PassPage(visitor,owner,chapters[0],"Lecture"),"讲道或重复传授");
}else{
 // 这里专查师徒传授的结算，师徒身份预设。求师入门另由本派判定。
 heir.E.AddRelation(new MasterApprenticeRelation{Master=owner.E,Intimacy=60,RelationTypeId=MasterApprenticeTypes.Nominal.id,Discipline=pathName});
}
foreach(var c in chapters){
 Check(PassPage(heir,owner,c,"Tuition"),"未授 "+KeyOf(c)+" "+School("Qualified",heir,c));
 Check(!PassPage(heir,owner,c,"Tuition"),"一次授课记了两遍");
}
int handed=heir.GetMasterRelation().TransferredSkillCount;
Check(handed==chapters.Length,"面授次数 "+handed);
var pages=Array.CreateInstance(chapters[0].GetType(),chapters.Length);
for(int q=0;q<chapters.Length;q++){
 var newPage=PageOf(heir,selected[q]);
 Check(KeyOf(newPage)==KeyOf(chapters[q])&&ResolveMove(heir,selected[q]).Source!=ResolveMove(owner,selected[q]).Source,"所学并非独立副本");
 pages.SetValue(newPage,q);
}
var handbook=(Book)School("Write",heir.Base,pages,null);
Check(handbook!=null,"弟子著书失败");
Check(map.books.TryStoreBookInCity(city,heir.Base,handbook),"入藏失败 "+city.countBookSlots()+" / "+city.countBooks());
map.books.checkLists();
int count=(int)School("Study",reader.Base,handbook);
Check(count==chapters.Length&&(int)School("Study",reader.Base,handbook)==0,"读卷数量 "+count);
long[] numbers={person.id,heir.Base.id,reader.Base.id};
long entry=handbook.id;
object Inventory(ActorExtend s){
 var a=s.Base;
 string first=selected[0];
 var move=ResolveMove(s,first);
 var mask=ActiveAbilityService.ResolveControlState(s,move);
 var src=move.Source;
 var gear=a.getWeapon();
 string who=(string)School("PathOf",PageOf(s,first));
 var staff=MagicStaffTools.HasEquippedStaff(a);
 bool arms=(bool)Static("KnightCombat.KnightLessons","Wield",s,null);
 return new{path=who,ready=mask.CanUse,block=mask.BlockReason.ToString(),person=a.id,spirit=s.HasCultisys<Xian>(),magic=s.HasCultisys<Magic>(),
   k=s.HasCultisys<Knight>(),items=gear?.data.id,kind=a.getWeaponAsset()?.id,staff,arms,owned=Has(s,PageOf(s,first)),
   busy=Static("Visuals.PixelFx.PixelWorldCast","IsBusy",a)};
}
map.items.checkLists();
var equip=Inventory(reader);
var save=await Save();await Load(save);
var survivors=numbers.Select(i=>map.units.get(i).GetExtend()).ToArray();
var returned=map.books.get(entry);
Check(returned!=null&&survivors[1].Base.getCity()?.getBooks()?.Contains(entry)==true&&survivors[1].GetMaster()==survivors[0].Base,"归来失书或断了师承");
foreach(string move in selected){
 var lesson=PageOf(survivors[0],move);
 Check(survivors.All(s=>Has(s,lesson)),"散失 "+move);
 Check(survivors.Select(s=>ResolveMove(s,move).Source).Distinct().Count()==survivors.Length,"三人误用同一容器");
}
reader=survivors[2];var user=reader.Base;
Check((int)School("Study",user,returned)==0,"旧卷重复教授");
var rival=PartnerAt(2,0);rival.addTrait("madness");user.addAggro(rival);rival.addAggro(user);
Ready(user,center);Ready(rival,center+Vector2.right*1.36f);
Ready(survivors[0].Base,center+Vector2.left*22);Ready(survivors[1].Base,center+Vector2.left*25);
var moveOf=ResolveMove(reader,selected[0]);
float BalanceOf()=>pathName switch{
 "Xian"=>reader.GetCultisys<Xian>().wakan,"Knight"=>reader.GetCultisys<Knight>().vigor,
 "Magic"=>user.getMana(),_=>reader.GetCultisys<Yao>().yao_power};
int startHealth=rival.getHealth();
float start=BalanceOf();
var resumed=Inventory(reader);
string equipment=Newtonsoft.Json.JsonConvert.SerializeObject(new{equip,resumed});
Check(ActiveAbilityService.TryUse(reader,moveOf,new ActiveAbilityTarget(rival,rival.current_position,attackKingdom:user.kingdom),ActiveAbilityUseOrigin.Script),
    "读档后不能用 "+ActiveAbilityService.ResolveControlState(reader,moveOf).BlockReason+" "+start+" "+equipment);
float paid=start-BalanceOf();
await RunFor(2.6f);
var receipt=new{equip,resumed,selected,pathName,handed,lecture,entry,numbers,count,channels,paid,net=start-BalanceOf(),loss=startHealth-rival.getHealth()};
FileOf("heirs",receipt);
Check(receipt.loss>0&&(paid>0||receipt.net>0),"读档后无实效 "+Newtonsoft.Json.JsonConvert.SerializeObject(receipt));
return new{dir,equip,resumed,selected,pathName,handed,lecture,count,entry,paid,receipt.net,receipt.loss};
}catch(Exception detail){return new{error=detail.ToString()};}
