using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Organizations;
using Cultiway.Content.UI.Atlas;
using Cultiway.Core;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.Content.Organizations.Registry;

namespace Cultiway.Content.UI.Organizations;

/// <summary>沿用经营卷册。只在打开时查询当前城和选定的组织，换档清空选择。</summary>
public sealed partial class WindowAssociations : AbstractWideWindow<WindowAssociations>
{
    public const string Id="Cultiway.UI.WindowAssociations";
    private static WindowAssociations instance;
    private static long selected, city, person, site;
    private static int chapter;
    private static readonly string[] Pages={"Summary","Members","Rules","Sites","Treasury","Tasks","Courses","Forces","Treaties","History"};
    private static readonly Purpose[] topics=Enum.GetValues(typeof(Purpose)).Cast<Purpose>().Skip(1).ToArray();
    private CivicBook volume;
    private Text heading,caption,hint,detail;
    private readonly Text[] row=new Text[6], value=new Text[6];
    private RawImage art;
    private readonly Tab[] buttons=new Tab[4];
    private readonly Action[] commands=new Action[4];
    /// <summary>献材动作从按下到松手必须仍指向同一件物品和同一收件人。</summary>
    private UiBoundPress offerPress;
    private int cursor,setting;
    private Charter draft;
    private float next;
    private string note;
    private static string T(string key)=>("Cultiway.Org."+key).Localize();
    private static string Full(Purpose fields)=>string.Join(" · ",topics.Where(p=>(fields&p)!=0).Select(p=>T(p.ToString())));
    private static string Name(long actor)=>Person(actor)?.getName()??(actor>0?"名册中 #"+actor:"暂无");

    internal static void Open(long cityId,long who=0,long group=0,int page=0)
    {
        city=cityId;
        person=who;
        selected=group;
        site=0;
        chapter=page;
        if(instance!=null){instance.cursor=0;instance.note=null;}
        ScrollWindow.showWindow(Id);
        instance?.Refresh();
    }

    internal static void ClearWorldState()
    {
        city=person=selected=site=0;
        if(instance!=null){instance.offerPress?.Bind(null);instance.draftRule=null;Array.Clear(instance.commands,0,instance.commands.Length);}
    }

    protected override void Init()
    {
        instance=this;
        var context=UiWindowContext.Bind(BackgroundTransform);
        string[] icons={CivicArt.CityIcon,CivicArt.People,CivicArt.Folder+"calendar",CivicArt.Home,
            CivicArt.Stores,CivicArt.Folder+"build",CivicArt.Folder+"town",CivicArt.Army,UiIcons.World,CivicArt.Folder+"cart"};
        volume=new CivicBook(context,"Organizations","Chapter",icons,ChapterName,Select,
            ()=>WorldAtlas.FromEditor(WorldAtlas.Layer.Village,city),()=>CycleGroup());
        var host=CivicArt.Panel(volume.Pane.Content,"Body",520,242);
        art=CivicArt.Picture(host,5,6,187,106,0);
        heading=Label(host,"Title",6,116,188,28,15,Style.Gold,TextAnchor.MiddleCenter);
        Fit(heading,10);
        caption=Label(host,"Seat",6,145,188,24,12,Style.Ivory,TextAnchor.MiddleCenter);
        Fit(caption,9);
        detail=Label(host,"Purpose",8,175,186,58,11,Style.Muted,TextAnchor.UpperCenter);
        Fit(detail,9);
        Block(host,"Divide",201,8,1,222,Style.Divider);
        for(int i=0;i<6;i++)
        {
            float y=5+i*38;
            row[i]=Label(host,"Key"+i,213,y,95,33,12,Style.Gold);
            value[i]=Label(host,"Entry"+i,304,y,207,33,12,Style.Ivory,TextAnchor.MiddleRight);
            Fit(row[i],9);
            Fit(value[i],9);
            if(i<5)Rule(host,213,y+35,299);
        }
        hint=Label(volume.Footer,"Feedback",2,0,239,30,11,Style.Muted);
        Fit(hint,9);
        for(int i=0;i<buttons.Length;i++)
        {
            int index=i;
            buttons[i]=new Tab(volume.Footer,"Command"+i,242+i*105,1,101,28,null,()=>
            {
                commands[index]?.Invoke();
                Refresh();
            });
        }
        offerPress = buttons[2].Button.gameObject.AddComponent<UiBoundPress>();
    }

    private void Select(int i) { chapter=i;cursor=setting=0;draft=null;note=null;Refresh(); }
    private void OnDestroy() { if(instance==this)instance=null; }
    public override void OnNormalEnable()=>Refresh();
    private void Update(){ if(Time.unscaledTime>=next && Config.game_loaded)Refresh(); }

    private static Association[] List()
    {
        var actor=Person(person);
        var source=actor==null?Current.Local(city):Current.Of(actor);
        return source.Where(g=>g.Living).OrderBy(g=>g.Id).ToArray();
    }

    private void CycleGroup()
    {
        var groups=List();
        if(groups.Length==0)return;
        int idx=Array.FindIndex(groups,g=>g.Id==selected);
        selected=groups[(idx+1)%groups.Length].Id;
        site=0;
        cursor=0;
        note=null;
        Refresh();
    }

    private void Key(int i,string name,Action action)
    {
        buttons[i].Button.gameObject.SetActive(true);
        buttons[i].Text.text=name;
        commands[i]=action;
    }

    private void Line(int i,string label,object text)
    {
        row[i].text=label;
        value[i].text=text?.ToString()??"—";
    }

    private void Result(bool ok)=>note=ok?"已办理":"未通过在场、资格、授权或库存检查";

    private void Refresh()
    {
        if(volume==null || !Config.game_loaded)return;
        next=Time.unscaledTime+.65f;
        for(int i=0;i<6;i++)Line(i,"","");
        for(int i=0;i<buttons.Length;i++){buttons[i].Button.gameObject.SetActive(false);commands[i]=null;}
        var town=Town(city);
        var groups=List();
        var g=Current.Get(selected);
        if(g?.Living!=true)g=groups.FirstOrDefault();
        if (g?.Entrusted == true && chapter < 0 && chapter != -1) chapter = 0;
        selected=g?.Id??0;
        var b=g?.At(site)??g?.Sites.FirstOrDefault(s=>s.City==city && s.Space==0)??g?.Home;
        var building=b?.Building>0?World.world.buildings.get(b.Building):null;
        volume.Bind(g?.Name??T("Directory"),building?.getLastColoredSprite()??(town==null?null:CivicArt.Village(town)),
            town?.kingdom,"切换组织   "+groups.Length,chapter);
        Key(0,"下一驻地",()=>
        {
            if(g==null)return;
            site=g.Sites[(g.Sites.IndexOf(b)+1)%g.Sites.Count].Id;
            cursor=0;
        });
        if (g?.Entrusted != true || chapter != 8) offerPress.Bind(null);
        CivicArt.Scene(art, g?.Entrusted == true ? chapter switch
        {
            1 or 2 or 6 => 6, 3 => 1, 4 or 8 => 8, 7 => 11, _ => 9
        } : chapter==7?5:chapter==6?8:chapter==8?10:chapter==3?1:0);
        hint.text=note??"当前城市尚无组织";
        if(chapter==-1)Key(0,"返回",()=>Select(0));
        if(g==null || chapter==-1)
        {
            heading.text="筹建组织";
            caption.text=town?.name??"";
            detail.text="由实际到场的居民发起";
            Founding(town);
            return;
        }
        site=b.Id;
        heading.text=g.Name;
        caption.text=b.Name+(g.Seat==b.Id?"  ·  总部":"  ·  分支");
        detail.text=Full(g.Rule.Goals);
        hint.text=note??b.Last??("创立于 "+g.Founded+" 年");
        if (g.Register is ExternalPotions.PotionSociety society && chapter != 9)
        {
            ReadRoll(g, society);
            return;
        }
        var chief=Person(g.Chief);
        var manager=Person(b.Governor);
        var roster=g.Roster;
        if(chapter<=-7){Proceedings(g,b);return;}
        switch(chapter)
        {
            case 0:
                Line(0,"当前状态",T(g.State.ToString()));
                Line(1,"主持",Name(g.Chief));
                Line(2,"成员与驻地",roster.Count+" 人  ·  "+g.Sites.Count+" 处");
                Line(3,"驻地财产",b.Gold+" 金  ·  "+b.Stock.Values.Sum()+" 份物资");
                Line(4,"当前事务",b.Work==null?b.Last??"等候提议":T(b.Work.Kind.ToString()));
                Line(5,"最近记录",g.Events.LastOrDefault());
                Key(1,"人员",()=>Select(1));
                Key(2,"沿革",()=>Select(9));
                Key(3,"筹建组织",()=>Select(-1));
                break;
            case 1:
                var a=roster.Count>0?g.Members[roster[cursor%roster.Count]]:null;
                if(a!=null)
                {
                    var member=Person(a.Person);
                    Line(0,"姓名",Name(a.Person));
                    Line(1,"身份",g.Sect>=0 && member!=null?member.GetSectRoleSummary():a.Person==g.Chief?"首席":a.Person==b.Governor?"驻地主持":a.Grade);
                    Line(2,"现任职务",b.Offices.Find(o=>o.Person==a.Person && (o.Until<=0||o.Until>Now(b)))?.Name??"—");
                    Line(3,"本会履职",a.Service+" 次  ·  贡献 "+a.Merit);
                    Line(4,"所学",a.Qualification);
                    Line(5,"在场",Present(member,b)?"在驻地":"外出或登记在册");
                    Key(1,"下一人",()=>cursor++);
                    Key(2,"委任教习",()=>Result(Current.Appoint(g,b,chief,member,Right.Teach,0,"教习")));
                    Key(3,"提名继任",()=>Result(Current.Recommend(g,chief,member)));
                }
                    Key(0,"招录与离任",()=>Select(-2));
                break;
            case -2:
                var candidates=town?.units.Take(80).Where(x=>Present(x,b)&&x.isAdult()&&!Current.Contains(g,x)).ToList();
                var recruit=candidates?.Count>0?candidates[cursor%candidates.Count]:null;
                var retiring=roster.Count==0?null:Person(roster[cursor%roster.Count]);
                Line(0,"申请人",Name(recruit?.id??0));
                Line(1,"入会费",g.Rule.Fee);
                Line(2,"引荐人",Name(manager?.id??0));
                Line(3,"离任候选",Name(retiring?.id??0));
                Line(4,"离任影响","撤销授权并中止本人事务");
                Line(5,"入会",T(g.Rule.Entry.ToString()));
                Key(0,"切换人选",()=>cursor++);
                Key(1,"录取",()=>Result(Current.Join(g,b,recruit,manager)));
                Key(2,"办理离任",()=>Result(Current.Leave(g,retiring)));
                Key(3,"返回",()=>Select(1));
                break;
            case 2:
                Line(0,"入会",T(g.Rule.Entry.ToString()));
                Line(1,"继任",T(g.Rule.Election.ToString()));
                Line(2,"公开范围",g.Rule.Restricted?"内部传授":"开放交流");
                Line(3,"继任提名",Name(g.Successor));
                Line(4,"待议变更",g.Motion==null?"暂无":Full(g.Motion.Proposal));
                var topic=topics[cursor%topics.Length];
                Line(5,"拟调整",T(topic.ToString())+((g.Rule.Goals&topic)==0?" · 加入":" · 取消"));
                Key(1,"下一宗旨",()=>cursor++);
                Key(2,"提议",()=>Result(Current.Vote(g,b,manager,g.Rule.Goals^topic,true)));
                if(g.Motion!=null)
                {
                    var voter=roster.Select(Person).FirstOrDefault(a=>Present(a,b)&&!g.Motion.Ballots.ContainsKey(a.id));
                    Line(3,"可投票",Name(voter?.id??0));
                    Key(0,"赞成",()=>Result(Current.Vote(g,b,voter,g.Motion.Proposal,true)));
                    Key(3,"反对",()=>Result(Current.Vote(g,b,voter,g.Motion.Proposal,false)));
                }
                break;
            case 3:
                Line(0,"所在地",b.Space>0?"小世界 "+b.Space:b.Name);
                Line(1,"负责人",Name(b.Governor));
                Line(2,"会馆",building==null?"借用当地场所":"已建成");
                Line(3,"管理状态",b.Offline?"已停权":b.Independent?"自治":"在任");
                Line(4,"当地声望",b.Standing);
                Line(5,"独立意愿",b.Autonomy);
                if(town!=null && town.id==b.City)Key(1,"营建会馆",()=>Result(Current.Build(g,b,manager,Works.Plot(town,Buildings.Lodge,town.getTile(),12))!=null));
                if(b.Space>0) Key(2,"查看驻地",()=>{if(Space(b.Space)!=null){ScrollWindow.hideAllEvent(false);ModClass.I.SubWorldManager.Focus(b.Space);}});
                if(g.Home!=b)Key(3,"申请分立",()=>Result(Current.Separate(g,b,manager,b.Name+"公会")!=null));
                if(b.Space==0)Key(2,"驻地治理",()=>Select(-3));
                break;
            case -3:
                var stationed=roster.Select(Person).Where(p=>p!=null && p.id!=g.Chief && !Present(p,b)).ToArray();
                var envoy=stationed.Length==0?null:stationed[cursor%stationed.Length];
                var space=envoy==null?0:Where(envoy);
                Line(0,"派驻成员",Name(envoy?.id??0));
                Line(1,"所在地",space==0?envoy?.current_tile?.zone?.city?.name:"异界 "+space);
                Line(2,"自治资格","会馆或异界分支，至少三名当地成员");
                Line(3,"履职要求","过半成员履职，驻地声望至少三点");
                Line(4,"独立建国","自治总部，首席兼任非首都城主");
                Line(5,"当地支持","本地到场成员超过全城具名人口一半");
                Key(0,"换人",()=>cursor++);
                Key(1,"设立分支",()=>Result(Current.Branch(g,chief,envoy,envoy?.current_tile?.zone?.city,space)!=null));
                Key(2,"申请自治",()=>Result(Current.Mandate(g,b,manager,false)));
                Key(3,"建国确认",()=>Select(-4));
                break;
            case -4:
                Line(0,"原王国",town?.kingdom?.name);
                Line(1,"城主",Name(town?.leader?.id??0));
                Line(2,"建国影响","本城将离开原王国");
                Key(1,"取消",()=>Select(3));
                Key(3,"确认建国",()=>{var ok=Current.Mandate(g,b,manager,true);Select(3);Result(ok);});
                break;
            case 4:
                Line(0,"可用金",b.Gold);
                Line(1,"实际入账",b.Income);
                Line(2,"已付报酬与费用",b.Paid);
                Line(3,"事务预留",b.Work?.Escrow??0);
                Line(4,"木料与石料",b.Amount("wood")+" 木  ·  "+b.Amount("stone")+" 石");
                Line(5,"口粮与药材",b.Amount("wheat")+" 粮  ·  "+b.Amount("herbs")+" 药");
                Key(1,"捐赠 5 金",()=>Result(Current.Donate(g,b,manager,5)));
                if(town!=null && town.id==b.City)
                {
                    var items=new[]{"wood","stone","herbs","wheat","gold"};
                    int item=cursor%items.Length;
                    var labels=new[]{"拨 8 木","拨 4 石","拨 4 药","拨 4 粮","拨 5 金"};
                    Key(2,"切换物资",()=>cursor++);
                    Key(3,labels[item],()=>Result(Current.Grant(g,b,town.leader??town.kingdom?.king,items[item],
                        item==0?8:item==4?5:4)>0));
                }
                break;
            case 5:
                Key(2,"议事与制度",()=>Select(-7));
                Line(0,"事务",b.Work==null?"无在办事务":T(b.Work.Kind.ToString()));
                Line(1,"负责人",Name(b.Work?.Executor??0));
                Line(2,"同行者",Name(b.Work?.Partner??0));
                Line(3,"阶段",b.Work==null?"待命":b.Work.Step==0?"集结":"执行");
                Line(4,"已付",b.Paid+" 金");
                Line(5,"最近验收",b.Last);
                Key(1,"安排事务",()=>{b.Next=0;note="下一次地方评定时安排";});
                break;
            case 6:
                Line(0,"讲习",b.Lessons+" 次");
                Line(1,"最近教材",b.Focus);
                Line(2,"当地在架",b.Books.Count(id=>Shelved(g,b,id))+" 本");
                Line(3,"课题与评审",b.Papers+" 次");
                Line(4,"指导资格",Current.Allowed(g,b,manager,Right.Teach)?"可讲授":"待任命");
                Line(5,"已学成员",g.Members.Values.Count(a=>a.Courses>0));
                break;
            case 7:
                Line(0,"操练",b.Drills+" 次");
                Line(1,"誓约要求",g.Rule.Sworn?"须履誓":"自愿");
                Line(2,"立誓成员",roster.Count(id=>Faithful(g,Person(id))));
                Line(3,"远征与护送",b.Journeys+" 次");
                Line(4,"救治",b.Saved+" 次");
                Line(5,"最近验收",b.Last);
                break;
            case 8:
                var relations=Current.Relations(g).ToList();
                if(relations.Count==0) Line(0,"协议","暂无签约");
                else
                {
                    var d=relations[cursor%relations.Count];
                    Line(0,"对方",Current.Get(d.From==g.Id?d.To:d.From)?.Name);
                    Line(1,d.Alliance?"结盟":"委托事项",d.License!=null && d.Alliance?"作品授权":Full(d.Services));
                    Line(2,"约定报酬",d.Price+" 金");
                    Line(3,"履约",d.Fulfilled?"验收完成":d.Closed?"已退还":"托管中");
                    Line(4,"信任变化",d.Trust);
                    Line(5,"期限",d.Deadline.ToString("F1"));
                    Key(1,"下一份",()=>cursor++);
                    if(!d.Closed)Key(2,"中止协议",()=>Result(Current.Revoke(g,manager,d)));
                }
                Key(3,"洽谈",()=>Select(-5));
                break;
            case -5:
                var partners=Current.Local(b.City,b.Space).Where(t=>t!=g && !t.Entrusted).ToArray();
                var party=partners.Length==0?null:partners[cursor%partners.Length];
                var place=party?.Sites.Find(t=>t.Space==b.Space && t.City==b.City);
                var other=Person(place?.Governor??0);
                var goods=place?.Stock.Where(t=>t.Value>0).OrderBy(t=>t.Key).FirstOrDefault().Key;
                Line(0,"对象",party?.Name);
                Line(1,"签约人",Name(other?.id??0));
                Line(2,"对方业务",party==null?"—":Full(party.Rule.Goals));
                Line(3,"采购",goods==null?"无库存可交割":"三金购一份 "+goods);
                Line(4,"缔约","共同守卫本城一年");
                Line(5,"合并","经双方首席同意接收全部资产");
                Key(0,"下一家",()=>cursor++);
                if(party!=null)
                {
                    Key(1,"采购",()=>Result(Current.Sign(g,b,manager,party,place,other,Purpose.Trade,3,goods,120)!=null));
                    Key(2,"守望盟约",()=>Result(Current.Ally(g,b,manager,party,place,other,null)!=null));
                    Key(3,"接收合并",()=>SelectMerge(party));
                }
                break;
            case -6:
                var from=Current.Get(merging);
                Line(0,"并入方",from?.Name);
                Line(1,"接收方",g.Name);
                Line(2,"合并结果","转移驻地、成员和公产，撤销原授权");
                Key(1,"返回",()=>Select(8));
                Key(3,"确认合并",()=>{var ok=Current.Merge(g,chief,from,Person(from?.Chief??0));Select(8);Result(ok);});
                break;
            case 9:
                int first=g.Events.Count-1-cursor;
                for(int i=0;i<6 && first-i>=0;i++)
                {
                    string item=g.Events[first-i];
                    int split=item.IndexOf("  ",StringComparison.Ordinal);
                    Line(i,item.Substring(0,split),item.Substring(split+2));
                }
                if(g.Events.Count>6)Key(1,"更早记录",()=>cursor=cursor+6>=g.Events.Count?0:cursor+6);
                break;
            default:Founding(town);break;
        }
    }

    private long merging;
    private void SelectMerge(Association partner){merging=partner.Id;Select(-6);}

    private void Founding(City town)
    {
        if(town==null)return;
        var plans=Charter.Patterns.Keys.ToArray();
        var template=plans[cursor%plans.Length];
        var charter=draft??=Charter.Patterns[template].Copy();
        var founder=town.units.Take(64).FirstOrDefault(a=>a.isAlive() && !a.isBaby() && Present(a,new Lodge { City=town.id }) &&
            (charter.Field==null||Knowledge.Scholarship.RankIn(a.GetExtend(),charter.Field)>=0));
        Line(0,"发起人",Name(founder?.id??0));
        Line(1,"初始章程",T(template));
        Line(2,"宗旨",Full(charter.Goals));
        Line(3,"入会",T(charter.Entry.ToString()));
        Line(4,"继任",T(charter.Election.ToString()));
        Line(5,"酬劳",charter.Wage+" 金 / 次");
        Key(1,"选择章程",()=>{cursor++;draft=null;setting=0;});
        if(charter.Exclusive==null)
        {
            var option=topics[setting%topics.Length];
            Key(0,"切换宗旨",()=>setting++);
            Key(3,((charter.Goals&option)==0?"加入":"取消")+T(option.ToString()),()=>charter.Goals^=option);
        }
        else Key(3,"返回",()=>Select(0));
        Key(2,"发起成立",()=>
        {
            if(founder==null){Result(false);return;}
            var made=charter.Exclusive=="sect" ? WorldboxGame.I.Sects.BuildSect(founder) is { } sect ? Current.Attach(sect):null :
                Current.Found(founder,founder.getName()+" · "+T(template),charter,town);
            if(made==null){Result(false);return;}
            selected=made.Id;site=0;Select(0);
        });
    }
}
