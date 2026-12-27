using System;
using System.Linq;
using Cultiway.Core.Institutions;
using Cultiway.Core.Language;

namespace Cultiway.Content.Organizations;

/// <summary>只在阅卷时组织语言。公开摘要、逐条核验和具名发言使用同一组事实编号。</summary>
internal static class ProceedingText
{
    private const string Prefix="Cultiway.Procedure.";
    internal static string Term(object key)=>Words.Term(Prefix+key,Words.Term("Cultiway.Org."+key,key?.ToString()??""));
    internal static string Read(string key,params object[] args)=>Phrase.Term(Prefix+key,args).Write(WritingStyle.Plain,false);

    internal static string ConditionText(Proceeding c,Condition condition)
    {
        if(condition==null)return Term("Always");
        if(condition.Parts!=null)
            return Read(condition.Test.ToString(),Words.Current.Series(condition.Parts.Select(p=>ConditionText(c,p)).ToArray()),condition.Value);
        var label=Term(condition.Measure);
        if(!string.IsNullOrEmpty(condition.Key))label+="·"+Term(condition.Key);
        return Read(condition.Test.ToString(),c.Names[condition.Role],label,condition.Value);
    }

    internal static LanguageResult Describe(Proceeding c,int index,bool authorized)
    {
        var plan=new ContentPlan();
        var r=c.Rule;
        if(!authorized && r.Private)return plan.Write(WritingStyle.Plain);
        var about=new Referent("case/"+c.Id,Term(r.Title));
        void Add(Meaning m,string key,int weight,params object[] args)=>
            plan.Add(new Evidence(about,m,about.Key+"/"+key+"/"+index),Phrase.Term(Prefix+key,args),weight);
        if(index<0)
        {
            if(r.Goal!=null)Add(Meaning.Intent,"Goal",60,Term(r.Goal));
            Add(Meaning.State,"State",100,Term(c.Stage),c.Score,r.Pass);
            if(r.Outcome!=null)Add(Meaning.Condition,"GoalTest",50,ConditionText(c,r.Outcome));
            if(r.Award!=null && c.Stage!=Stage.Completed)Add(Meaning.Permission,"Credential",70,c.Names[r.Recipient],r.Award);
        }
        else
        {
            var s=r.Steps[index];
            if(s.When!=null)Add(Meaning.Condition,"Before",80,ConditionText(c,s.When));
            if(s.Partner<0)Add(Meaning.Intent,"Alone",100,c.Names[s.Actor],Term(s.Action),s.Count);
            else Add(Meaning.Intent,"Pair",100,c.Names[s.Actor],c.Names[s.Partner],Term(s.Action),s.Count);
            if(s.Verify!=null)Add(Meaning.Condition,"After",90,ConditionText(c,s.Verify));
        }
        return plan.Write(WritingStyle.Plain);
    }

    internal static LanguageResult Covenant(Proceeding c,int i)
    {
        var rule=c.Rule.Clauses[i];
        var plan=new ContentPlan();
        var proof=new Evidence(new Referent("actor/"+c.Person(rule.Actor),c.Names[rule.Actor]),
            Meaning.Obligation,"case/"+c.Id+"/clause/"+i);
        plan.Add(proof,Phrase.Term(Prefix+rule.Duty,c.Names[rule.Actor],Term(rule.Action)),100);
        if(rule.Except!=null)plan.Add(proof,Phrase.Term(Prefix+"Except",ConditionText(c,rule.Except)),95);
        if(rule.Remedy!=null)plan.Add(proof,Phrase.Term(Prefix+"Cure",Term(rule.Remedy)),80);
        return plan.Write(WritingStyle.Plain);
    }

    internal static LanguageResult Statement(Notice n)
    {
        var speaker=new Speaker(new Referent("actor/"+n.Actor,n.Who),null,null);
        var lines=new Exchange();
        var meaning=n.Kind switch
        {
            "Propose" or "Agree" or "Object"=>Meaning.Intent,
            "Seal"=>Meaning.Obligation,
            "Challenge" or "Appeal"=>Meaning.Claim,
            "Upheld" or "Dismiss"=>Meaning.Judgment,
            "Award" or "Withdrawn"=>Meaning.Permission,
            _=>Meaning.Event
        };
        lines.Speak(speaker,"minute/"+n.Id,speaker.Say("Council."+n.Kind,Term(n.Subject),n.Value),meaning);
        return lines.Read();
    }
}
