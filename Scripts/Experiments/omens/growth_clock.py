"""沿用聚落实验，区分突破之前已有支持、获授时间和年度截面。"""
import argparse
import json
from pathlib import Path
from settlements import activity_summary, run, survey


def observe(text, multiplier, ticks):
    source = survey(text, multiplier, activities=True)
    source = source.replace('scale.ticks = 1;', f'scale.ticks = {ticks};')
    source = source.replace('using Cultiway.Core;', '''using Cultiway.Core;
using Cultiway.Utils.Extension;
using Cultiway.Content.Components;
using Cultiway.Core.Progression;''')
    source = source.replace('    Survey.subject=world.', '''
    Survey.active=(System.Collections.IDictionary)Read(current,"Chosen");
    hooks.Patch(AccessTools.Method(typeof(Cultiway.Content.WakanResourceService),"Commit"),postfix:Watch("Flow"));
    hooks.Patch(AccessTools.Method(typeof(ProgressionService),"TryAdvanceFirst"),postfix:Watch("Tried"));
    hooks.Patch(AccessTools.Method(kind,"Sponsor"),postfix:Watch("Grant"));
    hooks.Patch(AccessTools.Method(typeof(ProgressionLifecycle),"PublishCommitted"),prefix:Watch("Before"));
    ProgressionLifecycle.RegisterCommitted(Survey.Level);
    Survey.subject=world.''').replace('    hooks.UnpatchSelf();', '''
    ProgressionLifecycle.UnregisterCommitted(Survey.Level);
    hooks.UnpatchSelf();''')
    source = source.replace('reportAt+=WorldCalendar.DaySeconds*360;', '''
            reportAt+=WorldCalendar.DaySeconds*360;
            Survey.Observe();''')
    source = source.replace('    var data = new {', '    var data = new {Survey.flow,Survey.detail,Survey.awards,Survey.entries,')
    return source.replace('    static readonly Dictionary<long,double>', '''
    public static System.Collections.IDictionary active;
    public static Dictionary<string,int> detail=new();
    public static Dictionary<string,double> flow=new();
    public static List<object> awards=new(),entries=new();
    static Stack<bool> prior=new();
    public static void Before(ProgressionCommittedEvent __0)=>prior.Push(active.Contains(__0.Actor.Base.id));
    public static void Level(ProgressionCommittedEvent e){
        var a=e.Actor.Base;
        bool supported=prior.Pop();
        if(!a.asset.civ || e.Mode!=ProgressionMode.Natural)return;
        Count(detail,(supported?"help.":"base.")+e.TransitionId);
        if(e.Kind==ProgressionKind.Major)
            entries.Add(new{a.id,e.TransitionId,e.FromLevel,e.ToLevel,supported,after=active.Contains(a.id),
                year=WorldCalendar.Year(World.world.getCurWorldTime())});
    }
    public static void Tried(ActorExtend __0, ProgressionResult __result){
        if(__0.Base.asset.civ)Count(detail,"attempt."+__result.TransitionId+"."+__result.Code);
    }
    public static void Grant(long __0,bool __result){
        if(!__result)return;
        var a=World.world.units.get(__0);
        int x=-1;
        if(a!=null&&a.TryGetExtend(out var p)&&p.TryGetComponent(out Xian data))x=data.level;
        awards.Add(new{id=__0,x,kind=a?.asset?.id,year=WorldCalendar.Year(World.world.getCurWorldTime())});
    }
    public static void Flow(ActorExtend __0,float __2,float __3,Cultiway.Content.WakanMutationKind __4){
        var a=__0?.Base;
        if(a==null||!a.asset.civ||__2==__3)return;
        string k=active.Contains(a.id)?"help.":"base.";
        float cap=a.stats[Cultiway.Content.BaseStatses.MaxWakan.id];
        if(cap<=0)return;
        if(__2<cap-.1f&&__3>=cap-.1f)Count(detail,k+"filled");
        if(__2>=cap-.1f&&__3<cap-.1f)Count(detail,k+"fromFull."+__4);
        k+=__4;
        flow[k]=(flow.TryGetValue(k,out double v)?v:0)+__3-__2;
    }
    public static void Observe(){
        foreach(var a in World.world.units.getSimpleList()){
            if(!a.isAlive()||!a.asset.civ||!a.TryGetExtend(out var p)||!p.TryGetComponent(out Xian x))continue;
            string key=active.Contains(a.id)?"help.":"base.";
            Count(detail,key+"years");
            var next=Cultiway.Content.Cultisyses.Xian.QueryProgression(p);
            Count(detail,key+"gate."+(next.Gate.Reason??next.Gate.State.ToString()));
            if(x.wakan>=a.stats[Cultiway.Content.BaseStatses.MaxWakan.id]-.1f)Count(detail,key+"full");
        }
    }
    static readonly Dictionary<long,double>''')


def check(root, target, name, world, day, multiplier, ticks, years, fixed):
    plan = dict(mode='prepared', seconds=years * 360 * day, daySeconds=day, timeout=3600,
                sample=360 * day, detail=2, save=True, largeStep=not fixed,
                fixedStep=fixed, seed=82417, speed='x40')
    result = run(plan, root / world, target, name, setup=lambda s: observe(s, multiplier, ticks))
    summary = activity_summary(result)
    summary.update(multiplier=multiplier, ticks=ticks, day=day, years=years, fixed=fixed,
                   world=world, citizenAdvances=len(result['entries']),
                   supported=sum(x['supported'] for x in result['entries']),
                   supportedXian=sum(x['supported'] and x['TransitionId'].startswith('xian.') for x in result['entries']),
                   folderBytes=sum(f.stat().st_size for f in (target/'sample-0').iterdir()
                                   if f.is_file() and f.name!='sample.json'))
    (target/'summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf8')
    print(target.name,summary['end'],summary['steps'],summary['seconds'],flush=True)


if __name__ == '__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('inputs',type=Path)
    cli.add_argument('output',type=Path)
    cli.add_argument('world')
    cli.add_argument('--name',default='default')
    cli.add_argument('--years',type=int,default=60)
    cli.add_argument('--reference',action='store_true')
    args=cli.parse_args()
    profiles=[(.1,40,1,False),(.1,150,1,False),(.4,150,1,False)]
    if args.reference:
        profiles=[(6,150,1,False),(.1,150,1,True),(.1,10,4,False),(.1,40,1,False)]
    for day,speed,ticks,fixed in profiles:
        key=f'{day}-{speed}-{ticks}-{"fixed" if fixed else "large"}'
        target=args.output/args.world/key
        if not (target/'summary.json').is_file():
            check(args.inputs,target,args.name,args.world,day,speed,ticks,args.years,fixed)
