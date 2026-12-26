"""同一脚本对照城外代谢、求食行程和正式模拟阶段。仅读取正式回执。"""
import argparse
import json
from pathlib import Path

from growth_clock import observe, run, activity_summary
from verify import digest


def watch(text, speed):
    source = observe(text, speed, 1)
    source = source.replace('    Survey.subject=world.', '''
    var assembly=typeof(ActorExtend).Assembly;
    var mealRegistry=assembly.GetType("Cultiway.Content.Autonomy.PopulationRegister");
    var tasks=assembly.GetType("Cultiway.Core.ActorAI.MainWorldActorTasks");
    Survey.runner=AccessTools.Property(tasks,"Instance").GetValue(null);
    Survey.owns=AccessTools.Method(tasks,"Owns");
    var action=assembly.GetType("Cultiway.Core.ActorAI.ActorTaskRunner");
    Survey.local=AccessTools.Field(tasks,"runner").GetValue(Survey.runner);
    Survey.member=AccessTools.Field(action.GetNestedType("Order",BindingFlags.NonPublic),"Actor");
    hooks.Patch(AccessTools.Method(mealRegistry,"SeekMeal"),prefix:Watch("Out"),postfix:Watch("Issued"));
    hooks.Patch(AccessTools.Method(action,"End"),prefix:Watch("Returned"));
    var measurements=AccessTools.Property(assembly.GetType("Cultiway.Core.Performance.FrameWorkTrace"),"StageCompleted");
    Survey.previousTrace=measurements.GetValue(null);
    Survey.trace=measurements;
    measurements.SetValue(null,(Action<int,string,string,double>)Survey.Time);
    Survey.subject=world.'''.replace('BindingFlags.', 'System.Reflection.BindingFlags.'))
    source = source.replace('    hooks.UnpatchSelf();','''    Survey.trace?.SetValue(null,Survey.previousTrace);
    hooks.UnpatchSelf();''').replace('    var data = new {','    var data = new {Survey.ms,Survey.meals,').replace(
        'public static class Survey\n{','''public static class Survey
{
    public static object runner,local,previousTrace;
    public static System.Reflection.PropertyInfo trace;
    public static System.Reflection.MethodInfo owns;
    public static System.Reflection.FieldInfo member;
    public static Dictionary<string,int> meals=new();
    public static Dictionary<string,double> ms=new();
    static HashSet<long> returning=new();
    public static void Time(int frame,string group,string key,double dt){
        if(ExperimentSession.Current==null || group!="vanilla"&&group!="cultiway")return;
        int split=key.IndexOf('.',key.IndexOf('.')+1);
        if(split>0)key=key.Substring(0,split);
        ms[key]=(ms.TryGetValue(key,out var sum)?sum:0)+dt;
    }
    static bool Busy(Actor a)=>(bool)owns.Invoke(runner,new object[]{a});
    public static void Out(Actor __0,out bool __state){
        __state=Busy(__0);
        Count(meals,"away");
    }
    public static void Issued(Actor __0,bool __state){
        if(__state||!Busy(__0))return;
        returning.Add(__0.id);
        Count(meals,__0.isStarving()?"empty":"fed");
    }
    public static void Returned(object __instance,object __0,object __1){
        if(returning.Count==0||__instance!=local)return;
        long id=(long)member.GetValue(__0);
        if(returning.Remove(id))Count(meals,__1.ToString());
    }
''').replace('if(pType==AttackType.Starvation){','''if(pType==AttackType.Starvation){
            if(__instance.city!=null&&__instance.current_tile?.zone?.city!=__instance.city&&
                __instance.city.hasSuitableFood(__instance.subspecies))Count(meals,"diedAwayWithFood");
''')

    # 复用聚落调查的挂点，模板变更时禁止把缺测误报成零。
    for hook in ('Survey.meals', 'Survey.Time', 'Watch("Issued")', 'Watch("Returned")',
                 'diedAwayWithFood', f'scale.multiplier = {speed};', 'scale.ticks = 1;'):
        if hook not in source:
            raise ValueError(f'聚落调查缺少挂点 {hook}')
    return source


def experiment(inputs, folder, name, world, day, speed, years):
    plan = dict(mode='prepared', seconds=years * 360 * day, daySeconds=day, timeout=1200,
                sample=360 * day, detail=2, save=True, largeStep=True, fixedStep=False,
                seed=82417, speed='x40')
    data = run(plan, inputs/world, folder, name, setup=lambda s: watch(s, speed))
    if data['run']['result'] != 'time' or abs(data['run']['elapsed'] - plan['seconds']) > day:
        raise RuntimeError(f'{world} 未按时长完成，请检查 {folder} 的运行记录')
    result = activity_summary(data)
    samples = data['run']['samples']
    exposure = sum((a['values']['population'] + b['values']['population']) * .5 *
                   (b['time']-a['time']) / day for a, b in zip(samples, samples[1:]))
    result.update(world=world, day=day, speed=speed, years=years, sha=data['source']['sha256'],
                  residentDays=exposure, stageMs=sum(data['ms'].values()),
                  away=data['jobs'].get('loss.away', 0), starvation=data['deaths'].get('Starvation', 0),
                  supportedXian=sum(e['supported'] and e['TransitionId'].startswith('xian.') for e in data['entries']),
                  folderBytes=sum(f.stat().st_size for f in (folder/'sample-0').iterdir()
                                  if f.is_file() and f.name!='sample.json'))
    (folder/'summary.json').write_text(json.dumps(result, indent=2), encoding='utf8')
    print(folder.name, result['end'], result['away'], round(result['seconds'],1),data['meals'],flush=True)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('inputs',type=Path)
    cli.add_argument('output',type=Path)
    cli.add_argument('world')
    cli.add_argument('--name',default='default')
    cli.add_argument('--years',type=int,default=60)
    args = cli.parse_args()
    if args.years <= 0:
        cli.error('年限须为正整数')
    source = digest(args.inputs / args.world)
    for day,speed in ((.1,40),(.1,150),(.4,150)):
        target=args.output/args.world/f'{day}-{speed}'
        summary = target / 'summary.json'
        if summary.is_file():
            old = json.loads(summary.read_text(encoding='utf8'))
            if (old['sha'], old['years'], old['day'], old['speed']) != (source, args.years, day, speed):
                cli.error(f'{target} 已有其他实验，须另选输出目录')
            continue
        experiment(args.inputs, target, args.name, args.world, day, speed, args.years)
