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


def verify(sample, name, checks='verify_autonomy.script'):
    meta = json.loads(read(sample / 'sample.json'))
    if digest(sample) != meta['sha256'] or meta.get('origin') != 'prepared':
        raise ValueError('使用 prepare 生成的原始村庄样本')
    with tempfile.TemporaryDirectory(prefix='autonomy-') as tmp:
        folder = Path(tmp)
        shutil.copytree(sample, folder / 'world')
        script = folder / 'check.script'
        source = read(HERE / checks)
        if checks in ('verify_million.script', 'verify_population.script'):
            source = read(HERE / 'population_sample.script') + '\n' + source
        if checks in ('verify_million.script', 'verify_population.script', 'verify_identity.script', 'verify_prodigy.script'):
            source = read(HERE / 'population_town.script') + '\n' + source
        if checks in ('verify_districts.script', 'verify_households.script', 'verify_streets.script', 'verify_visits.script', 'verify_members.script', 'verify_resident_index.script', 'verify_resident_worlds.script', 'verify_resident_archive.script'):
            source = read(HERE / 'population_world.script') + '\n' + source
        script.write_text(source.replace(
            '__FOLDER__', str(folder).replace('"', '""')), encoding='utf-8')
        return dev(name, 'run', script, '--timeout', 150)['result']['Result']


def outcomes(data):
    """只比较观察时间足够的成品。旧报告只有服用事件总数，不能直接追溯到本次产物。"""
    report = data.get('outcomes')
    if report is None or not data['plan'].get('detail', 1):
        return None
    products = report['products']
    pills = [row for row in products if row['Kind'].startswith('pill.')]
    relics = [row for row in products if row['Kind'] == 'artifact']
    paper = [row for row in products if row['Kind'] in ('talisman', 'scroll')]
    mature = [row for row in pills if report['days'] - row['Created'] >= 360]
    samples = data['run']['samples']
    adult_years = sum((b['time'] - a['time']) * a['values'].get('magic.adult', 0)
                      for a, b in zip(samples, samples[1:])) / data['DaySeconds'] / 360
    count = sum(v for k, v in data['run']['counters'].items() if k.startswith('transition.Natural.magic.'))
    return {
        '成年魔法师人年': round(adult_years, 2),
        '每百成年魔法师人年晋级': round(count * 100 / adult_years, 2) if adult_years else None,
        '晋级魔法师人数': sum(any(key.startswith('growth.magic.') for key in person)
                         for person in report['growth'].values()),
        '冥想任务次数': data['run']['counters'].get('job.Cultiway.ActorJob.MagicCultivator', 0),
        '有效冥想世界秒': round(data['run']['counters'].get('magic.seconds', 0), 2),
        '成丹': len(pills), '领到': sum(p['Received'] >= 0 for p in pills),
        '实际服用本批': sum(p['Used'] >= 0 for p in pills),
        '观察满一年': len(mature), '一年内服用': sum(0 <= p['Used'] - p['Created'] <= 360 for p in mature),
        '法宝件数': len(relics), '首位取得者非制作者': sum(p['Recipient'] not in (0, p['Maker']) for p in relics),
        '有主动能力': sum(p['HasActive'] for p in relics), '发动主动': sum(p['Active'] > 0 for p in relics),
        '事件响应': sum(p['Passive'] > 0 for p in relics), '属性结算': sum(p['Stats'] > 0 for p in relics),
        '主动或响应去重': sum(p['Active'] > 0 or p['Passive'] > 0 for p in relics),
        '仅参与属性结算': sum(p['Stats'] > 0 and not (p['Active'] or p['Passive']) for p in relics),
        '任一形式使用': sum(p['Used'] >= 0 for p in relics),
        '制成纸张': len(paper), '领到纸张': sum(p['Received'] >= 0 for p in paper),
        '出手消耗纸张': sum(p['Used'] >= 0 for p in paper),
    }


def metrics(data):
    result = data['run']
    counts = result['counters']
    rows = result['samples']
    last = rows[-1]['values']
    first = next((row['time'] for row in rows if row['values']['sects']), None)
    def total(*keys):
        return int(sum(counts.get(key, 0) for key in keys))
    return {
        '成品追踪': outcomes(data),
        '服用次数': total('elixir.consumed'),
        '魔法晋级': int(sum(v for k, v in counts.items() if k.startswith('transition.Natural.magic.'))),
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
    start_a, start_b = (dict(time=d['run']['samples'][0]['time'], values=dict(d['run']['samples'][0]['values']))
                        for d in (a, b))
    # 旧报告未区分成年与幼年。仅允许这两项新增观察字段，其他起点差异仍拒绝。
    optional = {'magic.adult', 'magic.child'}
    for key in optional:
        if key not in start_a['values'] or key not in start_b['values']:
            start_a['values'].pop(key, None)
            start_b['values'].pop(key, None)
    if a['source']['sha256'] != b['source']['sha256'] or start_a != start_b:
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
    for experiment in ('growth', 'population', 'bonds', 'million', 'districts', 'identity', 'prodigy', 'households', 'streets', 'visits', 'members', 'resident_index', 'resident_worlds', 'resident_archive'):
        modes.add_parser(experiment).add_argument('sample', type=Path)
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
    elif args.mode in ('growth', 'population', 'bonds', 'million', 'districts', 'identity', 'prodigy', 'households', 'streets', 'visits', 'members', 'resident_index', 'resident_worlds', 'resident_archive'):
        result = verify(args.sample, args.name, f'verify_{args.mode}.script')
    elif args.mode == 'observe':
        result = metrics(observe(args.sample, args.output, args.name, args.seconds, args.seed))
    else:
        result = compare(args.before, args.after)
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == '__main__':
    main()
