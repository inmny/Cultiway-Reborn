"""在已启动的独立游戏运行导航验收。不同版本可读取同一份起始存档。"""

import argparse
from pathlib import Path
import run
from run import HERE, ROOT, dev, digest, read, write


SCENES = ('urban-1', 'urban-2', 'worlds', 'routes', 'people', 'rail', 'battle', 'train',
          'transfer', 'ownership', 'search', 'turn', 'barrier', 'reveal', 'water', 'terrain', 'exposure', 'settlement',
          'districts', 'exploration')
FIXTURES = ROOT / 'Scripts/WorldSaveTests/Fixtures'


def source_for(scene):
    """复用现有实验的地图装载、原版批次、铁路读档和碰撞断言。"""
    if scene == 'civic':
        imports = ('using UnityEngine; using UnityEngine.UI; using UnityEngine.EventSystems; '
                   'using Cultiway.Content.UI.VillageDuties; using Cultiway.Content.KingdomPolicies; '
                   'using Cultiway.Content.VillageMilitary;\n')
        return imports + read(HERE / 'population_world.script') + '\n' + read(HERE / 'navigation/civic.script')
    if scene == 'train':
        script = read(ROOT / 'Scripts/WorldSaveTests/runtime/verify_transport_world_save.script')
        return script.replace('__FIXTURE__', str(FIXTURES / 'train-format-1'))
    if scene.startswith('urban-'):
        script = read(HERE / 'performance/cities.script')
        script = script.replace('__CASE__', 'active').replace('0,800,2800,5600,10600', '10600')
        script = script.replace('seed.Next(8,248)', 'seed.Next(8,120)').replace('?128:', '?64:')
    elif scene in ('terrain', 'exposure'):
        script = read(HERE / 'navigation/terrain_setup.script') + read(HERE / 'navigation' / f'{scene}.script')
    elif scene == 'turn':
        script = read(HERE / 'performance/verify_execution.script')
    elif scene == 'rail':
        # 使用铁路实验的实际铺轨、座位和断轨。双城输入没有原实验要求的货仓。
        rail = read(HERE / 'ecology/rail.script')
        script = rail[:rail.index('    // 真实车辆')] + rail[rail.index('    track[track.Count/2]'):]
        script = script.replace('partial,loaded,broken', 'partial,broken')
    elif scene in ('reveal', 'people'):
        script = read(HERE / 'navigation/people.script')
        if scene == 'reveal':
            script += read(HERE / 'navigation/reveal.script')
        else:
            journey = read(HERE / 'ecology/journey.script')
            journey = journey[journey.index('var map = World.world;'):]
            script += journey.replace('return new{from,to',
                'return new{total,commute,journeys=walks.Length,departures,work=work.Count,returned=returned.Count,from,to')
    else:
        script = read(HERE / 'navigation' / f'{scene}.script')
    return read(HERE / 'population_world.script') + '\n' + script


def verify(scene, value):
    """移动失败和诊断一并落盘，不能把脚本正常返回当作到达。"""
    if isinstance(value, dict) and ('error' in value or value.get('passed') is False):
        return False
    if scene in ('professions', 'students'):
        return value.get('ok') is True
    if scene == 'terrain':
        if len(value) != 27 or any(not row['reached'] for row in value):
            return False
        for row in value:
            if row['scene'] == 'flight':
                if not row['airborne']:
                    return False
                continue
            mortal = row['stage'] < 0
            expected = 1 if row['scene'] == 'foot' else 2
            if mortal and row['scene'] in ('short', 'long'):
                expected = 0
            if row['visited'] != expected or row['airborne']:
                return False
            if (row['mountainLoss'], row['peakLoss']) != ((1, 2) if mortal else (0, 0)):
                return False
            if abs(row['mountain']/row['plain']-.45) > .001 or abs(row['peak']/row['plain']-.35) > .001:
                return False
        return True
    if scene == 'exposure':
        if not value['lethalBlocked'] or not value['immuneAllowed']:
            return False
        samples = value['exposures']
        if len(samples) != 6 or any(
                row['plan'] != row['actual'] or row['splitLoss'] != row['actual'] or
                abs(row['seconds'] - row['ticks'] * .05) > .051 for row in samples):
            return False
        if any(row['actual'] != (15 if row['stage'] < 0 else 0) for row in samples):
            return False
        choices = {row['label']: row for row in value['choices']}
        if len(choices) != 8 or any(not row['reached'] or not row['same'] or not row['ok']
                                    for row in choices.values()):
            return False
        return (all(choices[key]['visited'] == 0 for key in ('normal', 'weak', 'hurt'))
                and all(choices[key]['visited'] == 2 for key in ('urgent', 'strong', 'safe'))
                and choices['sand']['seconds'] > choices['adapt']['seconds']
                and choices['sand']['walked'] > choices['adapt']['walked'])
    if scene == 'water':
        if [row['length'] for row in value] != [7, 25, 45, 65, 91, 105]:
            return False
        for row in value:
            if not row['crossed'] or len(row['checks']) != 6:
                return False
            if any(not check['same'] or check['kind'] != 'Shared' for check in row['checks']):
                return False
            trials = {item['attempt']: item for item in row['trials']}
            if any(not item['arrived'] or item['wet'] != item['swim'] for item in trials.values()):
                return False
            if any(trials[a]['path'] != trials[b]['path'] for a, b in
                   [(1, 8), (1, 10), (1, 13), (11, 14), (12, 15)]):
                return False
            if trials[11]['wet'] or trials[12]['wet'] != 3:
                return False
            if trials[1]['wet'] != (0 if row['length'] == 7 else 3):
                return False
            if any(t['completed'] != t['count'] or (t['count'] == 64 and t['shared'] != 64)
                   for t in row['timings']):
                return False
        return True
    if scene == 'routes':
        if len(value) != 11 or any('error' in row or row['completed'] != row['count']
                                   or row['invalid'] or row['flames'] for row in value):
            return False
        routes = {row['label']: row for row in value}
        return (routes['fly']['flying'] > 0 and routes['sword']['flying'] > 0
                and routes['swim']['swimming'] > 0 and routes['jump']['arrival95'] <= 2)
    if scene == 'worlds':
        return all(value['arrived']) and not value['invalid']
    if scene == 'transfer':
        return value['free'] and value['planned'] and value['arrived']
    if scene == 'barrier':
        return value['blocked'] and value['clearance'] >= 2 and value['arrived']
    if scene == 'search':
        return (value['closed'] == 'Unreachable' and value['limited'] == 'SearchLimitExceeded'
                and len(value['results']) == 8
                and all(item['door'] and item['ReachedTarget'] for item in value['results']))
    if scene == 'battle':
        return value['near'] > 0 and value['hurt'] > 0 and value['seconds'] >= 15
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    parser.add_argument('--source', type=Path, help='复用已有双城档，省略时只生成一次')
    parser.add_argument('--name', default='default')
    parser.add_argument('--cases', nargs='+', choices=SCENES + ('civic', 'professions', 'students'), default=SCENES)
    parser.add_argument('--baseline', action='store_true', help='保留旧版未达结果用于对照')
    parser.add_argument('--game-root', type=Path, help='使用指定工作树已启动的独立游戏，实验脚本仍来自本目录')
    args = parser.parse_args()
    if args.game_root:
        run.ROOT = args.game_root.resolve()
        run.DEV = run.ROOT / '.agents/skills/develop/scripts/dev.py'
        if not run.DEV.is_file():
            parser.error('指定工作树没有独立游戏工具')
    folder = args.output.resolve()
    folder.mkdir(exist_ok=True, parents=True)
    source = args.source.resolve() if args.source else folder / 'world'
    cases = list(args.cases)
    if args.baseline:
        cases = [scene for scene in cases if scene not in ('ownership', 'search', 'exposure')]
    if not args.source and not (source / 'map.wbox').exists():
        cases.insert(0, 'prepare')
    failures = []
    for scene in cases:
        script = folder / (scene + '.script')
        code = source_for(scene).replace('__FOLDER__', str(folder)).replace('__FIX__', str(FIXTURES))
        script.write_text(code.replace('__SOURCE__', str(source)).replace('__LIVE__', str(source)), encoding='utf-8')
        value = dev(args.name, 'run', script, '--timeout', 400)['result']['Result']
        if scene.startswith('urban-'):
            (folder / 'raw.json').replace(folder / f'{scene}.json')
        else:
            write(folder / f'{scene}.json', value)
        passed = verify(scene, value)
        print(scene, '通过' if passed else '需检查', flush=True)
        if not passed:
            failures.append(scene)
    write(folder / 'navigation.json', dict(source=digest(source), cases=cases, failures=failures))
    if failures and not args.baseline:
        raise SystemExit('未通过 ' + ', '.join(failures))


if __name__ == '__main__':
    main()
