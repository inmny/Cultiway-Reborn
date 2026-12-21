"""从五境列传和两份游戏回放计算客观指标，不改写传记。"""
import argparse
import collections
import json
import re
from pathlib import Path
from statistics import median

from prepare_replay import decode


NUM = r'[0-9零〇一二两三四五六七八九十百千万元]+'
TIME = re.compile(rf'^(?:(?:自|从|至|到|早在|直至|到了|第)?{NUM}年|同年|次年|翌年|是年|当年|这一年|其后|此后|其间|后来|早在易手前)')


def summarize(people, edition):
    counts = collections.Counter()
    normalized = []
    for person in people:
        paragraphs = [x['text'] for x in person[edition]]
        name = person['who']
        sentences = [s for line in paragraphs for s in re.split('[。！？]', line) if s]
        counts['people'] += 1
        counts['chars'] += sum(map(len, paragraphs))
        if name:
            counts['names'] += sum(line.count(name) for line in paragraphs)
            counts['namedChars'] += sum(map(len, paragraphs))
        for lines, unit in [(paragraphs, 'para'), (sentences, 'sentence')]:
            counts[unit] += len(lines)
            counts[unit + 'Time'] += sum(bool(TIME.match(s)) for s in lines)
            counts[unit + 'Pairs'] += len(lines) - 1
            if name:
                counts[unit + 'Repeat'] += sum(name in a and name in b for a, b in zip(lines, lines[1:]))
        for line in sentences:
            if name:
                line = line.replace(name, '人')
            normalized.append(re.sub(NUM, '数', line))
    counts['patterns'] = len(set(normalized))
    counts['most'] = collections.Counter(normalized).most_common(1)[0][1]
    return dict(counts)


def collect_runs(paths):
    report = json.loads(paths[0].read_text(encoding='utf-8'))
    for path in paths[1:]:
        repeated = json.loads(path.read_text(encoding='utf-8'))
        assert repeated['outputs'] == report['outputs'] and not repeated['different']
        for key, times in repeated['metrics'].items():
            report['metrics'][key].extend(times)
    return report


def compare(page, before, after):
    worlds = decode(page)
    changes = {(x['world'], x['key']): x['revisions'] for x in after['outputs']}
    originals = {(x['world'], x['key']): x['revisions']['Life'] for x in before['outputs']}
    people = []
    covered = set()
    for world, data in worlds.items():
        ids = {r['Id'] for r in data['records']}
        for view in data['best']:
            key = view['key']
            if not key.startswith('actor:'):
                continue
            before_text = view['texts']
            assert ''.join(x['text'] for x in before_text) == ''.join(x['text'] for x in originals[world, key])
            proof = [i for x in before_text for i in x['proof']]
            assert len(proof) == len(set(proof)) == view['count'] and set(proof) <= ids
            covered.update((world, i) for i in proof)
            revisions = changes[world, key]
            for style, texts in revisions.items():
                references = [i for x in texts for i in x['proof']]
                if style == 'Brief':
                    assert 0 < len(references) <= 3 and references == [i for i in proof if i in references]
                else:
                    assert references == proof
                assert all(t['text'] and (not t['origin'] or t['origin'] in ids) for t in texts)
            people.append(dict(world=world, key=key, who=view['who'], count=view['count'], old=before_text, **revisions))
    assert len(people) == len(changes) == len(originals) == 808
    assert not before['different'] and not after['different']
    summary = {}
    for size, group in [('all', people), ('long', [p for p in people if p['count'] >= 10])]:
        summary[size] = [summarize(group, edition) for edition in ['old', 'Life']]
    summary['distinct'] = len(covered)
    summary['proof'] = sum(p['count'] for p in people)
    summary['time'] = [{key: median(values) for key, values in version['metrics'].items()} for version in [before, after]]
    return people, summary


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('page', type=Path)
    parser.add_argument('old', type=Path)
    parser.add_argument('new', type=Path, nargs='+')
    args = parser.parse_args()
    _, stats = compare(args.page, json.loads(args.old.read_text()), collect_runs(args.new))
    print(json.dumps(stats, ensure_ascii=False, indent=2))
