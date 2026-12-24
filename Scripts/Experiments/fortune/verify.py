"""同档气运验证。启动独立游戏后生成一次预置村庄，长跑和回读只对副本操作。"""
import argparse
import json
import shutil
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from run import dev, digest, run, read, write
from autonomy import prepare

CASES = [(82417, .1), (91657, .5)]


def test(name, case, sample, output):
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        folder = Path(tmp)
        source = HERE / (case + '.script')
        if not source.exists():
            source = HERE.parents[1] / 'UiTests' / ('verify_' + case + '.script')
        text = read(source)
        if '__SAMPLE__' in text:
            clone = folder / 'input'
            shutil.copytree(sample, clone)
            if digest(clone) != digest(sample):
                raise ValueError('输入副本发生变化')
            text = text.replace('__SAMPLE__', str(clone).replace('"', '""'))
        script = folder / 'exercise.script'
        script.write_text(text, encoding='utf8')
        data = dev(name, 'run', script, '--timeout', '240')
        write(output / (case + '.json'), data['result']['Result'])


def describe(folder):
    data = json.loads(read(folder / 'result.json'))
    trial = data['run']
    save = folder / 'sample-0'
    sizes = {p.name: p.stat().st_size for p in save.iterdir() if p.is_file() and p.name != 'sample.json'}
    return dict(origin=data['source']['sha256'], commit=data['version'], snapshot=data['snapshot'],
                seed=data['seed'], seconds=trial['elapsed'], day=data['DaySeconds'], speed=data['speed'],
                years=data['outcomes']['days']/360, real=trial['realSeconds'], steps=trial['steps'],
                p95=trial['p95'], gc=trial['gc'], files=sizes, total=sum(sizes.values()),
                initial=trial['samples'][0]['values'], final=trial['samples'][-1]['values'],
                counts={k: v for k, v in trial['counters'].items()
                        if k.startswith(('fortune.', 'made.', 'used.', 'advance.', 'growth.', 'sect.'))},
                growth=data['outcomes']['growth'])


def compare(directory):
    pairs = []
    for seed, day in CASES:
        groups = [describe(directory / f'{side}-{seed}') for side in ('before', 'after')]
        old, new = groups
        if (old['origin'] != new['origin'] or old['speed'] != new['speed'] or
                old['day'] != day or new['day'] != day or old['seed'] != seed or new['seed'] != seed or
                abs(old['seconds'] - new['seconds']) > 1 or abs(new['seconds'] - 3600) > 1):
            raise ValueError('两次运行的起点、种子、时长或日历不一致')
        pairs.append(dict(before=old, after=new))
    write(directory / 'comparison.json', pairs)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('mode', choices=['prepare', 'check', 'before', 'after', 'compare', 'reload'])
    parser.add_argument('directory', type=Path)
    parser.add_argument('--name', default='default')
    args = parser.parse_args()
    root = args.directory.resolve()
    seed_dir = root / 'seed'
    sample = seed_dir / 'sample-0'
    if args.mode == 'prepare':
        prepare(seed_dir, args.name)
    elif args.mode == 'compare':
        compare(root)
    elif args.mode == 'check':
        output = root / 'checks'
        output.mkdir(exist_ok=True)
        for case in ['foundation', 'world', 'view', 'play', 'formation_spaces', 'residents']:
            test(args.name, case, sample, output)
    else:
        for seed, day in CASES:
            output = root / f'{args.mode}-{seed}'
            if args.mode == 'reload':
                output.mkdir(exist_ok=True)
                test(args.name, 'storage', root / f'after-{seed}' / 'sample-0', output)
                continue
            plan = dict(mode='natural', seconds=3600, daySeconds=day, timeout=2400, sample=36,
                        detail=2, save=True, focus='15', seed=seed, speed='x40')
            run(plan, sample, output, args.name)


if __name__ == '__main__':
    main()
