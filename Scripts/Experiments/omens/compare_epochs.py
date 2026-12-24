"""核对两次千年实验的源、普查、步数和终档；只导出汇总，不分发存档。"""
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
    if spans[0]['year'] + 1000 != report['ending']:
        raise ValueError('年数不一致')
    return dict(snapshot=report['snapshot'], seed=report['seed'], source=report['source']['sha256'],
                initial=run['samples'][0]['values'], final=run['samples'][-1]['values'],
                years=1000, days=report['DaySeconds'], speed=report['speed'], samples=spans,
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
    if a['timed']['steps'] != b['timed']['steps']:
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
