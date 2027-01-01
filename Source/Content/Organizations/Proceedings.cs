using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Institutions;
using Cultiway.Core.Knowledge;
using Cultiway.Content.Knowledge;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    // 登记一次实际行为，课程、誓言、结业、研究与委托均可订阅。
    private static readonly HashSet<string> Observations=new()
    {
        "Learn","Effect","Trial","Result","Write","Harm","Amend","Depart","Return",
        "Strike","Test","Meet","Sustain","Publish"
    };

    /// <summary>初始化时登记可作凭据的动作。出具和核验仍由原制度共用同一个收件箱。</summary>
    internal static void Recognize(params string[] actions) => Observations.UnionWith(actions);

    /// <summary>后台只投递编号、数据键和数量。世界提交点才读取人、条款和账本。</summary>
    private readonly struct Listener(long group,long site,long id)
    {
        internal readonly long Group=group,Site=site,Case=id;
    }
    private readonly struct Signal(Listener target,long who,long other,string action,string subject,int count,long? space)
    {
        internal readonly Listener Listener=target;
        internal readonly long Who=who, Other=other;
        internal readonly string Action=action, Subject=subject;
        internal readonly int Count=count;
        internal readonly long? Space=space;
    }
    [JsonIgnore] private readonly ConcurrentDictionary<long,Listener[]> listeners=new();
    [JsonIgnore] private readonly ConcurrentQueue<Signal> inbox=new();

    private void Subscribe(Association g,Lodge b,Proceeding c)
    {
        foreach(long id in c.People)
        {
            var row=new Listener(g.Id,b.Id,c.Id);
            listeners[id]=listeners.TryGetValue(id,out var old)?old.Append(row).Distinct().ToArray():new[]{row};
        }
    }

    private void Unsubscribe(Proceeding c)
    {
        foreach(long id in c.People)
        {
            if(!listeners.TryGetValue(id,out var old))continue;
            if(old.Length==1 && old[0].Case==c.Id)listeners.TryRemove(id,out _);
            else listeners[id]=old.Where(i=>i.Case!=c.Id).ToArray();
        }
    }

    internal static bool Listening(long actor)=>Current.listeners.ContainsKey(actor);

    /// <summary>外部系统只负责报告已发生的事实。没有关联事项时不构造证据和文本。</summary>
    internal static void Observe(long who,string action,string subject=null,long other=0,int count=1,long? space=null)
    {
        var registry=Current;
        if(count<=0 || !registry.listeners.TryGetValue(who,out var recipients))return;
        foreach(var listener in recipients)
            registry.inbox.Enqueue(new Signal(listener,who,other,action,subject,count,space));
    }

    private void ReadInbox(int limit=256)
    {
        for(int n=0;n<limit && inbox.TryDequeue(out var item);n++)
        {
            var g=Get(item.Listener.Group);
            var b=g?.At(item.Listener.Site);
            if(b?.Matter is not {Settled:false} c || c.Id!=item.Listener.Case || !Owned(g,b) ||
                Person(item.Who) is not { } person || !Contains(g,person))continue;
            long space=item.Space??Where(person);
            if(space==b.Space)
            {
                if(!Present(person,b))continue;
            }
            else if(space<=0 || !c.Rule.Steps.Where((s,i)=>s.World==space && c.Person(s.Actor)==item.Who &&
                s.Action=="Explore" && (c.Complete(i) || item.Action=="Depart" && b.Work?.StepIndex==i)).Any())continue;
            Accept(g,b,c,item.Who,item.Other,item.Action,item.Subject,item.Count,-1,space);
        }
    }

    private static bool Matches(string action,string key,long id,long other, Proof fact)=>
        fact.Action==action && fact.Person==id && (other==0 || fact.Other==other) &&
        (string.IsNullOrEmpty(key)||fact.Subject==key);

    /// <summary>一次真实行为只推进一个就绪步骤，允许同一份证据同时核对多项承诺。</summary>
    private void Accept(Association g,Lodge b,Proceeding c,long who,long other,string action,string key,int amount,int designated=-1,long? space=null)
    {
        if(c.Stage is not (Stage.Running or Stage.Review or Stage.Contested or Stage.Decided) || Now(b)>=c.Due)return;
        var read=new Reading(this,g,b,c);
        var proof=new Proof{Person=who,Other=other,Action=action,Subject=key,Amount=amount,At=Now(b),Space=space??b.Space};
        bool used=false;
        for(int i=0;i<c.Rule.Clauses.Length;i++)
        {
            var clause=c.Rule.Clauses[i];
            if(c.Person(clause.Actor)!=who)continue;
            if(c.Breaches.ContainsKey(i) && clause.Remedy==action)
            {
                var original=c.Proofs.Find(p=>p.Id==c.Breaches[i]);
                if(original!=null && (original.Other==0 || original.Other==other))
                {
                    c.Breaches.Remove(i);
                    used=true;
                    Note(g,b,"Remedy",Person(who),c.Rule.Title);
                }
            }
            if(!Matches(clause.Action,clause.Subject,who,c.Person(clause.Other),proof))continue;
            if(clause.Duty==Core.Institutions.Duty.Forbid && clause.Except!=null &&
                read.Check(clause.Except)!=Truth.No)continue;
            used=true;
            if(clause.Duty==Core.Institutions.Duty.Require)
            {
                if(!c.Fulfilled.Contains(i))c.Fulfilled.Add(i);
            }
            else if(!c.Breaches.ContainsKey(i))
            {
                proof.Id=proof.Id==0?++Sequence:proof.Id;
                c.Breaches[i]=proof.Id;
                Note(g,b,"Breach",Person(who),c.Rule.Title);
            }
        }
        for(int i=0;i<c.Steps.Length && c.Stage==Stage.Running;i++)
        {
            if(designated>=0 && i!=designated || !c.Ready(i))continue;
            var step=c.Rule.Steps[i];
            if(!Matches(step.Action,step.Subject,c.Person(step.Actor),c.Person(step.Partner),proof) ||
                step.Minimum>proof.Amount || step.World!=0 && designated<0 && proof.Space!=step.World ||
                (designated<0 && read.Check(step.When)!=Truth.Yes))continue;
            var verification=read.Check(step.Verify);
            if(verification==Truth.Unknown || verification==Truth.No && !step.Assessment)continue;
            bool pass=verification==Truth.Yes;
            if(pass)c.Steps[i].Passed++;
            used=true;
            proof.Step=i;
            c.Steps[i].Done++;
            c.Credits[step.Actor]+=step.Weight;
            if(step.Partner>=0)c.Credits[step.Partner]++;
            break;
        }
        if(!used)return;
        if(!c.Counts.TryGetValue(who,out var totals))c.Counts[who]=totals=new();
        totals[action]=totals.TryGetValue(action,out int seen)?seen+1:1;
        if(proof.Id==0)proof.Id=++Sequence;
        if(c.Proofs.Count>=96)
        {
            int old=c.Proofs.FindIndex(p=>!c.Breaches.ContainsValue(p.Id) && !c.Hearings.Any(h=>h.Evidence==p.Id));
            if(old>=0)c.Proofs.RemoveAt(old);
        }
        c.Proofs.Add(proof);
        c.Score=c.Mark();
        if(proof.Step>=0) Note(g,b,"Witness",Person(who),action,c.Steps[proof.Step].Done);
    }

    /// <summary>只把可执行的步骤交给原事务。其他步骤等待真实世界回执；持续条件中断则重新计时。</summary>
    private void Advance(Association g,Lodge b)
    {
        if(b.Matter is not {Settled:false} c)return;
        if(c.Version!=b.Version || !Accessible(g,b) || Now(b)>=c.Due)
        {
            Abort(g,b,Stage.Expired);
            return;
        }
        if(c.Stage==Stage.Debate)
        {
            if(c.Auto)Discuss(g,b,c);
            return;
        }
        if(c.Stage==Stage.Review && c.Auto && c.Breaches.Count==0){Pay(g,b,Person(c.Officer));return;}
        if(c.Stage!=Stage.Running)return;
        var read=new Reading(this,g,b,c);
        for(int i=0;i<c.Steps.Length;i++)
        {
            if(c.Settled || !c.Ready(i))continue;
            var step=c.Rule.Steps[i];
            var state=c.Steps[i];
            var when=read.Check(step.When);
            if(when!=Truth.Yes)
            {
                state.Since=-1;
                if(step.Optional && when==Truth.No)state.Skipped=true;
                continue;
            }
            if(step.Action is "Test" or "Sustain")
            {
                var verification=read.Check(step.Verify);
                if(verification==Truth.Unknown || verification==Truth.No && (!step.Assessment || step.Action=="Sustain") ||
                    !Present(Person(c.Person(step.Actor)),b))
                {state.Since=-1;continue;}
                if(state.Since<0)state.Since=Now(b);
                if(Now(b)-state.Since>=step.Duration)
                {
                    Accept(g,b,c,c.Person(step.Actor),c.Person(step.Partner),step.Action,step.Subject,1,i);
                    state.Since=-1;
                }
                continue;
            }
            if(b.Work!=null || !TryService(step.Action,out var service))continue;
            var actor=Person(c.Person(step.Actor));
            var partner=Person(c.Person(step.Partner));
            if(!Available(g,b,actor) || step.Partner>=0 && !Available(g,b,partner))continue;
            if(Dispatch(g,b,Person(c.Officer),service,actor,partner,step.Target,step.World,step.Contract,step.Subject,c.Id,i))
                state.Since=Now(b);
        }
        if(b.Work!=null || c.Settled)return;
        c.Score=c.Mark();
        if(c.Steps.Where((s,i)=>!s.Skipped && !c.Complete(i)).Any())return;
        if(c.Score<c.Rule.Pass || !c.Steps.Any(s=>s.Done>0)){Abort(g,b,Stage.Rejected);return;}
        if(read.Check(c.Rule.Outcome)!=Truth.Yes)return;
        for(int i=0;i<c.Rule.Clauses.Length;i++)
            if(c.Rule.Clauses[i].Duty==Core.Institutions.Duty.Require && !c.Fulfilled.Contains(i) &&
                (c.Rule.Clauses[i].Except==null || read.Check(c.Rule.Clauses[i].Except)!=Truth.Yes))return;
        c.Stage=Stage.Review;
        Note(g,b,"Review",Person(c.Officer),c.Rule.Title,c.Score);
        if(c.Auto && c.Breaches.Count==0)Pay(g,b,Person(c.Officer));
    }

    private void Abort(Association g,Lodge b,Stage reason)
    {
        if(b?.Matter is not {Settled:false} c)return;
        c.Stage=reason;
        if(b.Work?.Matter==c.Id)Cancel(g,b,"议案中止");
        b.Gold+=c.Escrow;
        c.Escrow=0;
        Unsubscribe(c);
        Note(g,b,reason.ToString(),Person(c.Author),c.Rule.Title);
    }

    /// <summary>议事轮询只处理本轮有限选民。比较现有专长、利益和可负担性。</summary>
    private void Discuss(Association g,Lodge b,Proceeding c)
    {
        int n=0;
        foreach(var pair in c.Electors)
        {
            if(c.Votes.ContainsKey(pair.Key))continue;
            var actor=Person(pair.Key);
            if(!Present(actor,b)||!g.Members.TryGetValue(pair.Key,out var m))continue;
            if(n++>=12)break;
            bool interest=c.Rule.Steps.Any(s=>TryService(s.Action,out var kind)&&(m.Interest&kind)!=0);
            Decide(g,b,actor,b.Gold>=c.Rule.Budget && (interest || c.People.Contains(actor.id) || actor.id==b.Governor));
            if(c.Settled)return;
        }
        Ratify(g,b,Person(b.Governor));
    }

    /// <summary>未公开的原始证据只向亲历者、同案签署人及有权审理人出示。</summary>
    internal bool CanCite(Association g,Lodge b,Proceeding c,Actor viewer,Proof proof) =>
        Contains(g,viewer) && (!c.Rule.Private || proof.Person==viewer.id || proof.Other==viewer.id ||
            c.Seals.Contains(viewer.id) || Allowed(g,b,viewer,Right.Govern) || Allowed(g,b,viewer,Right.Sign) ||
            c.Breaches.ContainsValue(proof.Id) && g.Members.TryGetValue(viewer.id,out var m) && m.Site==b.Id);

    /// <summary>申诉限一次。书记不能把指控直接写成判决，争议期间不划款。</summary>
    internal bool Challenge(Association g,Lodge b,Actor claimant,Actor against,string claim,long evidence)
    {
        if(!Owned(g,b)||!Accessible(g,b)||b.Matter is not { } c || c.Stage is not (Stage.Review or Stage.Decided) ||
            !Present(claimant,b)||!Contains(g,claimant)||!Contains(g,against)||claimant==against && c.Stage!=Stage.Decided||
            !c.People.Contains(against.id) || Now(b)>=c.Due || string.IsNullOrWhiteSpace(claim)||claim.Length>96 ||
            evidence<0 || evidence>0 && c.Proofs.All(p=>p.Id!=evidence))return false;
        var prior=c.Hearings.LastOrDefault(h=>h.Against==against.id);
        if(prior==null && claimant==against || prior!=null &&
            (prior.Prior!=0 || prior.Claimant!=claimant.id && prior.Against!=claimant.id))return false;
        // 复核可以补充凭据，但不会因为当事人不再出示原件就抹去初审证据。
        if(prior?.Upheld==true && c.Breaches.ContainsValue(prior.Evidence))evidence=prior.Evidence;
        if(evidence>0 && !CanCite(g,b,c,claimant,c.Proofs.First(p=>p.Id==evidence)))return false;
        c.Hearings.Add(new Appeal{Claimant=claimant.id,Against=against.id,Claim=claim,Evidence=evidence,
            Prior=prior?.Judge??0,Role=Array.IndexOf(c.People,against.id)});
        c.Stage=Stage.Contested;
        Note(g,b,prior==null?"Challenge":"Appeal",claimant,c.Rule.Title);
        return true;
    }

    /// <summary>仅采信可追溯到当事人的凭据。裁决人、当事人和利益相关者必须分离。</summary>
    internal bool Judge(Association g,Lodge b,Actor judge)
    {
        if(!Owned(g,b)||b.Matter is not {Stage:Stage.Contested} c||!Present(judge,b)||!Contains(g,judge)||
            Now(b)>=c.Due||c.Version!=b.Version)return false;
        var h=c.Hearings.Last();
        if(judge.id==h.Prior || c.Hearings.Any(a=>a.Claimant==judge.id || a.Against==judge.id) ||
           c.Rule.Award!=null && c.Person(c.Rule.Recipient)==judge.id ||
           c.Rule.Shares.Any(s=>s.Basis!=Share.Reserve && c.Person(s.Role)==judge.id) ||
           !Allowed(g,b,judge,Right.Govern) && !Allowed(g,b,judge,Right.Sign))return false;
        var fact=c.Proofs.Find(p=>p.Id==h.Evidence);
        h.Judge=judge.id;
        h.Upheld=fact!=null && fact.Person==h.Against && c.Breaches.ContainsValue(fact.Id);
        c.Stage=Stage.Decided;
        Note(g,b,h.Upheld?"Upheld":"Dismiss",judge,c.Rule.Title);
        return true;
    }

    /// <summary>先核齐所有受款人和余额，再在一个世界提交点结算。判定违约者的份额回到出资地。</summary>
    internal bool Pay(Association g,Lodge b,Actor by)
    {
        if(!Owned(g,b)||!Accessible(g,b)||b.Matter is not { } c ||
           (!c.Auto || c.Rule.Budget!=0 || c.Rule.Award!=null) && (!Allowed(g,b,by,Right.Spend)||!Present(by,b)) || c.Stage is not (Stage.Review or Stage.Decided) ||
           c.Escrow!=c.Rule.Budget || Now(b)>=c.Due || c.Version!=b.Version)return false;
        // 同帧发起结算时先处理已到的事实，避免刚刚违约仍能领款。
        ReadInbox();
        if(!inbox.IsEmpty)return false;
        var forfeited=new HashSet<int>(c.Hearings.GroupBy(h=>h.Role).Select(rows=>rows.Last()).Where(h=>h.Upheld)
            .Select(h=>h.Role));
        if(c.Breaches.Keys.Any(i=>!forfeited.Contains(c.Rule.Clauses[i].Actor)))return false;
        int[] shares=c.Rule.Divide(c.Credits);
        foreach(int role in forfeited)shares[role]=0;
        if(!c.Auto && c.People.Any(id=>!Contains(g,Person(id))))return false;
        for(int i=0;i<shares.Length;i++)
        {
            if(shares[i]==0)continue;
            var actor=Person(c.People[i]);
            if(!Present(actor,b)||!Contains(g,actor)||actor.money>99999-shares[i])return false;
        }
        var recipient=Person(c.Person(c.Rule.Recipient));
        if(c.Rule.Award!=null && (!Contains(g,recipient)||!Present(recipient,b)))return false;
        int paid=shares.Sum();
        if(paid>c.Escrow)return false;
        c.Paid=shares;
        b.Gold+=c.Escrow-paid;
        b.Paid+=paid;
        c.Escrow=0;
        c.Stage=Stage.Completed;
        Unsubscribe(c);
        for(int i=0;i<shares.Length;i++)
            if(shares[i]>0)Person(c.People[i]).addMoney(shares[i]);
        if(!string.IsNullOrWhiteSpace(c.Rule.Award) && !forfeited.Contains(c.Rule.Recipient))
        {
            g.Awards??=new();
            g.Awards.RemoveAll(a=>a.Revoked || a.Site==b.Id && (a.Person==recipient.id && a.Title==c.Rule.Award ||
                a.Until>0 && a.Until<=Now(b)));
            g.Awards.Add(new Entitlement{Person=recipient.id,Title=c.Rule.Award,License=c.Rule.License,Source=c.Id,Site=b.Id,
                Until=c.Rule.ValidFor>0?Now(b)+c.Rule.ValidFor:0});
            Note(g,b,"Award",recipient,c.Rule.Award,c.Score);
        }
        Note(g,b,"Paid",by,c.Rule.Title,paid);
        if(!c.Rule.Private && !c.Auto)Log(g,"UnionDelivery",c.Rule.Title,by,b);
        return true;
    }
}
