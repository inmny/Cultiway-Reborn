"""核对两次同档实验的源、日历、普查、步数、空间与终档。"""
import argparse
import json
from pathlib import Path
from verify import read, write


def byte_count(value):
    return len(json.dumps(value, ensure_ascii=False, separators=(',', ':')).encode())


def measure(directory):
    root = Path(directory)
    report = json.loads(read(root / 'result.json'))
    run = report['run']
    folder = root / 'sample-0'
    files = {p.name: p.stat().st_size for p in folder.iterdir()
             if p.is_file() and p.name != 'sample.json'}
    meta = json.loads(read(folder / 'map.meta'))
    packed = meta['mapStats']['custom_data']['custom_data_string']['cultiway.world']
    sections = json.loads(packed)['sections']
    sizes = {k: byte_count(v) for k, v in sections.items()}
    instances = sections['subworlds']['data']['Instances']
    items = sections['objects']['data']['Objects']
    from_sky = [x for x in items if '/sky/' in x.get('Parts', '')]
    lots = [json.loads(x['Parts'])['sections'].get('item.material', {}).get('data', {}).get('Value', {})
            for x in from_sky]
    goods = dict(objects=len(items), sources=len(from_sky),
                 whole=sum(lot.get('Form') == 'Whole' for lot in lots),
                 sourceBytes=sum(byte_count(item) for item in from_sky))
    metrics = sections['opportunities']['data'].get('Evolution')
    spans = []
    for row in report['history']:
        spans.append(dict(row, archive=json.loads(row['archive'])))
    years = int(report['plan']['seconds'] / (360 * report['plan']['daySeconds']))
    if spans[0]['year'] + years != report['ending']:
        raise ValueError('年数不一致')
    epochs = report.get('epochs', [])
    # 时间记录在变更年，最后一个标志按终年截尾。各标志可重叠，不把九项加成总年数。
    ends = [row['date'] for row in epochs[1:]] + [report['ending']]
    durations = {
        title: sum(end - row['date'] for row, end in zip(epochs, ends) if row['label'] & (1 << i))
        for i, title in enumerate(('Renewal','Golden','Schools','Beasts','Corruption',
                                    'Decline','Famine','Fracture','Civil'))
    } if epochs else {}
    totals = {k: v for k,v in run['counters'].items() if k.startswith(('vein.', 'advance.Natural.'))}
    return dict(snapshot=report['snapshot'], seed=report['seed'], source=report['source']['sha256'],
                initial=run['samples'][0]['values'], final=run['samples'][-1]['values'],
                years=years, epochs=epochs, days=report['DaySeconds'], samples=spans,
                speed='150x1' if epochs else report['speed'], duration=durations, totals=totals,
                population=[(s['time'], s['values'].get('population')) for s in run['samples']],
                timed={key: run[key] for key in ('elapsed', 'realSeconds', 'steps', 'gc', 'frames', 'p95')},
                files=files, diskBytes=sum(files.values()), sectionJsonBytes=sizes,
                roomCount=len(instances), evolution=metrics, inventory=goods,
                rooms=[dict(id=x['Id'], template=x['Template'], actors=len(x['Actors']),
                            buildings=len(x['Buildings']), size=byte_count(x)) for x in instances])


def compare(before, after):
    a, b = measure(before), measure(after)
    for key in ('seed', 'source', 'initial', 'speed', 'days', 'years'):
        if a[key] != b[key]:
            raise ValueError('输入不一致 ' + key)
    if any(a['timed'][k] != b['timed'][k] for k in ('elapsed','steps')):
        raise ValueError('步数不一致')
    if sorted(a['samples'][0]['ids']) != sorted(b['samples'][0]['ids']):
        raise ValueError('起始实例不一致')
    return {'before': a, 'after': b}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('before', type=Path)
    parser.add_argument('after', type=Path)
    parser.add_argument('summary', type=Path)
    options = parser.parse_args()
    write(options.summary, compare(options.before, options.after))
