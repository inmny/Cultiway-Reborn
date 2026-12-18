"""用独立游戏验收人物档案。测试组件只在这次启动和冷启动回读时参与编译。"""
import argparse
import json
import shutil
import tempfile
from pathlib import Path

from run import HERE, ROOT, dev, digest, read


def verify(sample, name, stress):
    info = json.loads(read(sample / 'sample.json'))
    if info.get('origin') != 'prepared' or digest(sample) != info.get('sha256'):
        raise ValueError('请提供未修改的村庄实验原档')
    if dev(name, 'status')['running']:
        raise RuntimeError('请使用已 setup 且已停止的独立游戏')
    files = HERE / 'people'
    fixture = ROOT / 'Source/Content/BrewingMastery.cs'
    result = {'sha256': info['sha256']}
    with tempfile.TemporaryDirectory(prefix='people-') as temp:
        path = Path(temp)
        shutil.copytree(sample, path / 'world')
        prefix = 'using Friflo.Engine.ECS;\n' + read(HERE / 'population_world.script')

        def check(case):
            script = path / 'case.script'
            code = prefix + '\n' + read(files / (case + '.script'))
            script.write_text(code.replace('__FOLDER__', str(path).replace('"', '""')), encoding='utf-8')
            result[case] = dev(name, 'run', script, '--timeout', 360)['result']['Result']

        template = (files / 'BrewingMastery.test').read_bytes()
        with fixture.open('xb') as target:
            target.write(template)
        try:
            dev(name, 'start')
            check('qualitytest')
            check('owner')
            dev(name, 'stop')
            dev(name, 'start')
            check('restore')
            for case in ('metrics', 'high', 'check_edge', 'check_map', 'names'):
                check(case)
            if stress:
                check('year')
                check('frames')
        finally:
            try:
                dev(name, 'stop')
            finally:
                if fixture.exists() and fixture.read_bytes() == template:
                    fixture.unlink()
    return result


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('sample', type=Path)
    cli.add_argument('--name', default='default')
    cli.add_argument('--stress', action='store_true')
    args = cli.parse_args()
    print(json.dumps(verify(args.sample, args.name, args.stress), ensure_ascii=False, indent=2))
