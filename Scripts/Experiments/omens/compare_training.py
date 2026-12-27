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


def milestones(records, years):
    """每个观察窗单独截尾。消失者不推定死亡，首次实践只计本人经验实际增加。"""
    result = Counter()
    waits = []
    for row in records.values():
        for start, end, name in [('nine', 'base', 'toBase'), ('base', 'core', 'toCore')]:
            if start not in row or row[start] > years - 20:
                continue
            result[name + 'Eligible'] += 1
            if row.get(end, float('inf')) - row[start] <= 20:
                result[name + 'Within'] += 1
            elif row['last'] < row[start] + 19.9:
                result[name + 'Lost'] += 1
        if 'base' not in row or row['base'] > years - 5:
            continue
        result['follow'] += 1
        if row.get('injured'):
            result['underHalf'] += 1
        if 'wait' in row:
            waits.append(row['wait'])
            if row['wait'] <= 1:
                result['yearOne'] += 1
    return result, waits


def town_history(obs):
    """按实际样本时刻分段。外来人口与生育分开，未记录的旧局不推算为零。"""
    samples = obs['run']['samples']
    stop = min(samples, key=lambda row: abs(row['time'] / (360 * obs['DaySeconds']) - 30))
    counts = obs['run']['counters']
    def present(row):
        return row['population'] - row.get('population.households', 0) - row.get('population.individuals', 0)
    # 只有现场人物能经过原版行动入口。按两个相邻快照的平均人数估计暴露人年。
    years = sum((present(a['values']) + present(b['values'])) * .5 * (b['time'] - a['time'])
                for a, b in zip(samples, samples[1:])) / (360 * obs['DaySeconds'])
    def period(start, end):
        a, b = start['values'], end['values']
        result = dict(year=end['time'] / (360 * obs['DaySeconds']), total=b['population'],
                      growth=b['population'] - a['population'], cities=b.get('cities', 0),
                      present=present(b),
                      town={k: v for k, v in b.items() if k.startswith(('town.', 'census.'))})
        if not any(k.startswith('vital.') for k in counts):
            return result
        flows = {k: b.get(k, 0) - a.get(k, 0) for k in counts if k.startswith(('vital.', 'cause.'))}
        def both(key):
            return sum(flows.get('vital.' + key + layer, 0) for layer in ('.native', '.roll'))
        result.update(births=both('born'), deaths=both('dead'), flows=flows)
        if 'vital.created' in counts or 'vital.migrated' in counts:
            migrants = flows.get('vital.migrated', 0)
            result.update(migrants=migrants, residual=result['growth'] - both('born') + both('dead') - migrants)
        return result
    # 只有实验开启时才生成这些计数。旧样本保留缺失值，不将缺失解读成没有人协防。
    return dict(presentYears=years, response={k: v for k, v in counts.items() if k.startswith(('watch.', 'lastAttacker.', 'evacuation.', 'roll.'))},
                actions={k: v for k, v in samples[-1]['values'].items() if k.startswith('actions.')},
                first=period(samples[0], stop), later=period(stop, samples[-1]),
                whole=period(samples[0], samples[-1]),
                farm={k: v for k, v in counts.items() if k.startswith('farm.')})


def collect(root, measured):
    """实际运转按日累计，战斗与定时收益另计；炼气时间从全部月度记录重建。"""
    obs = read(root / 'observed.json')
    measured['townHistory'] = town_history(obs)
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
    records = defaultdict(dict)
    stage_years = Counter()
    # 月度抽样反映当时挂着的任务，不能当作实收天数。
    initial_ids = set()
    cohort = Counter()
    assignments = Counter()
    years = 0
    layers = 0
    with (root / 'trace.csv').open(encoding='utf-8') as stream:
        for row in csv.DictReader(stream):
            item = records[row['id']]
            t = float(row['time']) / (360 * obs['DaySeconds'])
            if t == 0:
                initial_ids.add(row['id'])
            item['last'] = t
            if int(row['layers']) >= 9:
                item.setdefault('nine', t)
            if int(row['level']) >= 1:
                if 'base' not in item:
                    item.update(base=t, initial=float(row['exp']))
                    if 'hp' in row:
                        item['injured'] = 2 * float(row['hp']) < float(row['maxhp'])
                if float(row['exp']) > item['initial']:
                    item.setdefault('wait', t - item['base'])
            if int(row['level']) >= 2:
                item.setdefault('core', t)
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
                delta = max(0, int(row['layers']) - int(previous['layers']))
                layers += delta
                if t <= 10 and row['id'] in initial_ids:
                    cohort['layers'] += delta
                    cohort['days'] += days
                assignments[previous.get('task', 'unknown')] += 1
    measured['cohort'] = cohort
    measured['tasks'] = assignments
    if c.get('clock.months') != round(measured['years'] * 12):
        raise ValueError('月界不同 ' + str(root))
    measured['window'], measured['waits'] = milestones(records, measured['years'])
    measured['journeys'] = {name: c.get('training.' + name, 0) for name in
                            ('depart', 'arrive', 'approach', 'first', 'latency')}
    for field in ('productive', 'income'):
        prefix = 'training.' + field + '.'
        measured[field] = {k[len(prefix):]: v for k, v in c.items() if k.startswith(prefix)}
    if measured['productive']:
        if abs(sum(measured['productive'].values()) + c.get('training.empty', 0) - sum(work.values())) > .01:
            raise ValueError('实收日和空等日不平 ' + str(root))
        if abs(sum(measured['income'].values()) - sum(gains.values())) > .01:
            raise ValueError('各途径收入与主辅修账不平 ' + str(root))
    measured['evidence'] = {k: v for k, v in c.items() if k.startswith(('training.', 'work.blocked.'))}
    measured['decisions'] = {k.removeprefix('decision.'): v for k, v in c.items() if k.startswith('decision.')}
    measured['activity'] = {k: v for k, v in c.items()
                            if k.startswith(('spread.', 'segments.', 'survey.', 'ecology.', 'activity.'))}
    if measured['journeys']['first'] > measured['journeys']['arrive'] or (
            measured['journeys']['arrive'] > measured['journeys']['depart']):
        raise ValueError('首收、抵达与出发记录不符 ' + str(root))
    # 到期为复查次数，同一人可多次到期。仅核对同一次交接中有明确先后的事件。
    sequence = ('review', 'accept', 'depart', 'arrive', 'first')
    progress = [c.get('activity.' + name, 0) for name in sequence]
    if progress != sorted(progress, reverse=True):
        raise ValueError('预约结算顺序不符 ' + str(root))
    if c.get('activity.review', 0) != c.get('activity.accept', 0) + c.get('activity.deferred', 0):
        raise ValueError('预约仲裁缺去向 ' + str(root))
    if c.get('segments.carried', 0) > c.get('segments.harvest', 0) + .001:
        raise ValueError('携带超出采集量 ' + str(root))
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
    journey = sum((Counter(x['journeys']) for x in samples), Counter())
    cohort = sum((Counter(x['cohort']) for x in samples), Counter())
    result['initialYears'] = cohort['days'] / 360
    result['initialDecade'] = ratio(3600 * cohort['layers'], cohort['days'])
    result['tasks'] = sum((Counter(x['tasks']) for x in samples), Counter())
    result['journeys'] = journey
    years = sum(sum(x['stageYears'].values()) for x in samples)
    result['observedYears'] = years
    result['perCentury'] = {name: ratio(100 * journey[name], years) for name in ('depart', 'arrive', 'first')}
    result['activity'] = sum((Counter(x['activity']) for x in samples), Counter())
    result['stageFirst'] = {key: ratio(100 * result['activity']['activity.receipts.' + key],
                                      sum(x['stageYears'][key] for x in samples))
                            for key in map(str, range(5)) if any('activity.receipts.' + key in x['activity'] for x in samples)}
    result['decisions'] = sum((Counter(x['decisions']) for x in samples), Counter())
    result['firstDays'] = ratio(journey['latency'], journey['first'])
    result['approachDays'] = ratio(journey['approach'], journey['arrive'])
    result['perHundredDays'] = ratio(100 * total('layers'), total('daysQi'))
    # 只在整批都具备同一种观测时加总。无旧回执时允许对照人口，不从净增量反推出生。
    result['towns'] = {}
    for phase in ('first', 'later', 'whole'):
        data = [item['townHistory'][phase] for item in samples]
        result['towns'][phase] = {key: sum(row[key] for row in data)
                                  for key in ('total', 'growth', 'cities', 'present', 'births', 'deaths', 'migrants', 'residual')
                                  if all(key in row for row in data)}
    for area in ('farm', 'response', 'actions'):
        result[area] = sum((Counter(item['townHistory'][area]) for item in samples), Counter())
    result['presentYears'] = sum(item['townHistory']['presentYears'] for item in samples)
    if all('actions.seen' in item['townHistory']['actions'] for item in samples):
        result['actionsPerYear'] = {k: ratio(v, result['presentYears']) for k, v in result['actions'].items()}
    result['mainIncome'] = sum(x['income'].get('main', 0) for x in samples) if any(x['income'] for x in samples) else None
    result['window'] = sum((Counter(x['window']) for x in samples), Counter())
    waits = [w for x in samples for w in x['waits']]
    result['medianWait'] = statistics.median(waits) if waits else None
    result['stageTime'] = {i: ratio(sum(x['stageDays'][i] for x in samples),
                                   sum(x['stageYears'][i] for x in samples)) for i in map(str, range(5))}
    for count in ['qualified', 'built']:
        result[count] = {n: sum(s[count][n] for s in samples) for n in samples[0][count]}
    if catalog:
        active = {m['id'].removeprefix('Cultiway.') for m in catalog if m['active']}
        timings = [values for name, values in paths.items() if name in active]
        result['activeMainRate'] = ratio(sum(x['primary'] for x in timings), sum(x['scheduled'] for x in timings))
        # 去掉基础法、战斗和定时法。工作时间和实收量分别报，不能把兼修收益算给主修。
        specialists = [p for key, p in paths.items() if key in active and key != 'Standard']
        result['specialtyDays'] = sum(p['scheduled'] for p in specialists)
        result['specialtyDirect'] = sum(p['primary'] for p in specialists)
        result['specialtyRate'] = ratio(result['specialtyDirect'], result['specialtyDays'])
        result['specialtyYield'] = sum(p['gained'] for p in specialists)
        result['activePracticed'] = sum(x['days'] > 0 for x in timings)
        result['activeMethods'] = len(active)
    for kind in ['teachers', 'texts']:
        n = sum(s[kind]['first'] for s in samples)
        result[kind] = {k: ratio(sum((s[kind][k] or 0) * s[kind]['first'] for s in samples), n)
                        for k in ['lead', 'breadth']}
        result[kind]['n'] = n
    return result


def check_pair(folder, name):
    """旧实验两侧都未记录初始化时仍能复算。新实验必须等身份、等脚点、等初始等待。"""
    target = folder.parent / name
    pair = compare(folder, target)
    if (folder / 'start.json').exists() or (target / 'start.json').exists():
        initial = read(folder / 'start.json')
        if not initial or initial != read(target / 'start.json'):
            raise ValueError('配对人物初始位置或等待不同 ' + str(target))
    if pair['before']['steps'] != pair['after']['steps']:
        raise ValueError('同参数模拟步数不同 ' + str(target))
    return pair


def calendars(pairs, side):
    """同种子同倍速，按两档日历都有的功法及其较少一侧人年加权。只用相邻同书记录。"""
    groups = defaultdict(dict)
    for pair in pairs:
        data = pair[side]
        p = data['plan']
        groups[p['seed'], p['speed']][p['daySeconds']] = data['methods']
    days = sorted({day for group in groups.values() for day in group})
    if len(days) != 2:
        return None
    head = tail = exposure = 0
    for group in groups.values():
        if len(group) != 2:
            continue
        a, b = (group[key] for key in days)
        for method in sorted((a.keys() & b.keys()) - {'None'}):
            shared = min(a[method]['years'], b[method]['years'])
            if shared > 0:
                exposure += shared
                head += shared * a[method]['perDecade']
                tail += shared * b[method]['perDecade']
    return dict(days=days, years=exposure, short=ratio(head, exposure), long=ratio(tail, exposure))


def matrix(root):
    """遍历种子、条件和改前改后三层目录。拒绝不同原档或重复条件。"""
    pairs = []
    optimized = []
    interim = []
    civil, shift, repeats = [], [], []
    seen = set()
    for folder in sorted(root.glob('*/*/pre')):
        pair = check_pair(folder, 'post')
        for phase, rel in [('before', 'pre'), ('after', 'post')]:
            collect(folder.parent / rel, pair[phase])
        plan = pair['before']['plan']
        key = (plan['seed'], plan['daySeconds'], plan['speed'])
        if key in seen or pairs and pairs[0]['before']['inputs'] != pair['before']['inputs']:
            raise ValueError('重复条件或不同原档')
        seen.add(key)
        pairs.append(pair)
        for label, rows in [('mid', interim), ('opt', optimized), ('civil', civil), ('shift', shift),
                            ('repeat', repeats)]:
            if (folder.parent / label).exists():
                partial = check_pair(folder, label)
                rows.append(collect(folder.parent / label, partial['after']))
    if not pairs:
        raise ValueError('没有成对的输入')
    groups = defaultdict(list)
    for pair in pairs:
        p = pair['before']['plan']
        groups[f"{p['daySeconds']}-{p['speed']}"].append(pair)
    groups['all'] = pairs
    catalog = read(root / 'cost.json')['after']['kinds'] if (root / 'cost.json').exists() else []
    # 固定同一试验中同种功法两侧都有的在岗量，单列构成不同带来的分母变化。
    active = {m['id'].removeprefix('Cultiway.') for m in catalog if m['active']} - {'Standard'}
    weighted = defaultdict(Counter)
    common = prior = current = 0
    for pair in pairs:
        old, new = (pair[key]['plans'] for key in ('before', 'after'))
        for method in sorted(old.keys() & new.keys() & active):
            a, b = sum(old[method].values()), sum(new[method].values())
            if min(a, b) <= 0:
                continue
            row = weighted[method]
            row['days'] += min(a, b)
            row['pairs'] += 1
            row['before'] += min(a, b) * old[method]['main'] / a
            row['after'] += min(a, b) * new[method]['main'] / b
            common += min(a, b)
            prior += min(a, b) * old[method]['main'] / a
            current += min(a, b) * new[method]['main'] / b
    for row in weighted.values():
        for side in ('before', 'after'):
            row[side] /= row['days']
    matched = dict(days=common, before=ratio(prior, common), after=ratio(current, common), methods=weighted)
    for pair in pairs:
        key = str(pair['before']['plan']['daySeconds'])
        groups[key].append(pair)
    return dict(pairs=pairs, calendars={side: calendars(pairs, side) for side in ('before', 'after')},
                matched=matched, civil=civil, shift=shift, repeats=repeats, interim=interim, optimized=optimized,
                optimizedSummary=summarize(optimized, catalog) if optimized else None,
                groups={k: {phase: summarize([p[phase] for p in group], catalog)
                                       for phase in ['before', 'after']} for k, group in groups.items()})


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path)
    args = parser.parse_args()
    print(json.dumps(matrix(args.root), ensure_ascii=False, indent=2, allow_nan=False))
