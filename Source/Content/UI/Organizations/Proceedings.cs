using System;
using System.Linq;
using Cultiway.Content.Organizations;
using Cultiway.Core.Institutions;
using static Cultiway.Content.Organizations.Registry;
using static Cultiway.Content.Organizations.ProceedingText;

namespace Cultiway.Content.UI.Organizations;

public sealed partial class WindowAssociations
{
    private Procedure draftRule;
    private long drafting;
    private int first,second;
    private static string Voting(Consent consent)=>Term(consent==Consent.Review?"ReviewVote":consent.ToString());

    /// <summary>沿用当前组织和驻地。本人视角先过滤权限，再交给写作器取材。</summary>
    private void Proceedings(Association g,Lodge b)
    {
        var c=b.Matter;
        bool insider=person==0 || Current.Contains(g,Person(person));
        Key(0,"返回事务",()=>Select(5));
        if(!insider && c?.Rule.Private==true){detail.text="内部案卷";hint.text="无权查阅";return;}
        var officer=Person(b.Governor);
        var r=c?.Rule;
        if(chapter==-12 && insider){Editor(g,b,officer);return;}
        if(chapter==-15)
        {
            caption.text="最近一轮可选事务";
            detail.text="先比较紧迫程度，再看履历和距离。合同另计权重。";
            int line=0;
            if(b.Options!=null)foreach(var item in b.Options.Take(6))
                Line(line++,Term(item.Service),Name(item.Person)+" · 优先度 "+item.Priority);
            if(line==0)Line(0,"候选","尚无可用人选");
            Key(1,"议事记录",()=>Select(-9));
        }
        else if(chapter==-9)
        {
            caption.text="议事记录";
            var entries=g.Minutes?.Where(n=>insider || !n.Restricted).Reverse().ToArray()??Array.Empty<Notice>();
            int offset=cursor%Math.Max(1,(entries.Length+5)/6)*6;
            for(int i=0;i<6 && offset+i<entries.Length;i++)
            {
                var n=entries[offset+i];
                Line(i,n.Year+"年 · "+n.Case,Statement(n).Text);
            }
            detail.text="按发言与办理时间倒序排列";
            Key(1,"下一页",()=>cursor++);
        }
        else if(c==null)
        {
            Line(0,"成例",g.Statutes?.Count??0);
            Line(1,"可选办法",b.Options?.Count??0);
            Line(2,"可用公款",b.Gold+" 金");
            Key(1,"议事记录",()=>Select(-9));
            Key(2,"候选",()=>Select(-15));
            if(insider)Key(3,"编排制度",()=>Select(-12));
            return;
        }
        else
        {
            caption.text=Term(r.Title)+" · 第"+r.Edition+"版";
            detail.text=Describe(c,-1,insider).Text;
            hint.text=note??("第 "+c.Id+" 案 · "+Term(c.Stage));
            switch(chapter)
            {
                case -7:
                    Line(0,"缘起",Term(r.Goal??r.Title));
                    Line(1,"发起人",Name(c.Author));
                    Line(2,Voting(r.Consent),c.Votes.Values.Where(v=>v>0).Sum()+" / "+c.TotalVotes+" 票赞成");
                    Line(3,"本人签署",c.Seals.Count+" / "+c.People.Length);
                    Line(4,"执行进度",c.Steps.Count(s=>s.Done>0)+" / "+r.Steps.Length+" 项有回执");
                    Line(5,"驻地托管",c.Escrow+" 金");
                    if(insider)Key(1,"编排制度",()=>Select(-12));
                    break;
                case -8:
                    int i=cursor%r.Steps.Length;
                    var s=r.Steps[i];
                    detail.text=Describe(c,i,insider).Text;
                    Line(0,"第 "+(i+1)+" 项",Term(s.Action));
                    Line(1,"主办",c.Names[s.Actor]);
                    Line(2,"协同",s.Partner>=0?c.Names[s.Partner]:"—");
                    Line(3,"实绩",c.Steps[i].Done+" / "+s.Count+" 次 · 权重 "+s.Weight);
                    Line(4,"验收",c.Steps[i].Skipped?"跳过":c.Steps[i].Passed+" 次合格");
                    Line(5,"全案成绩",c.Score+" / 100 分");
                    Key(1,"下一项",()=>cursor++);
                    break;
                case -10:
                    var award=g.Awards?.LastOrDefault(a=>a.Source==c.Id);
                    if(r.Clauses.Length>0)
                    {
                        int j=cursor%r.Clauses.Length;
                        detail.text=Covenant(c,j).Text;
                        Line(0,"立约人",c.Names[r.Clauses[j].Actor]);
                        Line(1,"签署",c.Seals.Contains(c.Person(r.Clauses[j].Actor))?"已签":"未签");
                        Line(2,"核查",c.Breaches.ContainsKey(j)?"有违约凭据":c.Fulfilled.Contains(j)?"已履行":"未见违约");
                        Key(1,"下一条",()=>cursor++);
                    }
                    Line(3,"拟授资格",r.Award);
                    Line(4,"受领人",r.Award==null?"—":c.Names[r.Recipient]);
                    Line(5,"效力",award==null?"尚未颁授":award.Revoked?"已撤销":QualifiedBy(g,award.Person,award.Title)?"有效":"已到期");
                    break;
                case -11:
                    var h=c.Hearings.LastOrDefault();
                    var payments=c.Paid??r.Divide(c.Credits);
                    int role=cursor%c.People.Length;
                    Line(0,"约定总额",r.Budget+" 金 · 托管 "+c.Escrow+" 金");
                    Line(1,c.Names[role],"贡献 "+c.Credits[role]+" · "+(c.Paid==null?"拟付 ":"实付 ")+payments[role]+" 金");
                    Line(2,"主张",h?.Claim);
                    Line(3,"当事人",h==null?"—":Name(h.Claimant)+" 与 "+Name(h.Against));
                    Line(4,"举证",h==null?"—":h.Evidence==0?"尚无凭据":"第 "+h.Evidence+" 号凭据");
                    Line(5,"裁决",h==null?"无争议":h.Judge==0?"待回避核查":Name(h.Judge)+(h.Upheld?" · 异议成立":" · 证据不足"));
                    Key(1,"下一人",()=>cursor++);
                    break;
                case -13:
                    Operate(g,b,c,officer);
                    return;
                case -14:
                    var proofs=c.Proofs.Where(p=>person==0 || Current.CanCite(g,b,c,Person(person),p)).Reverse().Skip(cursor%Math.Max(1,(c.Proofs.Count+5)/6)*6).Take(6);
                    int rowIndex=0;
                    foreach(var p in proofs)Line(rowIndex++,"凭据 "+p.Id,Name(p.Person)+" · "+Term(p.Action)+(p.Space>0?" · 异界":" · 本地"));
                    Key(1,"下一页",()=>cursor++);
                    break;
            }
        }
        Key(2,"下一卷",()=>Select(chapter switch{-11=>-14,-15=>-7,_=>chapter-1}));
        if(insider && c!=null)Key(3,"办理",()=>Select(-13));
    }

    private void Operate(Association g,Lodge b,Proceeding c,Actor officer)
    {
        var persons=g.Roster.Take(1024).Select(Person).Where(a=>Present(a,b)).Take(128).ToArray();
        if(persons.Length==0)return;
        var actor=persons[cursor%persons.Length];
        var target=Person(c.People[(setting/2)%c.People.Length]);
        var fact=c.Proofs.LastOrDefault(p=>p.Person==target?.id && c.Breaches.ContainsValue(p.Id));
        Line(0,"办理人",actor.getName());
        Line(1,"相关人",target?.getName());
        Line(2,"违约凭据",fact?.Id);
        var actions=new System.Collections.Generic.List<(string,Func<bool>)>();
        if(c.Stage==Stage.Debate)
        {
            actions.Add(("签署",()=>Current.Seal(g,b,actor)));
            actions.Add(("赞成",()=>Current.Decide(g,b,actor,true)));
            actions.Add(("反对",()=>Current.Decide(g,b,actor,false)));
            actions.Add(("执行决议",()=>Current.Ratify(g,b,actor)));
        }
        if(c.Stage is Stage.Review or Stage.Decided)
        {
            actions.Add(("结算",()=>Current.Pay(g,b,actor)));
            actions.Add((c.Hearings.Any(h=>h.Against==target?.id)?"申请复核":"提出异议",()=>Current.Challenge(g,b,actor,target,"请求核对履约与分配",fact?.Id??0)));
        }
        if(c.Stage==Stage.Contested)actions.Add(("裁决",()=>Current.Judge(g,b,actor)));
        if(c.Stage==Stage.Completed && c.Rule.Award!=null)actions.Add(("撤销资格",()=>Current.RevokeAward(g,b,actor,c.Id)));
        if(!c.Settled)actions.Add(("中止",()=>Current.Withdraw(g,b,actor)));
        Line(3,"职权",Current.Allowed(g,b,actor,Right.Sign)?"可签约":"一般成员");
        Line(4,"负责人",officer?.getName());
        Line(5,"状态",Term(c.Stage));
        Key(0,"议事",()=>Select(-7));
        Key(1,"换办理人",()=>cursor++);
        Key(2,"换操作",()=>setting++);
        if(actions.Count==0)return;
        var op=actions[setting%actions.Count];
        Key(3,op.Item1,()=>Result(op.Item2()));
    }

    /// <summary>编辑独立草稿。增加步骤、并行、签署、考核和分成可以逐项调整。</summary>
    private void Editor(Association g,Lodge b,Actor officer)
    {
        var people=g.Roster.Take(1024).Select(Person).Where(a=>Present(a,b)).Take(128).ToArray();
        if(people.Length==0)return;
        if(drafting!=g.Id || draftRule==null)
        {
            first=0;second=1;drafting=g.Id;
            draftRule=new Procedure{Title="驻地章程"};
        }
        var r=draftRule;
        var step=r.Steps.LastOrDefault();
        var choices=ActivitiesList().Where(a=>!TryService(a,out var kind)||(g.Rule.Goals&kind)!=0).ToArray();
        var a=people[first%people.Length];
        var other=people[second%people.Length];
        var ids=new[]{a.id,other.id}.Distinct().ToArray();
        string action=choices[cursor%choices.Length];
        void Add()
        {
            if(r.Steps.Length>=32)return;
            var s=new Step{Action=action,Partner=PairRequired(action)?1:-1};
            if(action is "Test" or "Sustain")s.Verify=new Condition{Measure="Present"};
            r.Steps=r.Steps.Append(s).ToArray();
        }
        var operations=new (string,Action)[]{
            ("更换行为",()=>cursor++),("加入步骤",Add),("撤回末项",()=>r.Steps=r.Steps.Take(Math.Max(0,r.Steps.Length-1)).ToArray()),
            ("更换主办",()=>first++),("更换协同",()=>second++),
            ("取本地委托",()=>
            {
                var option=b.Options?.FirstOrDefault(p=>p.Service.ToString()==step?.Action);
                if(option==null){Result(false);return;}
                step.Contract=option.Contract;step.World=option.World;step.Target=option.Target;step.Subject=option.Subject;
                Result(true);
            }),
            ("对调职责",()=>{if(step!=null){step.Actor=1-step.Actor;if(step.Partner>=0)step.Partner=1-step.Partner;}}),
            ("顺序或并行",()=>{if(step!=null)step.After=step.After==null?Array.Empty<int>():null;}),
            ("次数加一",()=>{if(step!=null)step.Count=step.Count%10+1;}),
            ("调整验收",()=>{if(step!=null){step.Assessment=true;step.Verify=new Condition{Measure="Health",Role=step.Actor,Value=step.Verify==null?10:step.Verify.Value%100+10};}}),
            ("调整前提",()=>{if(step!=null)step.When=new Condition{Measure="Merit",Role=step.Actor,Value=step.When?.Value%10+1??1};}),
            ("调整表决",()=>r.Consent=(Consent)(((int)r.Consent+1)%5)),
            ("增列禁令",()=>{if(r.Clauses.Length<16)r.Clauses=r.Clauses.Append(new Clause{Duty=Duty.Forbid,Action=action}).ToArray();}),
            ("增列义务",()=>{if(r.Clauses.Length<16)r.Clauses=r.Clauses.Append(new Clause{Action=action}).ToArray();}),
            ("提高预算",()=>r.Budget=(r.Budget+2)%42),
            ("按功分配",()=>r.Shares=ids.Select((_,i)=>new Portion{Role=i,Basis=Share.Contribution}).ToArray()),
            ("授予资格",()=>{r.Award=Term(action)+"资质";r.Recipient=step?.Actor??0;}),
            ("领取人",()=>r.Recipient=1-r.Recipient),
            ("调整有效期",()=>r.ValidFor=(r.ValidFor+120)%720),
            ("调整册名",()=>r.Title=Term(action)+"章程"),
            ("抄入成例",()=>{if(g.Statutes?.Count>0)draftRule=CopyRule(g.Statutes[cursor%g.Statutes.Count]);}),
            ("修订本案",()=>{if(b.Matter!=null){draftRule=RevisionOf(b.Matter);}}),
            ("立为成例",()=>Result(Current.Adopt(g,b,officer,g,r))),
            ("提交提案",()=>Result(Current.Propose(g,b,a,r,ids,false)!=null)),
            ("协商改稿",()=>Result(Current.AmendDraft(g,b,a,r,ids)!=null)),
            ("本人签署",()=>r.RequireSeal=!r.RequireSeal),
            ("公开或保密",()=>r.Private=!r.Private),
            ("按份平分",()=>r.Shares=ids.Select((_,i)=>new Portion{Role=i,Basis=Share.Equal}).ToArray()),
            ("调整及格线",()=>r.Pass=r.Pass>10?r.Pass-10:100),
            ("调整权重",()=>{if(step!=null)step.Weight=step.Weight%10+1;}),
            ("提高优先度",()=>r.Priority=(r.Priority+10)%110),
            ("调整需求",()=>r.Admission=r.Admission==null?new Condition{Measure="Danger"}:
                r.Admission.Measure=="Danger"?new Condition{Measure="Faithful",Value=0,Test=Test.Equal}:null),
            ("增加重试",()=>{if(step!=null)step.Retry=(step.Retry+1)%9;}),
            ("可选步骤",()=>{if(step!=null)step.Optional=!step.Optional;}),
            ("撤回承诺",()=>r.Clauses=r.Clauses.Take(Math.Max(0,r.Clauses.Length-1)).ToArray()),
            ("补救行为",()=>{if(r.Clauses.Length>0)r.Clauses.Last().Remedy=action;}),
            ("调整期限",()=>r.Term=r.Term%720+120),
            ("清空草稿",()=>draftRule=null)
        };
        var op=operations[setting%operations.Length];
        caption.text=(r.Private?"密议 · ":"编排 · ")+r.Title+" · "+r.Edition;
        detail.text=string.Join(" → ",r.Steps.Select(s=>Term(s.Action)+"×"+s.Count));
        if(r.Award!=null)detail.text+="\n"+r.Award+" · "+(r.Recipient==0?a:other).getName()+
            (r.ValidFor>0?" · "+r.ValidFor:" · 长期");
        Line(0,"主办与协同",a.getName()+" · "+other.getName());
        Line(1,"待选行为",Term(action));
        Line(2,"末项",step==null?"—":Term(step.Action)+(step.After==null?" · 顺序":" · 并行")+" · 权重 "+step.Weight+" · 重试 "+step.Retry);
        Line(3,Voting(r.Consent),r.Clauses.Length+" 条承诺 · "+r.Pass+" 分"+(r.RequireSeal?" · 须签":""));
        Line(4,"经费",r.Budget+" 金 · "+r.Shares.Length+" 份分配");
        Line(5,"操作",op.Item1);
        hint.text=note??("优先度 "+r.Priority+" · "+(r.Admission==null?"常规":Term(r.Admission.Measure))+" · 所需功绩 "+(step?.When?.Value??0)+" · 验收 "+(step?.Verify==null?"—":Term(step.Verify.Measure)+" ≥ "+step.Verify.Value));
        Key(1,"上一操作",()=>setting=(setting+operations.Length-1)%operations.Length);
        Key(2,"下一操作",()=>setting++);
        Key(3,op.Item1,op.Item2);
    }
}
