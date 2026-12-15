"""从同一份世界为每个随机种子运行多组实验。每个并行通道独占一个临时游戏。"""
import argparse
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import re
from threading import Lock
import uuid
from run import dev, read, run, write

# develop 为同一个调试客户端使用非阻塞文件锁，只串行准备，游戏运行相互独立。
setup_lock = Lock()


def describe(label, data):
    result = data['run']
    first, last = (result['samples'][i]['values'] for i in (0,-1))
    counts = result['counters']
    events = lambda key: int(counts.get(key, 0))
    return dict(group=label, seed=data['seed'], source=data['source']['sha256'], initial=data['initial'],
                scheduler=data['scheduler'], largeStep=data['largeStep'],
                snapshot=data['snapshot'], daySeconds=data['DaySeconds'], speed=data['speed'], startValues=first,
                population=first['population'], end=last['population'], result=result['result'],
                major=events('resident.Major'), minor=events('resident.Minor'),
                gain=round(counts.get('resident.gained', 0), 2), sects=events('sect.founded'),
                pills=events('output.alchemy'), artifacts=events('output.artifact_refining'),
                seconds=result['elapsed'], rate=round(result['elapsed']/max(result['realSeconds'],.001),2),
                p95=round(result['p95'],2), rates={k:v for k,v in counts.items() if k.startswith('rate.')})


def lane(cases, args, name):
    outcomes = []
    if not cases:
        return outcomes
    try:
        try:
            with setup_lock:
                dev(name, 'setup', '--temporary', *(['--software-rendering'] if args.software else []))
            dev(name, 'start')
        except Exception as error:
            return [dict(group=label, result='error', error=str(error)) for label, _ in cases]
        for index, (label, plan) in enumerate(cases):
            try:
                data = run(plan, args.save, args.output/label, name)
                row = describe(label, data)
            except Exception as error:
                row = dict(group=label, result='error', error=str(error))
                if index+1 < len(cases):
                    dev(name,'stop')
                    dev(name,'start')
            outcomes.append(row)
            write(args.output/(label+'.json'),row)
            print(label,row['result'],flush=True)
    finally:
        dev(name,'clean')
    return outcomes


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('plan',type=Path)
    cli.add_argument('groups',type=Path)
    cli.add_argument('save',type=Path)
    cli.add_argument('output',type=Path)
    cli.add_argument('--jobs',type=int,default=1)
    cli.add_argument('--seeds',type=int,nargs='+')
    cli.add_argument('--software',action='store_true')
    args = cli.parse_args()
    base = json.loads(read(args.plan))
    groups = json.loads(read(args.groups))
    seeds = args.seeds or [base.get('seed',82417)]
    if args.jobs < 1 or not groups or len(set(seeds)) != len(seeds):
        cli.error('通道、分组或种子无效')
    cases = []
    for seed in seeds:
        for group,rates in groups.items():
            if not re.fullmatch(r'[\w-]+',group) or not isinstance(rates,list):
                cli.error('实验组名或倍率列表无效')
            mode = base['mode']
            if mode in ('natural','accelerated'):
                mode = 'accelerated' if rates else 'natural'
            cases.append((f'{group}-{seed}',dict(base,mode=mode,seed=seed,rates=rates)))
    args.output.mkdir(parents=True, exist_ok=False)
    count = min(args.jobs,len(cases))
    tag = 'lab-'+uuid.uuid4().hex[:8]
    rows = []
    with ThreadPoolExecutor(count) as pool:
        futures = [pool.submit(lane,cases[i::count],args,f'{tag}-{i}') for i in range(count)]
        for future in futures:
            try:
                rows.extend(future.result())
            except Exception as exc:
                rows.append(dict(group='environment',result='error',error=str(exc)))
    rows.sort(key=lambda row:row['group'])
    starts = {(r['source'], r['snapshot'], r['initial'], r['daySeconds'], r['speed'], r['scheduler'], r['largeStep'],
               json.dumps(r['startValues'], sort_keys=True)) for r in rows if r['result'] != 'error'}
    complete = len(rows) == len(cases) and all(r['result'] != 'error' for r in rows)
    write(args.output/'summary.json', dict(jobs=count, software=args.software, complete=complete,
                                         sameInput=complete and len(starts)==1, groups=rows))
    if not complete or len(starts) != 1:
        raise SystemExit('分组不完整或初态不一致，请检查 summary.json')


if __name__ == '__main__':
    main()
