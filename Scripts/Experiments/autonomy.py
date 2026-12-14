"""制作同档村庄、验证自主决策、对照两次同档长跑。全程调用现有实验入口。"""
import argparse
import json
from pathlib import Path
import shutil
import tempfile

from run import HERE, dev, digest, read, run


def prepare(output, name):
    plan = json.loads(read(HERE / 'scenarios/community.json'))
    del plan['goal']
    plan.update(seconds=0.01, timeout=180, save=True, seed=82417, speed='x1')
    run(plan, None, output, name)


def observe(sample, output, name, seconds, seed):
    meta = json.loads(read(sample / 'sample.json'))
    plan = dict(mode='natural', seconds=seconds, timeout=2400, sample=40, detail=2,
                seed=seed, speed='x40', focus=str(meta['People']['师父']), save=False)
    return run(plan, sample, output, name)


def verify(sample, name):
    meta = json.loads(read(sample / 'sample.json'))
    if digest(sample) != meta['sha256'] or meta.get('origin') != 'prepared':
        raise ValueError('使用 prepare 生成的原始村庄样本')
    with tempfile.TemporaryDirectory(prefix='autonomy-') as tmp:
        folder = Path(tmp)
        shutil.copytree(sample, folder / 'world')
        script = folder / 'check.script'
        script.write_text(read(HERE / 'verify_autonomy.script').replace(
            '__FOLDER__', str(folder).replace('"', '""')), encoding='utf-8')
        return dev(name, 'run', script, '--timeout', 150)['result']['Result']


def metrics(data):
    result = data['run']
    counts = result['counters']
    rows = result['samples']
    last = rows[-1]['values']
    first = next((row['time'] for row in rows if row['values']['sects']), None)
    def total(*keys):
        return int(sum(counts.get(key, 0) for key in keys))
    return {
        '首次普查看到宗门的世界秒': round(first, 2) if first is not None else None,
        '建宗': total('sect.founded'), '期末在宗人数': last['members'], '期末人口': last['population'],
        '普查平均人口': round(sum(row['values']['population'] for row in rows) / len(rows), 1),
        '师父制符采样占比': round(total('focus.task.Cultiway.CraftTalisman') / max(1, len(rows)), 4),
        '宗门研读': total('sect.studied'),
        '炼丹入选': total('job.Cultiway.ActorJob.ElixirCrafter'), '完成炼丹': total('made.alchemy'),
        '炼器入选': total('job.Cultiway.ActorJob.ArtifactCrafter'), '完成炼器': total('made.artifact_refining'),
        '查料后缺料': total('blocked.alchemy.material', 'blocked.refine.material'),
        '补料请求': counts.get('ai.supply.request'), '派运': counts.get('ai.supply.assigned'),
        '实物交付': counts.get('ai.supply.received'),
        '制符': total('made.talisman'), '研究丹方': total('formula.discovered'),
        '大境界提升': total('resident.Major'), '小境界提升': total('resident.Minor'),
        '现实秒': round(result['realSeconds'], 2), '帧间隔P95毫秒': round(result['p95'], 2),
        '每秒推进世界秒': round(result['elapsed'] / result['realSeconds'], 2),
        '零代回收': result['gc'], '帧窗口': result['frameWindow'], '完整模拟步数': result['steps'],
        '跨月数': total('clock.months'),
    }


def compare(before, after):
    a, b = (json.loads(read(path / 'result.json')) for path in (before, after))
    for key in ('seed', 'speed', 'DaySeconds', 'scheduler', 'largeStep', 'initial', 'plan'):
        if a[key] != b[key]:
            raise ValueError(f'起点或运行设置不一致 {key}')
    if a['source']['sha256'] != b['source']['sha256'] or a['run']['samples'][0] != b['run']['samples'][0]:
        raise ValueError('初始世界或人物普查不一致')
    if abs(a['run']['elapsed'] - b['run']['elapsed']) > 1 or any(
            row['run']['elapsed'] < row['plan']['seconds'] for row in (a, b)):
        raise ValueError('运行时间不一致或提前停止')
    return {'世界': a['source']['sha256'], '改前': metrics(a), '改后': metrics(b)}


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--name', default='default')
    modes = cli.add_subparsers(dest='mode', required=True)
    modes.add_parser('prepare').add_argument('output', type=Path)
    modes.add_parser('verify').add_argument('sample', type=Path)
    observe_cli = modes.add_parser('observe')
    observe_cli.add_argument('sample', type=Path)
    observe_cli.add_argument('output', type=Path)
    observe_cli.add_argument('--seconds', type=int, default=21600)
    observe_cli.add_argument('--seed', type=int, default=82417)
    comparison = modes.add_parser('compare')
    comparison.add_argument('before', type=Path)
    comparison.add_argument('after', type=Path)
    args = cli.parse_args()
    if args.mode == 'prepare':
        prepare(args.output, args.name)
        print(args.output / 'sample-0')
        return
    if args.mode == 'verify':
        result = verify(args.sample, args.name)
    elif args.mode == 'observe':
        result = metrics(observe(args.sample, args.output, args.name, args.seconds, args.seed))
    else:
        result = compare(args.before, args.after)
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == '__main__':
    main()
