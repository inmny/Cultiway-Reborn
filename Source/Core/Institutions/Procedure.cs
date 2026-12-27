using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Core.Institutions;

/// <summary>缺少资料与已证实不成立分开。任何一项都不能由文字反推。</summary>
public enum Truth { Unknown, No, Yes }
public enum Test { AtLeast, AtMost, Equal, All, Any, Not, Count }
public enum Consent { Director, Majority, Weighted, Unanimous, Review }
public enum Stage { Debate, Running, Review, Contested, Decided, Completed, Rejected, Expired }
public enum Duty { Require, Forbid }
public enum Share { Fixed, Equal, Contribution, Reserve }

/// <summary>叶子只读指定角色的量值。组合项可以继续嵌套，计数时未知分支保留上下界。</summary>
public sealed class Condition
{
    public string Measure, Key;
    public int Role, Value=1;
    public Test Test;
    public Condition[] Parts;

    public Truth Check(Func<Condition,int?> read)
    {
        if (Parts == null)
        {
            int? actual = read(this);
            if (!actual.HasValue) return Truth.Unknown;
            bool pass = Test switch
            {
                Test.Equal => actual.Value == Value,
                Test.AtMost => actual.Value <= Value,
                _ => actual.Value >= Value
            };
            return pass ? Truth.Yes : Truth.No;
        }
        int yes=0, unknown=0;
        foreach (var part in Parts)
        {
            var result=part.Check(read);
            if (Test==Test.Not) return result==Truth.Unknown ? result : result==Truth.Yes ? Truth.No : Truth.Yes;
            if (result==Truth.Yes) yes++;
            if (result==Truth.Unknown) unknown++;
        }
        int needed=Test==Test.All ? Parts.Length : Test==Test.Any ? 1 : Value;
        return yes>=needed ? Truth.Yes : yes+unknown<needed ? Truth.No : Truth.Unknown;
    }

    internal bool Valid(int roles, Func<string,bool> known, ref int remaining, int depth=0)
    {
        if (--remaining<0 || depth>8 || !Enum.IsDefined(typeof(Test),Test)) return false;
        if (Parts==null) return (uint)Role<roles && Test<=Test.Equal && !string.IsNullOrWhiteSpace(Measure) &&
            known(Measure) && (Key?.Length??0)<=256;
        if (Parts.Length==0 || Test<Test.All || Test==Test.Not && Parts.Length!=1 ||
            Test==Test.Count && (Value<1 || Value>Parts.Length)) return false;
        foreach(var p in Parts)
            if(p==null || !p.Valid(roles,known,ref remaining,depth+1))return false;
        return true;
    }
}

/// <summary>省略前项时顺序执行，空数组可并行。前项只允许引用排在自己前面的步骤。</summary>
public sealed class Step
{
    public string Action, Subject;
    public int Actor, Partner=-1, Count=1, Weight=1, Minimum=1, Retry, Target=-1;
    public long World, Contract;
    public int[] After;
    public Condition When, Verify;
    public bool Optional, AnyPrior, Assessment;
    public double Duration;
}

/// <summary>承诺按发表的行为和对象核对。例外情况未知时不定罪。</summary>
public sealed class Clause
{
    public int Actor, Other=-1;
    public Duty Duty;
    public string Action, Subject, Remedy;
    public Condition Except;
}

/// <summary>固定款先支付，其余按份数分配，留存和舍入余数归出资地。</summary>
public sealed class Portion
{
    public int Role, Units=1;
    public Share Basis;
}

/// <summary>可传抄的制度只引用角色序号、内容键和授权目标。实际执行另存一份定稿。</summary>
public sealed class Procedure
{
    public string Title, Award, Goal, License;
    public int Priority, Edition=1, Pass=100, Budget, Recipient, Quorum=1;
    public Consent Consent;
    public double Term=360, ValidFor;
    public Condition Admission, Outcome;
    public Step[] Steps=Array.Empty<Step>();
    public Clause[] Clauses=Array.Empty<Clause>();
    public Portion[] Shares=Array.Empty<Portion>();
    public bool Private, RequireSeal;

    /// <summary>装配前统一检查规模、角色、循环、费用及所有引用。旧版存档的内容键由宿主提供。</summary>
    internal bool Valid(int roles,Func<string,bool> measure,Func<string,bool> action)
    {
        bool Role(int index)=>(uint)index<roles;
        bool Key(string key)=>!string.IsNullOrWhiteSpace(key) && key.Length<=256 && action(key);
        int remaining=128;
        bool Rule(Condition c)=>c==null || c.Valid(roles,measure,ref remaining);
        if (Priority is <0 or >100 || roles is <1 or >16 || string.IsNullOrWhiteSpace(Title) || Title.Length>64 || Edition<1 ||
            License!=null && (string.IsNullOrWhiteSpace(Award)||License.Length>256) ||
            (Goal?.Length??0)>96 || (Award?.Length??0)>64 || !Role(Recipient) ||
            Budget is <0 or >1000000 || Pass is <1 or >100 || Quorum is <1 or >1024 ||
            !double.IsFinite(Term) || Term<=0 || !double.IsFinite(ValidFor) || ValidFor<0 ||
            !Enum.IsDefined(typeof(Consent),Consent) || !Rule(Admission) || !Rule(Outcome) ||
            Steps==null || Steps.Length is <1 or >32 || Clauses==null || Clauses.Length>16 ||
            Shares==null || Shares.Length>32) return false;
        for (int i=0;i<Steps.Length;i++)
        {
            var s=Steps[i];
            if (s==null || !Key(s.Action) || !Role(s.Actor) || s.Partner!=-1 && !Role(s.Partner) ||
                s.Minimum<1 || s.Count is <1 or >1000 || s.Weight is <1 or >1000 || s.Retry is <0 or >8 ||
                (s.Subject?.Length??0)>256 || s.Duration<0 || !double.IsFinite(s.Duration) || s.Duration>Term ||
                s.After!=null && (s.After.Length>i || s.After.Any(j=>(uint)j>=i)) || !Rule(s.When) || !Rule(s.Verify))return false;
        }
        foreach (var c in Clauses)
            if(c==null || !Role(c.Actor) || c.Other!=-1 && !Role(c.Other) || !Key(c.Action) ||
               c.Remedy!=null && !Key(c.Remedy) || !Rule(c.Except) || !Enum.IsDefined(typeof(Duty),c.Duty))return false;
        return Shares.All(s=>s!=null && Role(s.Role) && s.Units is >0 and <=1000000 &&
            Enum.IsDefined(typeof(Share),s.Basis)) && Shares.Where(s=>s.Basis==Share.Fixed).Sum(s=>s.Units)<=Budget;
    }

    /// <summary>只读分配方案。按贡献分配时没有贡献者不分，整体余量留在原账户。</summary>
    internal int[] Divide(int[] credits)
    {
        var payments=new int[credits.Length];
        int rest=Budget;
        long sum=0;
        long Weight(Portion s)=>(long)s.Units*(s.Basis==Share.Contribution ? Math.Min(1000000,Math.Max(0,credits[s.Role])):1);
        foreach(var part in Shares)
        {
            if(part.Basis==Share.Fixed){payments[part.Role]+=part.Units;rest-=part.Units;}
            else sum+=Weight(part);
        }
        if(sum>0) foreach(var part in Shares)
            if(part.Basis==Share.Equal || part.Basis==Share.Contribution)
                payments[part.Role]+=(int)(rest*Weight(part)/sum);
        return payments;
    }
}

/// <summary>已经产生的凭据只记事实，不保存委托、人物对象或语言文本。</summary>
internal sealed class Proof
{
    public long Id, Person, Other, Space;
    public string Action, Subject;
    public int Amount, Step=-1;
    public double At;
}

internal sealed class Progress
{
    public int Done, Failed, Passed;
    public bool Skipped;
    public double Since=-1;
}

/// <summary>当事人陈述和第三方认定分开保存。争议可指向一项义务或一次分配。</summary>
internal sealed class Appeal
{
    public long Claimant, Against, Judge, Prior, Evidence;
    public string Claim;
    public bool Upheld;
    public int Role=-1;
}

/// <summary>决议、履行和结算使用同一份快照，修订不会改写旧案。</summary>
internal sealed class Proceeding
{
    public long Id, Site, Author, Officer, Version, Previous;
    public long[] People;
    public Procedure Rule;
    public Stage Stage;
    public int Escrow, TotalVotes, Score;
    public double Due, Started;
    public Dictionary<long,int> Votes=new();
    public Dictionary<long,int> Electors=new();
    public string[] Names;
    public bool Auto;
    public List<long> Seals=new();
    public Progress[] Steps;
    public int[] Credits, Paid;
    public List<Proof> Proofs=new();
    public Dictionary<long,Dictionary<string,int>> Counts=new();
    public Dictionary<int,long> Breaches=new();
    public List<int> Fulfilled=new();
    public List<Appeal> Hearings=new();
    public bool Settled => Stage is Stage.Completed or Stage.Rejected or Stage.Expired;
    internal long Person(int role)=>role<0?0:People[role];
    internal bool Complete(int i)=>Steps[i].Done>=Rule.Steps[i].Count;
    internal bool Ready(int i)
    {
        if(Steps[i].Skipped || Complete(i))return false;
        bool Ended(int j)=>Complete(j)||Steps[j].Skipped;
        var s=Rule.Steps[i];
        return s.After==null ? i==0 || Ended(i-1) : s.AnyPrior && s.After.Length>0 ?
            s.After.Any(Complete) : s.After.All(Ended);
    }

    internal int Mark()
    {
        int total=0, earned=0;
        for(int i=0;i<Steps.Length;i++)
        {
            if(Steps[i].Skipped)continue;
            var s=Rule.Steps[i];
            total+=s.Weight;
            earned+=s.Weight*Math.Min(Steps[i].Passed,s.Count)/s.Count;
        }
        return total==0 ? 0 : 100*earned/total;
    }
}
