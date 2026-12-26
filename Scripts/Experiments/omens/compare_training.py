"""从同档实验的真实结算回执统计在岗、运功及授业。与 compare_paths 共用原档核验和成长口径。"""
import argparse
import csv
import json
import statistics
from collections import Counter, defaultdict
from pathlib import Path

from compare_paths import compare, read


def ratio(numerator, denominator):
    """没有暴露时间时不报零使用率。"""
    return numerator / denominator if denominator else None


def lineage(counters, kind):
    """按首课学员加权的城内集中度。每位导师和每本书都在本城内计算，避免跨城合并。"""
    prefix = f'lesson.{kind}.'
    cities = defaultdict(Counter)
    for key, value in counters.items():
        if key.startswith(prefix):
            city, item = key[len(prefix):].split('.', 1)
            if item != 'none':
                cities[city][item] += value
    top = heads = effective = 0
    for cohort in cities.values():
        n = sum(cohort.values())
        heads += n
        top += max(cohort.values())
        effective += n ** 3 / sum(x * x for x in cohort.values())
    return dict(first=heads, lead=ratio(top, heads), breadth=ratio(effective, heads), towns=cities)


def collect(root, measured):
    """实际运转按日累计，战斗与定时收益另计；炼气时间从全部月度记录重建。"""
    obs = read(root / 'observed.json')
    c = obs['run']['counters']
    work = Counter({k.removeprefix('training.days.'): v for k, v in c.items() if k.startswith('training.days.')})
    taken = Counter({k.removeprefix('training.used.Cultiway.'): v for k, v in c.items() if k.startswith('training.used.')})
    if abs(sum(work.values()) - sum(taken.values())) > .01:
        raise ValueError('运转日与投入不平 ' + str(root))
    gains = Counter({k.removeprefix('training.earned.Cultiway.'): v for k, v in c.items()
                     if k.startswith('training.earned.')})
    plans = defaultdict(Counter)
    for key, number in c.items():
        if key.startswith('training.plan.'):
            book, role = key.removeprefix('training.plan.Cultiway.').rsplit('.', 1)
            plans[book][role] += number
    if abs(sum(sum(v.values()) for v in plans.values()) - sum(work.values()) + work['untrained']) > .01:
        raise ValueError('按主修归组的在岗时间不平 ' + str(root))
    last = {}
    stage_years = Counter()
    years = 0
    layers = 0
    with (root / 'trace.csv').open(encoding='utf-8') as stream:
        for row in csv.DictReader(stream):
            previous = last.get(row['id'])
            last[row['id']] = row
            if previous is None:
                continue
            days = (float(row['time']) - float(previous['time'])) / obs['DaySeconds']
            if 0 < days <= 60:
                stage_years[previous['level']] += days / 360
                if previous['level'] != '0':
                    continue
                years += days / 360
                layers += max(0, int(row['layers']) - int(previous['layers']))
    if c.get('clock.months') != round(measured['years'] * 12):
        raise ValueError('月界不同 ' + str(root))
    measured['stageYears'] = stage_years
    measured['stageDays'] = {str(i): c.get(f'training.stage.{i}', 0) for i in range(5)}
    measured['built'] = {n: sum(row.get('growth.xian.build_foundation', 0) >= n
                                for row in obs['outcomes']['growth'].values()) for n in [1, 4, 8]}
    paid = c.get('training.stage.0', 0)
    measured.update(work=work, used=taken, harvested=gains, plans=plans, yearsQi=years, layers=layers, daysQi=paid,
                    daysPerYear=ratio(paid, years), perDecade=ratio(10 * layers, years),
                    external={k.removeprefix('training.external.Cultiway.'): v for k, v in c.items() if k.startswith('training.external.')},
                    seats=c.get('lesson.paid', 0), teachers=lineage(c, 'teacher'), texts=lineage(c, 'text'),
                    continued=c.get('training.continued', 0), dry=c.get('training.empty', 0),
                    interrupted=c.get('training.interrupted', 0), recovered=c.get('training.recovered', 0))
    return measured


def summarize(samples, catalog=()):
    """按观察量汇总，时间和存储按世界报告。"""
    work, taken, plans = Counter(), Counter(), defaultdict(Counter)
    for item in samples:
        work.update(item['work'])
        taken.update(item['used'])
        for method, uses in item['plans'].items():
            plans[method].update(uses)
    paths = {}
    for method in sorted(plans.keys() | taken.keys() | {m for s in samples for m in s['external']}):
        main = plans[method]
        duration = sum(main.values())
        rows = [s['methods'].get(method, {}) for s in samples]
        years = sum(x.get('years', 0) for x in rows)
        paths[method] = dict(days=taken[method], scheduled=duration, primary=main['main'],
                             gained=sum(s['harvested'].get(method, 0) for s in samples),
                             external=sum(s['external'].get(method, 0) for s in samples),
                             share=ratio(taken[method], sum(taken.values())),
                             actual=ratio(main['main'], duration), years=years,
                             perDecade=ratio(10 * sum(x.get('layers', 0) for x in rows), years))
    ages = []
    for i in range(4):
        count = sum(s['ages'][i]['total'] for s in samples)
        ages.append(dict(count=count, mean=ratio(sum(s['ages'][i]['ageSum'] for s in samples), count)))
    def total(key):
        return sum(s[key] for s in samples)
    result = dict(worlds=len(samples), ages=ages, daysPerYear=ratio(total('daysQi'), total('yearsQi')),
                  perDecade=ratio(10 * total('layers'), total('yearsQi')), work=dict(work),
                  mainRate=ratio(work['main'], sum(work.values()) - work['untrained']),
                  paths=paths, seconds=total('seconds'), saved=total('bytes') / len(samples),
                  meanHeap=total('heap') / len(samples), steps=total('steps'),
                  meanActive=total('yearsQi') / len(samples), emptyDays=total('dry'),
                  medianP95=statistics.median(s['p95'] for s in samples), population=total('population'),
                  active=total('yearsQi'), switched=total('changed'), continued=total('continued'),
                  interrupted=total('interrupted'), recovered=total('recovered'), gc=total('gc'))
    result['stageTime'] = {i: ratio(sum(x['stageDays'][i] for x in samples),
                                   sum(x['stageYears'][i] for x in samples)) for i in map(str, range(5))}
    for count in ['qualified', 'built']:
        result[count] = {n: sum(s[count][n] for s in samples) for n in samples[0][count]}
    if catalog:
        active = {m['id'].removeprefix('Cultiway.') for m in catalog if m['active']}
        timings = [values for name, values in paths.items() if name in active]
        result['activeMainRate'] = ratio(sum(x['primary'] for x in timings), sum(x['scheduled'] for x in timings))
        result['activePracticed'] = sum(x['days'] > 0 for x in timings)
        result['activeMethods'] = len(active)
    for kind in ['teachers', 'texts']:
        n = sum(s[kind]['first'] for s in samples)
        result[kind] = {k: ratio(sum((s[kind][k] or 0) * s[kind]['first'] for s in samples), n)
                        for k in ['lead', 'breadth']}
        result[kind]['n'] = n
    return result


def matrix(root):
    """遍历种子、条件和改前改后三层目录。拒绝不同原档或重复条件。"""
    pairs = []
    optimized = []
    seen = set()
    for folder in sorted(root.glob('*/*/pre')):
        pair = compare(folder, folder.parent / 'post')
        for phase, rel in [('before', 'pre'), ('after', 'post')]:
            collect(folder.parent / rel, pair[phase])
        if pair['before']['steps'] != pair['after']['steps']:
            raise ValueError('同参数模拟步数不同 ' + str(folder))
        plan = pair['before']['plan']
        key = (plan['seed'], plan['daySeconds'], plan['speed'])
        if key in seen or pairs and pairs[0]['before']['inputs'] != pair['before']['inputs']:
            raise ValueError('重复条件或不同原档')
        seen.add(key)
        pairs.append(pair)
        supplement = folder.parent / 'opt'
        if supplement.exists():
            alternative = compare(folder, supplement)
            optimized.append(collect(supplement, alternative['after']))
    if not pairs:
        raise ValueError('没有成对的输入')
    groups = defaultdict(list)
    for pair in pairs:
        p = pair['before']['plan']
        groups[f"{p['daySeconds']}-{p['speed']}"].append(pair)
    groups['all'] = pairs
    catalog = read(root / 'cost.json')['after']['kinds'] if (root / 'cost.json').exists() else []
    return dict(pairs=pairs, optimized=optimized, optimizedSummary=summarize(optimized, catalog) if optimized else None,
                groups={k: {phase: summarize([p[phase] for p in group], catalog)
                                       for phase in ['before', 'after']} for k, group in groups.items()})


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path)
    args = parser.parse_args()
    print(json.dumps(matrix(args.root), ensure_ascii=False, indent=2, allow_nan=False))
