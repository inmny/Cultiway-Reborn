"""人口月结、生产与自然长跑的独立游戏验证。"""
import argparse
import json
import statistics
import tempfile
import shutil
from pathlib import Path
from run import HERE, dev, read, write


def checks(sample, name, pressure=False):
    with tempfile.TemporaryDirectory(prefix='cultiway-life-') as temp:
        folder = Path(temp)
        shutil.copytree(sample, folder / 'world')
        case = 'pressure.script' if pressure else 'checks.script'
        source = read(HERE / 'population_world.script') + '\n' + read(HERE / 'ecology' / case)
        script = folder / 'verify.script'
        script.write_text(source.replace('__FOLDER__', temp.replace('"', '""')) + ('' if pressure else '\nreturn report;\n'), encoding='utf-8')
        return dev(name, 'run', script, '--timeout', 180)['result']['Result']


def summarize(folder):
    """每月只保留统计值与分城原始数据，汇总时按相同的模拟时长比较。"""
    def point(row):
        towns = row['towns']
        totals = {key: sum(t[key] for t in towns) for key in (
            'active', 'registered', 'adults', 'quota', 'born', 'lost', 'fallen', 'aged', 'hungry',
            'plague', 'moved', 'housing', 'jobs', 'fields', 'wards', 'food', 'flour', 'need', 'reaped', 'eaten', 'trained')}
        return dict(month=row['month'], total=row['total'], cities=len(towns), largest=row['largest'],
                    largestShare=row['largest'] / max(1, row['total']),
                    thousandTowns=sum(t['active'] + t['registered'] >= 1000 for t in towns), **totals)

    with (folder / 'months.jsonl').open(encoding='utf-8') as stream:
        rows = [json.loads(line) for line in stream if line.strip()]
    if not rows:
        raise ValueError('没有完成一个月的记录')
    tail = rows[-120:]
    return dict(end=point(rows[-1]), peak=point(max(rows, key=lambda r: r['total'])),
                checkpoints=[point(r) for r in rows if r['month'] in (12, 36, 60) or r['month'] % 300 == 0],
                peakRssMiB=max(r['rss'] for r in rows) / 2**20,
                tailMonths=len(tail), tailMedianMs=statistics.median(r['p50'] for r in tail),
                tailP95Ms=statistics.median(r['p95'] for r in tail))


def natural(args):
    survey = HERE.parent / 'AutonomySurvey/observe.script'
    setup, marker, _ = read(survey).partition('var watch = new NaturalSurvey')
    if not marker or setup.count('map.units.createNewUnit(') != 1:
        raise ValueError('请核对自然调查的创世与放人入口')
    setup = setup.replace('map.units.createNewUnit(species, tiles[i % tiles.Length], pAdultAge:true)',
                          'map.units.spawnNewUnitByPlayer(species, tiles[i % tiles.Length], pMiracleSpawn:true)')
    if 'spawnNewUnitByPlayer' not in setup:
        raise ValueError('未使用玩家放置入口')
    setup = setup.replace('DebugOption.FastCultures,', 'DebugOption.CityUnlimitedHouses, DebugOption.FastCultures,')
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    source = setup + read(HERE / 'ecology/natural.script')
    replacements = dict(TEMPLATE=args.template, SEED=args.seed, SCENARIO=args.people,
                        OUTPUT=str(output).replace('"', '""'), DAYS=args.day, YEARS=args.years, WALL=args.wall)
    for key, value in replacements.items():
        source = source.replace('__' + key + '__', str(value))
    script = output / 'run.script'
    script.write_text(source, encoding='utf-8')
    result = dev(args.name, 'run', script, '--timeout', args.wall + 180)['result']['Result']
    write(output / 'summary.json', result)
    write(output / 'metrics.json', summarize(output))
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    group = parser.add_mutually_exclusive_group()
    group.add_argument('--sample', type=Path)
    group.add_argument('--pressure', type=Path)
    group.add_argument('--summarize', action='store_true')
    parser.add_argument('--name', default='default')
    parser.add_argument('--template', choices=['continent', 'islands', 'boring_plains'], default='continent')
    parser.add_argument('--people', choices=['eastern', 'mixed', 'plains'], default='eastern')
    parser.add_argument('--day', type=float, default=6)
    parser.add_argument('--years', type=int, default=500)
    parser.add_argument('--seed', type=int, default=82417)
    parser.add_argument('--wall', type=int, default=900)
    args = parser.parse_args()
    if not .1 <= args.day <= 86400 or not 1 <= args.seed < 2147483647 or min(args.years,args.wall) < 1:
        parser.error('日长、随机种子或运行长度无效')
    if args.summarize:
        write(args.output / 'metrics.json', summarize(args.output))
        raise SystemExit(0)
    if not args.sample and not args.pressure:
        print(natural(args))
        raise SystemExit(0)
    result = checks(args.sample or args.pressure, args.name, bool(args.pressure))
    write(args.output, result)
    print(result)
