"""同档对照。只观测正式批次，改动倍速与日长，不指定产量、出生或配对。"""
import argparse
import json
from pathlib import Path
from natural import trace, run


def survey(text, multiplier, students=0, failure_year=0, activities=False):
    source = trace(text,students=students).replace('scale.multiplier = 150;', f'scale.multiplier = {multiplier};')
    source = source.replace('using Cultiway.Core;', '''using Cultiway.Core;
using Cultiway.Content.FamilyFarming;
using System.Collections.Generic;''')
    source = source.replace('ExperimentSession session = null;', '''
var hooks = new Harmony("Cultiway.Survey.Clock");
ExperimentSession session = null;''').replace('    Record();\n    var scene', '''
    Record();
    HarmonyMethod Watch(string name)=>new HarmonyMethod(typeof(Survey),name);
    hooks.Patch(AccessTools.Method(typeof(Actor),"updateNutritionDecay"),prefix:Watch("Metabolism"));
    hooks.Patch(AccessTools.Method(typeof(Actor),"countDeath"),prefix:Watch("Death"));
    hooks.Patch(AccessTools.Method(typeof(FamilyFarmService),"Complete"),prefix:Watch("Work"),postfix:Watch("Done"));
    hooks.Patch(AccessTools.Method(typeof(FamilyFarmService),"MillGrain"),postfix:Watch("Grind"));
    Survey.subject=world.units.getSimpleList().First(a=>a.isAlive()&&a.asset.civ).id;
    var scene''').replace('    session?.Dispose();','    hooks.UnpatchSelf();\n    session?.Dispose();')
    source = source.replace('var data = new {', '''var data = new {Survey.subject, Survey.decays, Survey.jobs, Survey.food, Survey.deaths,
        wheat=world.cities.list.Sum(c=>c.countFoodTotal()),''')
    source=source.replace('    var scene = new ExperimentScene();','''
    var ledger=AccessTools.Method(typeof(ActorExtend).Assembly.GetType("Cultiway.Content.Autonomy.PopulationRegister"),"Local");
    var villages=new List<object>();
    var manager=AccessTools.Property(typeof(Cultiway.ModClass),"SubWorldManager").GetValue(Cultiway.ModClass.I);
    int SpaceCount()=>((System.Collections.IEnumerable)AccessTools.Property(manager.GetType(),"Worlds").GetValue(manager)).Cast<object>().Count();
    double next=1;
    var scene = new ExperimentScene();'''.replace('double next=1;','double reportAt=1;')).replace('        if (session.Elapsed>=census+36)', '''
        if (session.Elapsed>=reportAt)
        {
            reportAt+=WorldCalendar.DaySeconds*360;
            var towns=world.cities.list.Where(c=>c.isAlive()).Select(c=>{
                var record=ledger.Invoke(null,new object[]{c});
                var farm=FamilyFarmService.Get(c);
                return new {c.id,pop=c.units.Count,food=c.countFoodTotal(),plots=farm.Plots.Count,
                    grain=Read(record,"Grain"),flour=Read(record,"Flour"),fields=Read(record,"Fields"),
                    stores=Read(record,"Stores"),milled=Read(record,"Milled"),cut=Read(record,"Reaped"),
                    relief=Read(record,"Relief"),farmers=c.units.Count(a=>a.citizen_job==CitizenJobLibrary.farmer)};
            }).ToArray();
            villages.Add(new{session.Elapsed,towns,rooms=SpaceCount()});
        }
        if (session.Elapsed>=census+36)''').replace('var data = new {Survey.subject','var data = new {villages,Survey.subject')
    source=source.replace("int Bytes(object o)", """
    var portals=((System.Collections.IEnumerable)AccessTools.Property(manager.GetType(),"Worlds").GetValue(manager)).Cast<object>()
        .Select(room=>{
          object Field(string key)=>AccessTools.Property(room.GetType(),key).GetValue(room);
          long entry=(long)Field("EntranceId");
          var gate=entry>0?world.buildings.get(entry):null;
          return new {entry,asset=gate?.asset?.id,owner=gate?.kingdom!=null,room=Field("InstanceId"),template=Field("TemplateId")};
        }).ToArray();
    int Bytes(object o)""").replace('var data = new {villages','var data = new {portals,villages')
    if failure_year:
        source=source.replace('var villages=new List<object>();', 'var villages=new List<object>();long stressed=0;')
        source=source.replace('reportAt+=WorldCalendar.DaySeconds*360;', '''
            if(stressed==0 && session.Elapsed>=WorldCalendar.DaySeconds*360d*__YEAR__){
                var lives=(System.Collections.IDictionary)Read(current,"Lifetimes");
                var rooms=((System.Collections.IEnumerable)AccessTools.Property(manager.GetType(),"Worlds").GetValue(manager)).Cast<object>();
                long Id(object room)=>(long)AccessTools.Property(room.GetType(),"InstanceId").GetValue(room);
                var selected=rooms.Where(w=>AccessTools.Property(w.GetType(),"Layer")?.GetValue(w)!=null &&
                    (long)AccessTools.Property(w.GetType(),"EntranceId").GetValue(w)>0 && lives.Contains(Id(w)))
                    .OrderByDescending(w=>((System.Collections.IDictionary)AccessTools.Property(w.GetType(),"Animals").GetValue(w)).Count)
                    .FirstOrDefault();
                if(selected!=null){
                    stressed=Id(selected);
                    AccessTools.Field(lives[stressed].GetType(),"Health").SetValue(lives[stressed],.04d);
                }
            }
            reportAt+=WorldCalendar.DaySeconds*360;'''.replace('__YEAR__',str(failure_year)))
        source=source.replace('new {portals,villages','new {stressed,portals,villages')
    if activities:
        source = source.replace('    Survey.subject=world.', """
    var systems=typeof(Cultiway.Content.Cultisyses);
    hooks.Patch(AccessTools.Method(systems,"ApplyQiCirculation"),postfix:Watch("Circulate"));
    hooks.Patch(AccessTools.Method(systems,"CreateFoundationEmbryo"),postfix:Watch("Foundation"));
    hooks.Patch(AccessTools.Method(typeof(City),"increaseMigrants"),prefix:Watch("Immigrant"));
    hooks.Patch(AccessTools.Method(typeof(WorldBehaviourActions),"updateMigrants"),prefix:Watch("ImmigrationCheck"));
    hooks.Patch(AccessTools.Method(typeof(BabyHelper),"babyMakingStart"),prefix:Watch("Expect"));
    hooks.Patch(AccessTools.Method(typeof(BabyMaker),"makeBabyFromPregnancy"),prefix:Watch("Deliver"));
    hooks.Patch(AccessTools.Method(typeof(BabyMaker),"makeBaby"),postfix:Watch("Born"));
    var registry=typeof(ActorExtend).Assembly.GetType("Cultiway.Content.Autonomy.PopulationRegister");
    hooks.Patch(AccessTools.Method(registry,"RecordBirths"),prefix:Watch("Enroll"));
    hooks.Patch(AccessTools.Method(registry,"RecordDeaths"),prefix:Watch("Remove"));
    Survey.subject=world.""")
    return source + '''
public static class Survey
{
    // 只记录本次游戏中正式完成的事件，避免把年末存量、灵植和妖兽计入居民突破数。
    static readonly Dictionary<long,double> pregnancies=new();
    public static void Immigrant()=>Count(jobs,"migrants.arrived");
    public static void ImmigrationCheck()=>Count(jobs,"migrants.draws");
    public static void Circulate(ActorExtend __0){
        if(__0.Base.asset.civ)Count(jobs,"civilian.circulate");
    }
    public static void Foundation(ActorExtend __0){
        if(!__0.Base.asset.civ)return;
        Count(jobs,"civilian.foundation");
        Count(jobs,"civilian.foundation.age."+__0.Base.getAge());
    }
    public static void Expect(Actor __0){
        if(__0.asset.civ)pregnancies[__0.id]=World.world.getCurWorldTime();
    }
    public static void Deliver(Actor __0){
        if(!__0.asset.civ||!pregnancies.TryGetValue(__0.id,out var start))return;
        Count(jobs,"gestation.days."+System.Math.Round(30*WorldCalendar.MonthsSince(start),2));
        pregnancies.Remove(__0.id);
    }
    public static void Born(Actor __result){
        if(__result?.asset?.civ==true)Count(jobs,"civilian.liveBirth");
    }
    public static void Enroll(int __0)=>Change("civilian.enrolledBirth",__0);
    public static void Remove(int __0)=>Change("civilian.enrolledDeath",__0);
    static void Change(string key,int amount){
        jobs.TryGetValue(key,out var prior);
        jobs[key]=checked(prior+amount);
    }
    public static long subject;
    public static int decays,food;
    public static Dictionary<string,int> jobs=new(),deaths=new();
    static void Count(Dictionary<string,int> table,string name){
        table.TryGetValue(name,out int n);
        table[name]=n+1;
    }
    public static void Metabolism(Actor __instance){if(ExperimentSession.Current!=null&&__instance.id==subject)decays++;}
    public static void Death(Actor __instance,AttackType pType){
        if(ExperimentSession.Current==null||!__instance.asset.civ)return;
        pregnancies.Remove(__instance.id);
        Count(deaths,pType.ToString());
        if(pType==AttackType.Other){
            var source=AccessTools.Field(typeof(Actor),"attackedBy").GetValue(__instance) as BaseSimObject;
            if(source?.a!=null)Count(jobs,"other.yearSource."+WorldCalendar.Year(World.world.getCurWorldTime())+"."+source.a.asset.id);
            Count(jobs,"other."+(source?.a?.asset?.id??"no_actor"));
            Count(jobs,"other.year."+WorldCalendar.Year(World.world.getCurWorldTime()));
        }
        if(pType==AttackType.Starvation){
            var city=__instance.city;
            Count(jobs,city==null?"loss.unsettled":__instance.current_tile?.zone?.city!=city?"loss.away":
                city.countFoodTotal()>0?"loss.stock":"loss.empty");
        }
    }
    public static void Work(Actor __0,out string __state)=>__state=FamilyFarmService.CurrentAction(__0.id);
    public static void Done(string __state,bool __result) {if(ExperimentSession.Current!=null)Count(jobs,(__result?"":"fail:")+__state);}
    public static void Grind(int __result) {if(ExperimentSession.Current!=null)food+=__result;}
}
'''


def activity_summary(result):
    """用实际发生的事件核对普查变化。保留未解释差额，不能把它并入出生。"""
    run = result['run']
    counts = result['jobs']
    samples = run['samples']
    start = int(samples[0]['values']['population'])
    end = int(samples[-1]['values']['population'])
    born = counts.get('civilian.liveBirth', 0) + counts.get('civilian.enrolledBirth', 0)
    died = sum(result['deaths'].values()) + counts.get('civilian.enrolledDeath', 0)
    immigrants = counts.get('migrants.arrived', 0)
    picked = counts.get('Harvest', 0)
    attempts = picked + counts.get('fail:Harvest', 0)
    return dict(start=start, end=end, births=born, deaths=died, newcomers=immigrants,
                unexplained=end - start - born - immigrants + died,
                immigrationChecks=counts.get('migrants.draws', 0),
                layers=counts.get('civilian.circulate', 0), foundations=counts.get('civilian.foundation', 0),
                harvests=picked, attempts=attempts, harvestRate=picked / attempts if attempts else None,
                milled=result['food'], steps=run['steps'], seconds=run['realSeconds'], p95=run['p95'])


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('sample', type=Path)
    cli.add_argument('output', type=Path)
    cli.add_argument('day', type=float)
    cli.add_argument('multiplier', type=int)
    cli.add_argument('years', type=int)
    cli.add_argument('--name', default='default')
    cli.add_argument('--activities', action='store_true', help='追踪居民周天、筑基、妊娠、出生与外来移民')
    cli.add_argument('--fixed', action='store_true')
    cli.add_argument('--students',type=int,default=0,help='额外受控条件，复用自然天象实验的初始修士')
    cli.add_argument('--failure-year',type=int,default=0,help='受控实验，指定年将动物最多的一处根空间健康降到百分之四')
    args = cli.parse_args()
    if min(args.day,args.multiplier,args.years)<=0 or args.students<0 or not 0 <= args.failure_year < args.years:
        cli.error('时间与倍率必须为正，人数不可为负')
    plan = dict(mode='prepared',seconds=args.years*360*args.day,daySeconds=args.day,timeout=3600,
                sample=360*args.day,detail=2,save=True,largeStep=not args.fixed,fixedStep=args.fixed,
                seed=66534,speed='x40')
    result=run(plan,args.sample,args.output,args.name,setup=lambda s:survey(s,args.multiplier,args.students,args.failure_year,args.activities))
    if args.activities:
        (args.output / 'activities.json').write_text(
            json.dumps(activity_summary(result), ensure_ascii=False, indent=2), encoding='utf8')
    (args.output/'conditions.txt').write_text(f"students={args.students}\nfailure_year={args.failure_year}\n",encoding='utf8')
    (args.output/'speed.txt').write_text(str(args.multiplier),encoding='utf8')
    print(result['closing'],result['run']['steps'],result['decays'],result['deaths'],result['food'],
          result['run']['samples'][-1]['values']['population'])
