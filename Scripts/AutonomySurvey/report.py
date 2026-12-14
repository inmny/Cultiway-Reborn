"""Summarize a running cohort from its append-only samples, with no game calls."""
import argparse
from collections import Counter
import json
import os
from pathlib import Path
import subprocess
import sys
import re
from statistics import median
import time

NAMES = {'continent': '大陆', 'islands': '群岛', 'plains': '平原', 'eastern': '东方人族',
         'mixed': '混居', 'shortday': '短日对照'}
ACTIONS = {
    'PlantHarvest.Seed': '播种', 'PlantHarvest.Collect': '采收',
    'MaterialWorkshop.TryProcess': '材料加工', 'ActorExtendTools.TryConsumeElixir': '服丹',
    'ElixirDiscoveryService.TryDiscover': '发现丹方', 'InscribedDevices.Place': '布设阵器',
    'InscribedDevices.SelectWork': '选择器物工作', 'SectTreasurePlanner.TryPickClaim': '宗库选取',
    'SectTreasurePlanner.TryPickContribution': '宗库选捐', 'SectScriptureStudyService.TryStudy': '宗门研读',
    'ConstructedAbilityService.TryPracticeConstruction': '战技练习',
    'ConstructedAbilityService.TryQueueCreation': '创法入队', 'SpellV4Creations.TryRegister': '自创术登记',
    'LearnedSpellV4Abilities.TryLearn': '四代学习', 'SpellV4Follow.TryCast': '后招',
    'MagicScrollStudyService.CompleteStudy': '卷轴研读', 'YaoAwakeningService.TryAwaken': '启灵',
}


def rows(file):
    if file.exists():
        with file.open(encoding='utf-8') as stream:
            for line in stream:
                if line.endswith('\n'):
                    yield json.loads(line)


def systems(path):
    # Exclude aggregate groups so parent and child timings do not get added twice.
    costs = Counter()
    order = path.parent / 'order.json'
    types = json.loads(order.read_text()) if order.exists() else []
    services = iter(t.split('.')[-1].split('+')[0] for t in types if t.endswith('+UpdateSystem'))
    for line in path.read_text().splitlines():
        match = re.match(r'^\|\s+(\S+)\s+\+\s+m\s+[\d.]+\s+([\d.]+)\s+(\d+)', line)
        if line.startswith('|') and line.split()[1] == 'UpdateSystem':
            name = next(services, 'UpdateSystem')
        elif match:
            name = match[1]
        else:
            continue
        if match and 'Group' not in name and not name.endswith(('Gro','Grou')):
            costs[name] += float(match[2])
    return costs


def profile(folder):
    files = sorted(folder.glob('systems-*.txt'), key=lambda p: int(p.stem.split('-')[-1]))
    if len(files) < 2:
        return '等待第二次系统计时，按第 1 年之后的耗时差排序。'
    costs = systems(files[-1]) - systems(files[0])
    top = '、'.join(f'{key} {value/1000:.1f} 秒' for key, value in costs.most_common(5))
    return f'第 1 年至第 {files[-1].stem.split("-")[-1]} 年的模组系统累计耗时靠前项为 {top}。'


def periods(perf):
    result = ['|已过年数|年/现实分钟|帧间隔中位数 ms|窗口 P95 中位数 ms|平均 CPU 核数|进程峰值 GiB|GC 增量|',
              '|---|---:|---:|---:|---:|---:|---:|']
    for lo, hi in [(0, 10), (10, 100), (100, 300), (300, 600), (600, 1000.1)]:
        batch = [r for r in perf if lo <= r['year'] < hi]
        if len(batch) < 2:
            continue
        start, end = batch[0], batch[-1]
        seconds = end['seconds'] - start['seconds']
        rate = 60 * (end['year'] - start['year']) / seconds
        cores = (end['cpu'] - start['cpu']) / seconds
        result.append(f"|{lo}–{end['year']:.1f}|{rate:.2f}|{median(r['median'] for r in batch):.1f}|"
                      f"{median(r['p95'] for r in batch):.1f}|{cores:.2f}|{max(r['rss'] for r in batch)/2**30:.2f}|"
                      f"{end['gc']-start['gc']}|")
    return result


def describe(folder):
    census = list(rows(folder/'census.jsonl'))
    roles = list(rows(folder/'roles.jsonl'))
    perf = list(rows(folder/'perf.jsonl'))
    if not census or not roles or not perf:
        return ['等待首次采样。'], False
    end = census[-1]
    events = Counter(end['events'])
    latest_year = max(perf[-1]['year'], end['year'])
    complete = (folder/'done.json').exists() and end['year'] >= 1000
    status = '已完成' if complete else '推进中'
    if perf[-1]['paused'] and not complete:
        status = '已暂停'
    if (folder/'error.json').exists():
        status = '观察器报错'
    elif not complete and time.time() - (folder/'perf.jsonl').stat().st_mtime > 180:
        status = '超过三分钟没有新样本'
    population = [r['counts'].get('civilized', 0) for r in census]
    resident_years = sum((b['year']-a['year']) * (x+y)/2 for a,b,x,y in
                         zip(census,census[1:],population,population[1:]))
    results = [f"{status}，已过 {latest_year:.2f} 年，最近普查在 {end['year']:.2f} 年。"
               f"文明居民 {population[-1]} 人，年度峰值 {max(population)} 人，累计约 {resident_years:.0f} 人年。",
               '', *periods(perf), '', profile(folder), '',
               '|年|居民|家庭成员|氏族成员|城市|宗门|居民修仙|居民魔法|居民骑士|妖兽|灵植|材料持有人|法宝持有人|',
               '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for c,r in zip(census,roles):
        if int(c['year']) not in (0,1,5,10,25,50,100,200,300,500,600,800,1000,int(end['year'])):
            continue
        group = Counter(r['counts'])
        def members(kind):
            return sum(n for k,n in group.items() if k.startswith('civ.'+kind+'.'))
        data = Counter(c['counts'])
        beasts = sum(n for k,n in data.items() if k.startswith('yao.'))
        values = [int(c['year']),group['civ'],group['family'],group['clan'],c['cities'],c['sects'],
                  members('xian'),members('magic'),members('knight'),beasts,group['plant'],data['materialOwner'],data['artifactOwner']]
        results.append('|'+'|'.join(map(str,values))+'|')
    interruptions = list(rows(folder/'interruptions.jsonl'))
    if interruptions:
        results.extend(['', f"记录到 {len(interruptions)} 次异常暂停，首次发生在 {interruptions[0]['year']:.3f} 年。暂停时间计入端到端吞吐。"])
    totals = Counter()
    for r in roles:
        totals.update(r['tasks'])
    activities = [f'{k} × {n}' for k,n in totals.most_common() if 'Cultiway' in k]
    results.extend(['', '年度抽样遇到的模组任务为 ' + ('、'.join(activities[:12]) or '0 项') + '。', '',
                    '|动作|调用数|返回成功|成功比例|', '|---|---:|---:|---:|'])
    checks = [(label, events['check.'+k], events['yes.'+k]) for k,label in ACTIONS.items()]
    for key,n in sorted(events.items()):
        if key.startswith('attempt.'):
            checks.append((key[8:],n,events['accepted.'+key[8:]]))
    for label,tries,yes in checks:
        rate = f'{yes/tries:.1%}' if tries else '—'
        results.append(f'|{label}|{tries}|{yes}|{rate}|')
    results += ['', '|累计事件|数量|去重人物|', '|---|---:|---:|']
    for key,n in sorted(events.items()):
        if key.startswith(('made.','advance.','call.','origin.','accepted.','payment')):
            results.append(f"|{key}|{n}|{end['unique'].get(key,'—')}|")
    total_years = sum((b['year']-a['year']) * (a['counts'].get('alive',0)+b['counts'].get('alive',0))/2
                      for a,b in zip(census,census[1:]))
    if total_years:
        autonomous = events['origin.Autonomous']
        results.extend(['', f'自主能力受理 {autonomous} 次，按全部在世生灵折算每百个体年 {100*autonomous/total_years:.2f} 次。'])
    plans = list(rows(folder/'planners.jsonl'))
    if len(plans)>1:
        last = plans[-1]
        stats = Counter(last['Counters'])
        results.extend(['', f"工程细分计时覆盖第 {plans[0]['year']:.2f} 至 {last['year']:.2f} 年。"
                        f"开始执行 {stats['TryBeginExecution']} 次，进入验收 {stats['TryBeginVerification']} 次。",
                        '', '|工程检查|调用数|产出提案或通过居民初筛|累计秒|', '|---|---:|---:|---:|'])
        for key,ms in last['Milliseconds'].items():
            found = last['Eligible'] if key=='HasCityCaster' else last['Proposals'].get(key,0)
            results.append(f'|{key}|{stats[key]}|{found}|{ms/1000:.2f}|')
        if stats['HasCityCaster'] and last['Eligible']==0:
            results.extend(['', '本段居民初筛全部落空，需对照当前人员、服役资格与已学工程能力。'])
        emergency = 'cultiway.city_magic.emergency_planner'
        calls = stats[emergency]
        if calls and not last['Proposals'].get(emergency):
            results.extend(['', f'应急规划检查 {calls} 次，尚无提案。需要分开统计没有符合条件的能力和没有有效落点的情况。'])
    if not population[-1]:
        results.extend(['', '最近一次普查中已无文明居民，优先检查人口消失前的食物、住房、战争和环境记录。'])
    if events['call.MineralDeposits.Give'] and not events['check.MaterialWorkshop.TryProcess']:
        results.extend(['', '已有矿物发放记录，材料加工入口尚无调用。先查配料、持有者分布和自主工作入口。'])
    if any(r['counts'].get('artifactOwner',0) for r in census) and not events['check.InscribedDevices.Place']:
        results.extend(['', '有人持有法宝，尚未调用阵器部署。进一步核对器形、铭刻、库存和自主下令条件。'])
    return results, complete or (folder/'error.json').exists()


def report(root):
    parts = ['# 自主运行调查 · 实时记录', '', '各局目标 1000 年。前五局日长 6 秒，末局 0.5 秒用于观察加速偏差。', '',
             '帧耗来自每五秒窗口，CPU 计入进程全部线程。系统计时来自模组 ECS，自带名称截断和分组嵌套，不能相加当作整帧。', '',
             '居民初筛在旧样本检查成年、归属和服役，加入工程能力索引后的版本还会检查潜在能力。调用统计按入口返回值，主动能力为受理，选取、排队和登记各有独立含义。任务按年截面抽样，可能漏掉短动作。分母为零时留空。', '']
    finished = True
    for name,title in NAMES.items():
        lines, done = describe(root/name)
        parts.extend(['## '+title,'',*lines,''])
        finished &= done
    target = root/'调查进度.md'
    temp = target.with_suffix('.tmp')
    temp.write_text('\n'.join(parts), encoding='utf-8')
    temp.replace(target)
    return finished


def stop_finished(root):
    # A later manual restart under the same name belongs to a different session.
    for name in NAMES:
        folder = root/name
        receipt = folder/'stopped.json'
        if receipt.exists() or not (folder/'done.json').exists():
            continue
        started = json.loads((folder/'start.json').read_text())
        dev = [sys.executable, '.agents/skills/develop/scripts/dev.py', '--name', name]
        env = dict(os.environ, DOTNET_ROLL_FORWARD='Major')
        status = json.loads(subprocess.check_output(dev+['status'], env=env))
        if status['pid'] != started['pid'] or not status['running']:
            continue
        result = subprocess.check_output(dev+['stop'], env=env)
        receipt.write_bytes(result)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('directory', type=Path)
    parser.add_argument('--follow', action='store_true')
    parser.add_argument('--stop-finished', action='store_true')
    args = parser.parse_args()
    while True:
        finished = report(args.directory)
        if args.stop_finished:
            stop_finished(args.directory)
        if finished or not args.follow:
            break
        time.sleep(30)
