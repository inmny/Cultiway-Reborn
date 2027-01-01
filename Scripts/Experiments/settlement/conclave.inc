// 预置消化和前 998 份生命仪式进度。献材、最后一次血脉见证、登神和教会公仓沿用实际流程。
var actors=Enumerable.Range(0,7).Select(Person).ToArray();
var ids=actors.Select(a=>a.id).ToArray();
var chief=actors[0];var donor=actors[1];var heir=actors[2];
AscendTo(chief,0,1);AscendTo(donor,2,2);AscendTo(heir,0,2);
AscendTo(actors[3],1,1);AscendTo(actors[4],1,1);
object DirectoryBook()=>AccessTools.Property(Part("Organizations.Registry"),"Current").GetValue(null);
object Society()=>Book("SocietyOf",ids[0]);
object Group()=>Read(Society(),"Group");
bool IsMember(Actor a)=>((IEnumerable)Call(DirectoryBook(),"Of",a)).Cast<object>().Contains(Group());
Check((bool)Use(domain+"PotionCongregation","Found",chief),"创建密会");
var s=Society();var g=Group();var org=DirectoryBook();long association=(long)Read(g,"Id");
Check(((IEnumerable)Call(org,"Local",city.id,0L)).Cast<object>().Contains(g)&&IsMember(chief),"驻地或本人未收录");
var home=Read(g,"Home");
// 第二个组织以正式议案接收同一批人的真实回执。不得把密会的权限借给行会。
var patterns=(IDictionary)AccessTools.Field(Part("Organizations.Charter"),"Patterns").GetValue(null);
var guild=Call(org,"Found",chief,"山海见证行",patterns["Guild"],city);
Check(guild!=null,"未能建立普通行会");
long agency=(long)Read(guild,"Id");
var branch=Read(guild,"Home");
foreach(var witness in new[]{donor,actors[3]})Check((bool)Call(org,"Join",guild,branch,witness,chief),"行会招录");
var agreement=new Cultiway.Core.Institutions.Procedure{Title="三证登神",Award="护道者",Recipient=1,Steps=new[]{
    new Cultiway.Core.Institutions.Step{Actor=1,Partner=0,Action="SponsorRite",Subject="Life1"},
    new Cultiway.Core.Institutions.Step{Actor=0,Action="Consecrate",Subject="Life",After=new[]{0}},
    new Cultiway.Core.Institutions.Step{Actor=2,Action="Contest",Subject="Beast",After=new[]{1}},
    new Cultiway.Core.Institutions.Step{Actor=0,Action="Fulfill",Subject="Life",After=new[]{2}},
    new Cultiway.Core.Institutions.Step{Actor=0,Action="Ascension",Subject="Life",After=new[]{3}}}};
Check(Call(org,"Propose",guild,branch,chief,agreement,new[]{chief.id,donor.id,ids[3]},false)!=null&&
    (bool)Call(org,"Decide",guild,branch,chief,true)&&(bool)Call(org,"Ratify",guild,branch,chief),"见证议案");
Check((bool)Call(org,"Join",g,home,donor,chief)&&IsMember(donor),"总册招录");
for(int i=2;i<5;i++)Check((bool)Book("Join",ids[i],s),"成员登记 "+i);
Check(!(bool)Book("Join",ids[5],s)&&!(bool)Call(org,"Vote",g,home,chief,Read(Read(g,"Rule"),"Goals"),true),
    "普通人入密会或表决越权");
Check((bool)Book("Discover",0L,Pathway(0),1,donor.id),"护道余材");
var shown=Book("Support",s,donor,chief);
Check(shown!=null,"未能找到同会余件 "+donor.current_tile.zone_city?.id+"/"+city.id);
int serial=Number(shown,"Serial");
Check((bool)Call(org,"Leave",g,donor)&&!IsMember(donor)&&!(bool)Book("Sponsor",s,donor,chief,shown),"离任后仍可交付");
Check((bool)Book("Join",donor.id,s),"重新入会");
var window=Part("UI.Organizations.WindowAssociations");
object Panel()=>AccessTools.Field(window,"instance").GetValue(null);
async Task Show(long who,int page,string title){
    AccessTools.Method(window,"Open").Invoke(null,new object[]{city.id,who,association,page});
    for(int i=0;i<28;i++)await Game.NextFrame();
    var labels=((IEnumerable)Read(Panel(),"value")).Cast<UnityEngine.UI.Text>().Select(x=>x.text).ToArray();
    Check(labels[0].Length>0&&!labels.Any(x=>x.Contains("Cultiway.")),"卷册内容 "+string.Join("/",labels));
    Screen.Capture(Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),title+".png"));
    for(int i=0;i<5;i++)await Game.NextFrame();
}
try{
    await Show(donor.id,8,"support");
    var button=(UnityEngine.UI.Button)Read(((Array)Read(Panel(),"buttons")).GetValue(2),"Button");
    Check(button.gameObject.activeInHierarchy,"没有护道按钮");
    // 按下后先让持有人离会，刷新控件时应取消原来的按压。重新入会后用新的点击交割。
    var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
        {button=UnityEngine.EventSystems.PointerEventData.InputButton.Left,eligibleForClick=true};
    var target=button.gameObject;
    UnityEngine.EventSystems.ExecuteEvents.Execute(target,pointer,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
    Check((bool)Call(org,"Leave",g,donor),"撤回献材");
    Call(Panel(),"Refresh");
    Check(!pointer.eligibleForClick&&Book("Held",donor.id,Pathway(0),1,false)==shown,"旧指针没有撤销");
    Check((bool)Book("Join",donor.id,s),"再次入会");
    Call(Panel(),"Refresh");
    pointer.eligibleForClick=true;
    UnityEngine.EventSystems.ExecuteEvents.Execute(target,pointer,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
    UnityEngine.EventSystems.ExecuteEvents.Execute(target,pointer,UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
    Check(pointer.eligibleForClick,"正常点击失效");
    UnityEngine.EventSystems.ExecuteEvents.Execute(target,pointer,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
    Check(Book("Held",chief.id,Pathway(0),1,false)==shown&&!(bool)Book("Sponsor",s,donor,chief,shown),"重复交付");
}finally{ScrollWindow.hideAllEvent(false);}
Check(Supply(0,1)&&(bool)Use(domain+"PotionRites","Begin",chief),"立誓");
Set(Profile(chief),"Progress",998);
Check(!(bool)Book("Ascend",chief.id),"未完成登神");
await Reload("conclave");
actors=ids.Select(id=>map.units.get(id)).ToArray();chief=actors[0];donor=actors[1];heir=actors[2];
Check((long)Read(Group(),"Id")==association&&IsMember(donor)&&!(bool)Call(DirectoryBook(),"Contains",g,chief),
    "换档同号串会");
s=Society();g=Group();org=DirectoryBook();
guild=Call(org,"Get",agency);branch=Read(guild,"Home");
var matter=Read(branch,"Matter");
var evidence=(IList)Read(matter,"Proofs");
Check(evidence.Count==2,"封卷缺证 "+evidence.Count);
foreach(var a in actors)Place(a,spot);
Check(((IList)Read(Profile(chief),"Pledged")).Count==3&&Number(Profile(chief),"Progress")==998,"仪式丢失");
const string duel=domain+"PotionRivalry";
Use(duel,"BeginDuel",actors[3],actors[4]);
Check((bool)Use(duel,"InDuel",ids[3]),"密会误挡争夺");
try{await Show(chief.id,5,"oath");}finally{ScrollWindow.hideAllEvent(false);}
int year=WorldCalendar.Year(map.getCurWorldTime());
Book("RecordBirth",ids[6],chief.id,0L,year);Book("RecordBirth",ids[6],chief.id,0L,year);
Check(Number(Profile(chief),"Progress")==999,"血脉见证");
Use(domain+"PotionRites","Tick",chief,Profile(chief));
Call(org,"ReadInbox",256);
Call(org,"Advance",guild,branch);
var facts=evidence.Cast<object>().Select(e=>Read(e,"Action").ToString()).ToArray();
Check(evidence.Count==5&&Read(matter,"Stage").ToString()=="Review"&&(bool)Call(org,"Pay",guild,branch,chief)&&
    !(bool)Call(org,"Pay",guild,branch,chief),"议案失效 "+string.Join("/",facts)+" "+Read(matter,"Stage"));
Check((bool)Read(s,"Church")&&Group()==g&&Number(g,"Reforms")==1&&!(bool)Book("Ascend",chief.id),"教会改制");
Check((bool)Book("Protected",ids[3],ids[4])&&!(bool)Use(duel,"InDuel",ids[3]),"止戈");
Check(!(bool)Call(org,"Leave",g,chief)&&(bool)Book("Join",ids[5],s),"真神退会或凡人入教");
Check((bool)Book("Discover",city.id,Pathway(0),9,ids[5]),"普通居民交存");
var offering=Book("Offer",ids[5]);
Check(offering!=null&&(bool)Book("Redeem",ids[5],offering)&&!(bool)Book("Redeem",ids[5],offering),"贡献重复");
var gift=Book("Held",ids[0],Pathway(0),1,false);
Check((bool)Book("GrantChurch",ids[0],gift)&&Book("Offer",ids[2])==gift,"赐予原件");
try{
    await Show(chief.id,0,"church");
    for(int page=1;page<=9;page++){Call(Panel(),"Select",page);await Game.NextFrame();}
    await Show(chief.id,9,"history");
}finally{ScrollWindow.hideAllEvent(false);}
await Reload("congregation");
Check(Number(Group(),"Reforms")==1&&((IList)Read(Group(),"Roster")).Count==6,"教会重读");
return new{ids,association,agency,facts,serial,anchors=Number(Society(),"Anchors"),gift=Number(gift,"Serial"),
    history=((IEnumerable)Read(Group(),"Events")).Cast<string>().ToArray(),progress=999};
