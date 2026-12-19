"""逐场核对输入、设备和场景，再合并原始帧。方法诊断仅在同名诊断组之间比较。"""
import argparse
from collections import defaultdict
from math import ceil
from pathlib import Path
from run import read, write
import json


def load(path):
    return json.loads(read(path))


def describe(samples):
    frames = sorted(t for _, row in samples for t in row['framesMs'])
    rows = [summary for summary, _ in samples]
    seconds = sum(frames) / 1000
    result = dict(runs=len(rows), frames=len(frames), wall=seconds,
                  fps=len(frames) / seconds, rate=sum(row['elapsed'] for row in rows) / seconds,
                  slow=sum(t > 1000 / 30 for t in frames), worst=frames[-1])
    for quantile in (50, 95, 99):
        result[f'p{quantile}'] = frames[ceil(len(frames) * quantile / 100) - 1]
    for key in ('openings', 'starts', 'hits', 'orders', 'damage', 'gc'):
        if key in rows[0]:
            result[key] = sum(row[key] for row in rows)
    if 'minimumActive' in rows[0]:
        result['minimumActive'] = min(row['minimumActive'] for row in rows)
        for key in ('moving', 'targeting'):
            counts = [count[key] for row in rows for count in row['counts']]
            result[key] = sum(counts) / len(counts)
    if 'costs' in rows[0]:
        costs = [item['ms'] for row in rows for item in row['costs'] if item['system'] == 'ConstructedAbilityService']
        if len(costs) == len(rows):
            result['constructedMsPerFrame'] = sum(costs) / len(frames)
    if 'stages' in rows[0]:
        for stage in ('find.contact', 'predict', 'advance'):
            values = [item['milliseconds'] for row in rows for item in row['stages']
                      if item['group'] == 'combat' and item['stage'] == stage]
            if len(values) == len(rows):
                result[stage] = sum(values) / len(frames)
    if rows[0].get('diagnostics'):
        timings = [frame['timings'] for row in rows for frame in row['diagnostics']]
        for key in ('u10_checkSmoothMovement', 'CheckTargets', 'FindTargets',
                    'updateDirtyMetaContainersAndCleanup', 'checkDirtyUnits', 'actors.capture'):
            result[key] = sum(t.get(key, 0) for t in timings) / len(timings)
        rebuild = [t.get('space.members', t.get('recalc')) for t in timings]
        samples = [ms for ms in rebuild if ms is not None]
        if samples:
            result['rebuild'] = sum(samples) / len(samples)
    result['rounds'] = [{key: row[key] for key in ('p95','starts','hits','fps','elapsed','minimumActive') if key in row}
                        for row in rows]
    return result


def check_opening(paths, summaries):
    """固定工作量组按确认顺序逐笔核对，报告首个偏差。"""
    events = []
    for folder, summary in zip(paths, summaries, strict=True):
        log = load(folder / 'opening.json')
        if summary['openings'] != summary['starts'] or summary['hits'] != len(log):
            raise ValueError(f'{folder.name} 首轮工作量与回执不符')
        events.append(log)
    if summaries[0]['openings'] != summaries[1]['openings'] or len(events[0]) != len(events[1]):
        raise ValueError(f'{paths[0].name} 两侧首轮工作量不同')
    for index, (left, right) in enumerate(zip(*events, strict=True)):
        if left != right:
            raise ValueError(f'{paths[0].name} 第 {index+1} 笔确认有差异，{left} 与 {right}')


def compare(before, after):
    groups = defaultdict(lambda: ([], []))
    fields = ('label','added','residents','mode','speed','gpu','width','height')
    folders = [sorted(p.parent.name for p in root.glob('*/summary.json')) for root in (before, after)]
    if not folders[0] or folders[0] != folders[1]:
        raise ValueError('两侧场次不齐')
    for folder in folders[0]:
        paths = [root / folder for root in (before, after)]
        if load(paths[0] / 'input.json') != load(paths[1] / 'input.json'):
            raise ValueError(f'{folder} 输入摘要不同')
        pairs = [list(zip(load(p / 'summary.json'), load(p / 'raw.json'), strict=True)) for p in paths]
        for a, b in zip(*pairs, strict=True):
            if any(a[0].get(k) != b[0].get(k) for k in fields):
                raise ValueError(f'{folder} 场景或设备不一致')
            if folder.endswith('-opening'):
                check_opening(paths, (a[0], b[0]))
            key = (folder.split('-',1)[1], *(str(a[0][k]) for k in fields[:5] if k in a[0]))
            data = groups['/'.join(key)]
            for dest, entry in zip(data, (a,b)):
                if entry[0]['frames'] != len(entry[1]['framesMs']) or not entry[0].get('passed',True):
                    raise ValueError(f'{folder} 缺帧或未通过')
                dest.append(entry)
    results = {}
    for key,(a,b) in groups.items():
        left, right = describe(a), describe(b)
        results[key] = dict(before=left, after=right, changePercent=100*(right['p95']/left['p95']-1))
    return results


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('before','after','output'):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    write(args.output, compare(args.before,args.after))
