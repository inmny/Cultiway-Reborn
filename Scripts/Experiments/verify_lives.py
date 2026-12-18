"""在独立游戏运行人物交接试验。按参数顺序复用原档、测试目录和结果。"""
import argparse
import json
import shutil
from pathlib import Path

from run import HERE, ROOT, dev, digest, read, write


def run_cases(sample, output, cases, name, count, events, save):
    sample = sample.resolve()
    output = output.resolve()
    if sample == output or output.is_relative_to(sample):
        raise ValueError('单独指定实验目录')
    output.mkdir(exist_ok=True, parents=True)
    world = output / 'world'
    if not world.exists():
        shutil.copytree(sample, world)
    if digest(world) != digest(sample):
        raise ValueError('副本与原档不一致')
    prefix = 'using Friflo.Engine.ECS;\nusing Cultiway.Content.Autonomy;\n' + read(HERE / 'population_world.script')
    for case in cases:
        if not case.isidentifier():
            raise ValueError('未知用例')
        path = output / (case + '.script')
        shared = {'worlds': 'verify_resident_worlds.script', 'streets': 'verify_streets.script'}
        body = read(HERE / shared[case]) if case in shared else read(HERE / 'people' / (case + '.script'))
        body = body.replace('__COUNT__', str(count)).replace('__EVENTS__', str(events)).replace('__SAVE__', str(save).lower())
        script = prefix + '\n' + body
        if case in {'complex', 'resume', 'repeat', 'journal'}:
            script = script.replace('"districts"', '"complex-world"')
        path.write_text(script.replace('__FOLDER__', str(output).replace('"', '""')), encoding='utf-8')
        data = dev(name, 'run', path, '--timeout', 900)['result']['Result']
        label = f'{case}-{count}-{events}' if case == 'individual' else case
        write(output / (label + '.json'), {'sha256': digest(world), 'result': data})
        print(case, json.dumps(data, ensure_ascii=False)[:1700], flush=True)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('sample', type=Path)
    cli.add_argument('output', type=Path)
    cli.add_argument('cases', nargs='+')
    cli.add_argument('--name', default='default')
    cli.add_argument('--count', type=int, default=1000000, choices=(1000000, 10000000, 100000000))
    cli.add_argument('--events', type=int, default=1, choices=(1, 5, 20, 50, 100))
    cli.add_argument('--save', action='store_true')
    cli.add_argument('--launch', action='store_true', help='在已准备的副本中临时加入酿酒样例，启动并在完成后停止')
    args = vars(cli.parse_args())
    if not args.pop('launch'):
        run_cases(**args)
    else:
        name = args['name']
        if dev(name, 'status')['running']:
            raise RuntimeError('请使用已停止的游戏副本')
        template = (HERE / 'people' / 'BrewingMastery.test').read_bytes()
        fixture = ROOT / 'Source/Content/BrewingMastery.cs'
        with fixture.open('xb') as output:
            output.write(template)
        try:
            dev(name, 'start')
            run_cases(**args)
        finally:
            try:
                dev(name, 'stop')
            finally:
                if fixture.exists() and fixture.read_bytes() == template:
                    fixture.unlink()
