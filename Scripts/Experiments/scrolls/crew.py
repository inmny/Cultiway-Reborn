"""把已分好场的镜头交给空闲游戏。每份游戏独立读图、施法和收片，进程间只传录制名和数字。"""
import argparse,os,sys,time,json,multiprocessing,re
from pathlib import Path
from concurrent.futures import ProcessPoolExecutor

assignments=None

def plan(kind,picks,since=None,separate=False):
    if separate and kind!='lessons':raise ValueError('单格补录只用于 lessons')
    if kind=='changed':
        import refresh
        return refresh.by_spells(picks,since)
    if since:raise ValueError('本次改动时间仅适用于 changed')
    if kind=='pick':
        if not picks or any(not re.fullmatch(r'(?:pre|post|ranks|words|opening|lesson)-[a-z0-9_]+(?:-(?:[0-9]+|t[0-9]+|w[0-9]+|[0-9]+[wt][0-9]+))*',s)for s in picks):
            raise ValueError('请提供逐招或改编片的完整场名')
        if len({t.startswith('pre-')for t in picks})>1:raise ValueError('新旧片需要分别运行对应版本')
        return list(dict.fromkeys(picks))
    if kind=='finish':
        if picks:raise ValueError('分卷补拍请使用单项命令')
        # 先分配长镜，再让先结束的游戏领短镜。准备改动前后两种版本的任务不能混入。
        return [t for group in ('round','healthy','lessons','test') for t in plan(group,[])]
    if kind=='lessons':
        import editions
        return list(editions.groups(editions.inspect(picks),split=separate))
    if kind in ('round','healthy'):
        import chronicles,endurance
        numbers=list(map(int,picks))
        scenes=chronicles.renew(numbers)if kind=='round'else endurance.names(numbers)
        return [s for s in scenes if not chronicles.complete(s)]
    if kind=='test':
        import refusal
        cases=refusal.tests()
        return [s for s in refusal.issue_run(cases,refusal.summarize(cases))
                if not picks or s.split('-')[1]in picks]
    if kind in ('pre','post'):
        import revision
        return list(revision.revisions(kind,picks))
    raise ValueError(kind)

def draft(name):
    if name.startswith('seated-'):
        import throughput
        return throughput.seated(name[7:])
    if name.startswith('fixed-'):
        import throughput
        return throughput.fixed(name[6:])
    if name.startswith('lesson-'):
        import editions
        return editions.script(name)
    if name.startswith('test-'):
        import refusal
        global assignments
        if assignments is None:assignments=refusal.tests()
        return refusal.script(name,assignments[name.split('-only-')[0]])
    if name.endswith('-round'):
        import chronicles
        return chronicles.draft(name)
    if name.endswith('-healthy'):
        import endurance
        return endurance.script(name)
    if name.startswith(('pre-','post-','ranks-','words-','opening-')):
        import returning,appendix
        returning.enable()
        _,k,*slots=name.split('-')
        if k in appendix.banks():return appendix.testbed(name)
        if k in returning.old and (not slots or any(s.isdigit()and int(s)<len(returning.p.catalog()['volumes'][k]['lessons'])for s in slots)):
            import precursor,framing
            # 前录另有近身脚点。每个进程会接到不同门路，回到队列前必须还原镜位与脚点。
            p=returning.p
            old=p.fields.short.copy(),framing.wide.copy(),p.record.script
            try:
                precursor.enable()
                return precursor.script(name)
            finally:
                p.fields.short.clear()
                p.fields.short.update(old[0])
                framing.wide.clear()
                framing.wide.update(old[1])
                p.record.script=old[2]
        return returning.p.script(name)
    raise ValueError(name)

def setup(instances,mode,stopped):
    import fcntl
    global lane,lock,assignments,failed
    lane=instances.get()
    if lane=='default':os.environ.pop('CULTIWAY_FILM_INSTANCE',None)
    else:os.environ['CULTIWAY_FILM_INSTANCE']=lane
    os.environ['CULTIWAY_FILM_MODE']=mode
    import reprise as p
    p.configure_media(mode)
    lock=(p.out/('.record-'+lane)).open('a')
    fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
    assignments=None
    failed=stopped

def take(pair):
    if failed.is_set():return None
    flag=os.environ.get('CULTIWAY_FILM_PAUSE')
    if flag and Path(flag).is_file():return None
    import reprise as p
    tag,scene=pair
    start=time.monotonic()
    print(lane,time.strftime('%H:%M:%S'),tag,flush=True)
    try:
        data=p.take_one(tag,lambda _:draft(scene))
        if data.get('failed'):print('CHECK',tag,data['failed'],flush=True)
        elapsed=time.monotonic()-start
        stats=json.loads((p.out/(tag+'.log')).read_text())['result']
        dest=p.out/tag
        film=dest/'footage.json'
        # 封术验证保留实机观测时长，不采集画面。计时回执中的取样序号不能当作视频帧数。
        number=0 if tag.startswith('test-') else (
            json.loads(film.read_text())['frames'] if film.exists() and p.video else data.get('frameNo',0))
        return dict(tag=tag,scene=scene,lane=lane,finished=time.monotonic(),seconds=elapsed,frames=number,
                    ingame=stats['DurationMs']/1000,failed=data.get('failed',[]))
    except Exception:
        failed.set()
        raise

def run(tasks,lanes,mode='video'):
    if not tasks:return [],0.
    assert lanes and len(lanes)==len(set(lanes))
    assert all(re.fullmatch(r'[A-Za-z0-9_-]+',s)for s in lanes)
    assert len(set(tag for tag,_ in tasks))==len(tasks)
    # 不能跨进程继承已有游戏名、相机状态或正在写的回执。
    ctx=multiprocessing.get_context('spawn')
    ready=ctx.Queue()
    for name in lanes:ready.put(name)
    stop=ctx.Event()
    start=time.monotonic()
    try:
        with ProcessPoolExecutor(max_workers=len(lanes),mp_context=ctx,
                                 initializer=setup,initargs=(ready,mode,stop))as pool:
            results=[r for r in pool.map(take,tasks) if r]
    finally:
        ready.close()
    cost=time.monotonic()-start
    print('收片',len(results),'/',len(tasks),'批，',sum(r['frames']for r in results),'帧，用时',round(cost,2),'秒',flush=True)
    return results,cost

if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('kind',choices=['pick','changed','finish','lessons','round','healthy','test','pre','post'])
    cli.add_argument('picks',nargs='*')
    cli.add_argument('--lanes',nargs='+',default=['default'])
    cli.add_argument('--since',type=Path)
    cli.add_argument('--plan',action='store_true')
    cli.add_argument('--separate',action='store_true')
    cli.add_argument('--jpg',action='store_true')
    args=cli.parse_args()
    mode='verify'if args.kind=='test'else'jpg'if args.jpg else'video'
    os.environ['CULTIWAY_FILM_MODE']=mode
    queue=plan(args.kind,args.picks,args.since,args.separate)
    if args.plan:print(*queue,sep='\n')
    else:
        results,_=run([(t,t)for t in queue],args.lanes,mode)
        if any(d['failed']for d in results):sys.exit('存在未通过镜头，请核对对应试场')
