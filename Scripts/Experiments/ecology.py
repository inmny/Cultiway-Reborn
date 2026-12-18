"""人口月结、生产与自然长跑的独立游戏验证。"""
import argparse
import hashlib
import json
import math
import shutil
import statistics
import tempfile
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


def review(args):
    """保留独立证据，所有加载和手工断路只发生在副本中。"""
    folder = args.output.resolve()
    folder.mkdir(exist_ok=False, parents=True)
    if args.checkpoint:
        shutil.copytree(args.checkpoint, folder / 'world')
    source = read(HERE / 'population_world.script') + '\n' + read(HERE / 'ecology' / (args.review + '.script'))
    if '__LIVE__' in source and not args.checkpoint:
        raise ValueError('需要从实际城镇存档检查，请提供 --checkpoint')
    script = folder / 'review.script'
    script.write_text(source.replace('__FOLDER__', str(folder).replace('"', '""'))
                      .replace('__LIVE__', str(folder / 'world').replace('"', '""')), encoding='utf-8')
    result = dev(args.name, 'run', script, '--timeout', 180)['result']['Result']
    write(folder / 'result.json', result)
    print(result)


def compare(before, after):
    """按两次运行最后一个共同月份比较。月内帧分位数的中位数与整局耗时分别记录。"""
    def samples(path):
        with (path / 'months.jsonl').open(encoding='utf-8') as stream:
            return {row['month']: row for row in map(json.loads, stream)}

    def end(rows, month):
        last = rows[month]
        towns = last['towns']
        window = [row for m, row in rows.items() if m <= month]
        tail = [row for row in window if row['month'] > month - 120]
        excess = [sum(t['active'] for t in row['towns']) * 10 > sum(t['quota'] for t in row['towns']) * 11
                  for row in window]
        result = {key: sum(t[key] for t in towns) for key in (
            'active', 'registered', 'quota', 'housing', 'flour', 'reaped', 'need', 'eaten', 'moved', 'hungry', 'aged')}
        # 城市解体后仍要保留最后一次可观察到的流水。现存城市计数另留给旧报告。
        observed = {town['id']: town for row in window for town in row['towns']}
        totals = {key: sum(t[key] for t in observed.values())
                  for key in ('hungry', 'reaped', 'eaten', 'moved', 'aged')}
        # 使用相同的逐月采样口径比较不同规模的登记人口，撤城前未观测的变动仍可能丢失。
        exposure = sum(t['registered'] for row in window for t in row['towns'])
        complete = all(m in rows for m in range(1, month + 1))
        risk = 1000 * totals['hungry'] / exposure if exposure and complete else None
        largest_two = sorted((t['active'] + t['registered'] for t in towns), reverse=True)[:2]
        initial_towns = {c['id'] for c in window[0]['towns']}
        settled = [t for t in towns if t['id'] not in initial_towns]
        # 保留撤城前最后一次记录。城市编号只在同一局内追踪，不把不同局的同号城市强行配对。
        founded = [t for key, t in observed.items() if key not in initial_towns]
        mills = {t['id'] for row in window for t in row['towns'] if t.get('mills')}
        milling_data = any(t.get('mills') is not None for t in observed.values())
        small = [t for t in towns if t['zones'] <= 9]
        result.update(newTowns=len(founded), survivingNewTowns=sum(t['active'] + t['registered'] > 0 for t in settled),
                      newTownHunger=sum(t['hungry'] for t in founded),
                      newTownMills=sum(t['id'] in mills for t in founded) if milling_data else None,
                      smallTowns=len(small), smallResidents=sum(t['active'] + t['registered'] for t in small),
                      newTownResidents=sum(t['active'] + t['registered'] for t in settled),
                      flourGround=sum(t['milled'] for t in observed.values()),
                      handGround=sum(t.get('hand') or 0 for t in observed.values()) if towns and 'hand' in towns[0] else None,
                      hungryTowns=sum(t['hungry'] > 0 for t in observed.values()),
                      occupiedTowns=sum(t['active'] + t['registered'] > 0 for t in towns))
        result.update(observedTowns=len(observed), lastObserved=totals,
                      registeredMonths=exposure if complete else None, hungerPerThousandMonths=risk,
                      topTwoShare=sum(largest_two) / max(1, last['total']),
                      peakWorld=max(row['world'] for row in window),
                      total=last['total'], towns=len(towns), largest=last['largest'],
                      largestShare=last['largest'] / max(1, last['total']),
                      world=last['world'], sampledMonths=len(window), above110Months=sum(excess),
                      wall=last['wall'], peakRssMiB=max(r['rss'] for r in window) / 2**20,
                      tailP50=statistics.median(r['p50'] for r in tail), tailP95=statistics.median(r['p95'] for r in tail),
                      over=max(0, result['active'] - result['quota']), execution=last.get('execution'))
        # 相同总人口档仍可能对应不同城市数、领土和战争，另记活动人口帮助判断负载。
        bands = {}
        for lower, upper in ((0, 500), (500, 1000), (1000, 2000), (2000, 4000), (4000, 10000)):
            group = [row for row in window if lower <= row['total'] < upper]
            if not group:
                continue
            bands[f'{lower}-{upper}'] = dict(
                months=len(group), towns=statistics.median(len(row['towns']) for row in group),
                active=statistics.median(sum(t['active'] for t in row['towns']) for row in group),
                p50=statistics.median(row['p50'] for row in group),
                p95=statistics.median(row['p95'] for row in group))
        result['populationBands'] = bands
        return result

    control, treatment = (json.loads(read(d / 'input.json')) for d in (before, after))
    headers = [json.loads(read(d / 'start.json')) for d in (before, after)]
    same_world = control['sha256'] == treatment['sha256'] and control['day'] == treatment['day']
    if not same_world or any(headers[0][key] != headers[1][key] for key in (
            'start', 'founders', 'seed', 'originalDay', 'hunger', 'oldAge', 'limit', 'babies', 'enabledBoosts')):
        raise ValueError('输入世界或日历不相同')
    a, b = samples(before), samples(after)
    common = a.keys() & b.keys()
    if not common:
        raise ValueError('两个世界没有共同的采样月份')
    month = max(common)
    if any(not math.isclose(a[m]['currentDay'], b[m]['currentDay']) for m in common):
        raise ValueError('实际运行日历不一致')
    return dict(**control, month=month, before=end(a, month), after=end(b, month))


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
    if args.initial:
        world = args.initial.resolve()
        fingerprint = hashlib.sha256((world / 'map.wbox').read_bytes()).hexdigest()
        write(output / 'input.json', dict(sha256=fingerprint, day=args.day))
        setup = setup.split('World.world.generateNewMap();')[0] + read(HERE / 'ecology/replay.script')
        setup = setup.replace('__INPUT__', str(world).replace('"', '""'))
        setup = setup.replace('__RESTART__', 'true' if args.resume else 'false')
    source = setup + read(HERE / 'ecology/natural.script')
    if args.checkpoint_at_end:
        source = source.replace('return new { reason,', '''var snapshot = Path.Combine(folder, "end");
Directory.CreateDirectory(snapshot);
SaveManager.saveWorldToDirectory(snapshot);
return new { reason,''')
    if args.founders:
        source = setup + '''
map.units.checkContainer();
var save = Path.Combine(folder, "world");
Directory.CreateDirectory(save);
SaveManager.saveWorldToDirectory(save);
return new { seed, template, scenario, founders, settlements, sites=chosen.Select(t=>new{t.x,t.y}).ToArray() };'''
    replacements = dict(TEMPLATE=args.template, SEED=args.seed, SCENARIO=args.people,
                        CONTINUED='true' if args.resume else 'false',
                        OUTPUT=str(output).replace('"', '""'), DAYS=args.day, YEARS=args.years, WALL=args.wall)
    for key, value in replacements.items():
        source = source.replace('__' + key + '__', str(value))
    script = output / 'run.script'
    script.write_text(source, encoding='utf-8')
    result = dev(args.name, 'run', script, '--timeout', args.wall + 180)['result']['Result']
    write(output / 'summary.json', result)
    if not args.founders:
        write(output / 'metrics.json', summarize(output))
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    group = parser.add_mutually_exclusive_group()
    group.add_argument('--compare', nargs=2, type=Path, help='输入两份同档同日历的运行目录')
    group.add_argument('--review', choices=['meal', 'production', 'economy', 'transition', 'restore', 'calendar', 'journey', 'rail', 'sea', 'archive', 'simulation', 'orders'])
    parser.add_argument('--checkpoint', type=Path, help='实机检查所需的城镇存档')
    group.add_argument('--initial', type=Path, help='从玩家放置后保存的世界重放')
    group.add_argument('--founders', action='store_true', help='只创建初始世界')
    group.add_argument('--sample', type=Path)
    group.add_argument('--pressure', type=Path)
    group.add_argument('--summarize', action='store_true')
    parser.add_argument('--name', default='default')
    parser.add_argument('--template', choices=['continent', 'islands', 'boring_plains'], default='continent')
    parser.add_argument('--people', choices=['eastern', 'mixed', 'plains'], default='eastern')
    parser.add_argument('--resume', action='store_true', help='允许从城镇已经形成的观测存档继续运行，沿用其日长')
    parser.add_argument('--checkpoint-at-end', action='store_true', help='在输出目录保存最后一帧的世界')
    parser.add_argument('--day', type=float, default=6)
    parser.add_argument('--years', type=int, default=500)
    parser.add_argument('--seed', type=int, default=82417)
    parser.add_argument('--wall', type=int, default=900)
    args = parser.parse_args()
    if not .1 <= args.day <= 86400 or not 1 <= args.seed < 2147483647 or min(args.years, args.wall) < 1:
        parser.error('日长、随机种子或运行长度无效')
    if args.resume and not args.initial:
        parser.error('续跑需要指定 --initial')
    if args.compare:
        write(args.output, compare(*args.compare))
        raise SystemExit(0)
    if args.review:
        review(args)
        raise SystemExit(0)
    if args.summarize:
        write(args.output / 'metrics.json', summarize(args.output))
        raise SystemExit(0)
    if not args.sample and not args.pressure:
        print(natural(args))
        raise SystemExit(0)
    result = checks(args.sample or args.pressure, args.name, bool(args.pressure))
    write(args.output, result)
    print(result)
