"""在已启动的开发副本中用同一对村庄复查村务和人口。"""
import argparse
from pathlib import Path

from run import HERE, dev, read, write


POTIONS = ('circles', 'century', 'conclave', 'communion', 'parish', 'aspects', 'seals', 'glory', 'density', 'visitors', 'grimoire', 'witness', 'court', 'resonance', 'reading', 'revisit', 'shipping', 'ports', 'birthright', 'search', 'custody', 'brewing', 'pantheon', 'relics', 'passage', 'orders', 'suspension', 'local', 'succession', 'flight', 'recovery', 'crowd')
SHARED = ('resident_worlds', 'resident_index', 'districts')
CASES = ('prepare', 'inventory', 'state', 'roads', 'boundaries', 'hives', 'interface',
         'lineage', 'admission', 'reopen', 'relief', 'callbacks', *POTIONS, *SHARED, 'population')


def run_case(folder, case, name):
    world = folder / 'world' / 'map.wbox'
    if case == 'prepare' and world.exists():
        raise ValueError('已有试场，请使用新目录或省略 prepare')
    if case != 'prepare' and not world.exists():
        raise ValueError('请先运行 prepare 生成双村试场')
    if case in ('population', 'crowd', 'density') and not (folder / 'districts' / 'map.wbox').exists():
        raise ValueError('请先运行 districts 生成一亿人口存档')

    if case == 'reopen' and not all((folder / f'{key}.json').is_file() for key in ('lineage', 'admission')):
        raise ValueError('请先运行 lineage 和 admission，在重启开发副本后读回')

    if case == 'revisit' and not (folder / 'resonance.json').is_file():
        raise ValueError('请先运行 resonance，保存蛇毒状态后重启')
    if case in ('court', 'grimoire', 'revisit') and not any(folder.glob('pantheon-*/map.wbox')):
        raise ValueError('请先运行 pantheon 生成六途径完整名册')
    if case in ('glory', 'seals') and not any(folder.glob('aspects-*/map.wbox')):
        raise ValueError('请先运行 aspects 生成同机位登神存档')
    if case == 'communion' and (not (folder / 'conclave.json').is_file() or not any(folder.glob('congregation-*/map.wbox'))):
        raise ValueError('请先运行 conclave 并重启开发副本')
    if case == 'brewing' and not any(folder.glob('apiary-*/map.wbox')):
        raise ValueError('请先运行 hives，使用蜂农实际交货的存档')
    if case == 'custody' and not all((folder / f'{key}.json').is_file() for key in ('shipping', 'birthright', 'search')):
        raise ValueError('请先运行 shipping、birthright、search，重启后再读回')
    if case == 'recovery' and not all(any(folder.glob(key + '-*/map.wbox')) for key in ('pantheon', 'local', 'healer')):
        raise ValueError('请先运行 pantheon、local、brewing，重启后再读回')
    local = HERE / 'settlement'
    prefix = 'using Friflo.Engine.ECS;\nusing Cultiway.Content.Autonomy;\n'
    if case in SHARED:
        body = read(HERE / f'verify_{case}.script')
    else:
        prefix += read(local / 'using.inc')
        body = read(local / 'common.inc')
        if case in POTIONS:
            prefix += read(local / 'potions.using')
            body += read(local / 'potions.inc')
        body += read(local / f'{case}.inc')
    source = prefix + read(HERE / 'population_world.script') + '\n'
    source += 'try {\n' + body + '\n} catch(Exception issue) { Config.paused=true; return new {error=issue.ToString()}; }\n'
    script = folder / f'{case}.script'
    script.write_text(source.replace('__FOLDER__', str(folder).replace('"', '""')), encoding='utf-8')
    result = folder / f'{case}.json'
    result.unlink(missing_ok=True)
    data = dev(name, 'run', script, '--timeout', 480)['result']['Result']
    if isinstance(data, dict) and data.get('error'):
        raise RuntimeError(data['error'])
    write(result, data)
    print(case, result, flush=True)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('output', type=Path)
    cli.add_argument('cases', choices=CASES, nargs='+')
    cli.add_argument('--name', default='default')
    args = cli.parse_args()
    folder = args.output.resolve()
    folder.mkdir(exist_ok=True, parents=True)
    for case in args.cases:
        run_case(folder, case, args.name)
