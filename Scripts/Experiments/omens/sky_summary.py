"""汇总 natural.py 的正式输出。忽略兄弟部位的排列顺序，同时保留真正不同的上下游。"""
import argparse
import csv
import json
from collections import Counter
from pathlib import Path


def identify(row):
    parts = row['Name'].strip('/').split('/')[1:]
    links = list(map(int, row['Route'].split('/')))
    if len(parts) != len(links) or any(not -1 <= x < i for i, x in enumerate(links)):
        raise ValueError('天象上游丢失或形成回路')

    def tree(i):
        children = sorted(tree(k) for k, parent in enumerate(links) if parent == i)
        return parts[i] + '(' + ','.join(children) + ')'

    roots = sorted(tree(i) for i, parent in enumerate(links) if parent == -1)
    return tuple(sorted(parts)), '+'.join(roots)


def summarize(folders, output):
    output.mkdir(parents=True, exist_ok=True)
    sets, shapes, summary = set(), set(), {}
    appearances = []
    for folder in folders:
        data = json.loads((folder / 'result.json').read_text(encoding='utf8'))
        rows = data['rows']
        if len({r['Id'] for r in rows}) != len(rows):
            raise ValueError(f'{folder} 有重复交付')
        keys = [identify(r) for r in rows]
        sets.update(k for k, _ in keys)
        shapes.update(t for _, t in keys)
        save = folder / 'sample-0'
        last = data['records'][-1]['trend']
        counters = ['Delivered', 'Clean', 'Dirty', 'Rinsed', 'Spent', 'Drained', 'Fed',
                    'Quenched', 'Linked', 'Bolt', 'Ore', 'Escapes', 'Visits']
        summary[folder.name] = dict(
            started=data['produced'], completed=len(rows),
            combinations=len({k for k, _ in keys}), trees=len({t for _, t in keys}),
            sizes=Counter(len(k) for k, _ in keys),
            parts=Counter(p for k, _ in keys for p in k),
            effects={key: sum(r[key] for r in rows) for key in counters},
            matured=last['Awakened'], harvested=last['Gathered'],
            storage=sum(f.stat().st_size for f in save.rglob('*') if f.is_file() and f.name != 'sample.json'),
            skyBytes=data['skyBytes'], eventBytes=data['eventBytes'],
            performance={k: data['run'][k] for k in ['elapsed', 'realSeconds', 'steps', 'gc', 'frames', 'p95']})
        for (_, shape), row in zip(keys, rows):
            appearances.append(dict(world=folder.name, tree=shape, **row))
    result = dict(worlds=summary, combinations=len(sets), trees=len(shapes))
    (output / 'summary.json').write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding='utf8')
    if appearances:
        with (output / 'skies.csv').open('w', newline='', encoding='utf-8-sig') as stream:
            writer = csv.DictWriter(stream, fieldnames=appearances[0])
            writer.writeheader()
            writer.writerows(appearances)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('output', type=Path)
    cli.add_argument('worlds', nargs='+', type=Path)
    args = cli.parse_args()
    summarize(args.worlds, args.output)
