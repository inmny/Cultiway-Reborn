"""按同档、同日历核对修行长跑。仅从已采集的事实统计，期末人数与累计突破分开。"""
import argparse
import csv
import hashlib
import json
from collections import Counter, defaultdict
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def hashes(root):
    return {str(f.relative_to(root)): hashlib.sha256(f.read_bytes()).hexdigest()
            for f in sorted(root.rglob('*')) if f.is_file()}


def sample(root, days):
    """只有相邻、同版同法且期初仍在炼气的观察区间才进入方法分母。"""
    last, peak, directions = {}, {}, defaultdict(set)
    assisted = set()
    counts, heads = defaultdict(Counter), defaultdict(set)
    with (root / 'trace.csv').open(encoding='utf-8') as stream:
        for row in csv.DictReader(stream):
            uid = row['id']
            key = row['method'].removeprefix('Cultiway.')
            old = last.get(uid)
            last[uid] = row
            peak[uid] = max(int(row['level']), peak.get(uid, 0))
            if key != 'None':
                directions[uid].add(key)
            if int(row['aids']):
                assisted.add(uid)
            if old is None or old['book'] != row['book'] or old['level'] != '0' or old['method'] != row['method']:
                continue
            span = (float(row['time']) - float(old['time'])) / days
            delta = int(row['layers']) - int(old['layers'])
            if not 0 < span <= 60 or delta < 0:
                continue
            heads[key].add(uid)
            r = counts[key]
            r['years'] += span / 360
            r['layers'] += delta
            r['practice'] += max(0, float(row['exp']) - float(old['exp']))
            if int(row['level']) > 0:
                r['founded'] += 1
                r['age'] += int(row['age'])
    result = {}
    for key, r in sorted(counts.items()):
        result[key] = dict(people=len(heads[key]), years=r['years'], layers=r['layers'],
                           perDecade=r['layers'] * 10 / r['years'], monthsPerYear=r['practice'] / r['years'],
                           founded=r['founded'], age=r['age'] / r['founded'] if r['founded'] else None)
    return dict(methods=result, assisted=len(assisted), changed=sum(len(p) > 1 for p in directions.values()),
                observedPeak=dict(Counter(peak.values())), lastSeen=dict(Counter(int(p['level']) for p in last.values())))


def measure(root):
    data = read(root / 'observed.json')
    run = data['run']
    counts = run['counters']
    plan = read(root / 'plan.json')
    if run['result'] != 'time' or abs(run['elapsed'] - plan['seconds']) > 1:
        raise ValueError(f'{root} 实验时长不符')
    years = plan['seconds'] / plan['daySeconds'] / 360
    stages = data['ledger'][-1]
    paths = data['outcomes']['growth'].values()
    levels = [k.get('growth.xian.circulate_qi', 0) for k in paths]
    advances = []
    for stage in range(1, 5):
        total = int(counts.get('age.count.' + str(stage), 0))
        age = counts.get('age.sum.' + str(stage), 0)
        advances.append(dict(total=total, ageSum=age, meanAge=age / total if total else None))
    files = root / 'sample-0'
    # 复核包允许只带 sample.json 与保存时的实测清单，不能把这种目录误报成零字节存档。
    sizes = {p.name: p.stat().st_size for p in files.glob('*') if p.is_file() and p.name != 'sample.json'}
    if not sizes:
        sizes = read(root / 'sizes.json')
    if 'map.wbox' not in sizes or not sizes['map.wbox']:
        raise ValueError('缺少世界文件大小 ' + str(root))
    inputs = hashes(root / 'world') if (root/'world').exists() else read(root / 'inputs.json')
    return dict(inputs=inputs, plan=plan, years=years, first=data['ledger'][0]['stages'],
                ages=advances, qualified={h: sum(n >= h for n in levels) for h in [1, 3, 5, 7, 9]},
                end=stages['stages'][:5], books=stages['books'], titles=stages['definitions'],
                gained=counts.get('resident.gained', 0), population=run['samples'][-1]['values']['population'],
                elapsed=run['elapsed'], seconds=run['realSeconds'], steps=run['steps'], gc=run['gc'],
                p95=run['p95'], bytes=sum(sizes.values()), heap=stages['memory'], files=sizes,
                **sample(root, plan['daySeconds']))


def compare(before, after):
    data = [measure(Path(folder)) for folder in (before, after)]
    for key in ('inputs', 'plan', 'first'):
        if not data[0][key] or data[0][key] != data[1][key]:
            raise ValueError('两组输入不同 ' + key)
    return dict(before=data[0], after=data[1])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('before', type=Path)
    parser.add_argument('after', type=Path)
    args = parser.parse_args()
    print(json.dumps(compare(args.before, args.after), ensure_ascii=False, indent=2))
