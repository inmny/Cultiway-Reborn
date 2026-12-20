"""只在独立副本中编译、学习和录制演武计划。"""
import csv
import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
TOOLS = ROOT / '.agents/skills/develop/scripts/dev.py'
SCENES = ROOT / 'Scripts/ActorActionTests'
STATE = Path(os.getenv('XDG_STATE_HOME', Path.home() / '.local/state')) / 'cultiway-battle-studio'


def dev(*args):
    command = [sys.executable, str(TOOLS), '--name', 'battle-studio', *map(str, args)]
    result = subprocess.run(command, cwd=ROOT, text=True, capture_output=True,
                            env=dict(os.environ, DOTNET_ROLL_FORWARD='Major'))
    if result.returncode:
        raise RuntimeError((result.stderr or result.stdout)[-1000:])
    response = json.loads(result.stdout)
    if args[0] != 'run':
        return response
    case = response['result']
    if not case['Success']:
        raise RuntimeError(str(case.get('Error') or case.get('Diagnostics'))[:700])
    return case['Result']


def catalog():
    data = json.loads(dev('run', HERE / 'catalog.script'))
    with (ROOT / 'Locales/basic_spells/skill_v4.csv').open(encoding='utf-8-sig') as stream:
        names = dict(csv.reader(stream))
    for ability in data['spells']:
        ability['name'] = names.get(ability.pop('label'), ability['id'])
    return data


def run_battle(config, directory):
    """参数只通过 JSON 文件传给游戏，调试脚本由仓库内固定的三个片段组成。"""
    fixture = ROOT / 'Scripts/WorldSaveTests/Fixtures/world-format-1'
    script = (SCENES / 'actor_action_scene.script').read_text()
    script = script.replace('__OUTPUT__', json.dumps(str(directory))).replace('__WORLD__', json.dumps(str(fixture)))
    script += '\nvar scene = "studio";\n'
    script += (SCENES / 'actor_action_camera.script').read_text()
    script += (SCENES / 'actor_action_company.script').read_text()
    script += (SCENES / 'record_staged_combat.script').read_text()
    (directory / 'plan.json').write_text(json.dumps(config))
    entry = directory / 'battle.script'
    entry.write_text(script)
    result = dev('run', entry, '--timeout', 210)
    if not result['passed']:
        raise ValueError(result['message'])
    return json.loads((directory / 'combat.json').read_text())


def number(value, low, high):
    if type(value) is not int or not low <= value <= high:
        raise ValueError(f'参数需在 {low} 至 {high} 之间')
    return value


def validate(config, data):
    """网络只接受限定的演武配置。交接和施放规则最终由四代编译器检查。"""
    def fields(obj, allowed):
        if type(obj) is not dict or obj.keys() - set(allowed.split()):
            raise ValueError('配置有无法识别的字段')

    def sequence(items, maximum):
        if type(items) is not list or len(items) > maximum:
            raise ValueError(f'超出 {maximum} 项的限制')
        return items

    fields(config, 'version seed opponents distance seconds zoom left right company landscape impact')
    number(config.get('landscape', 0), 0, 9)
    number(config.get('impact', 1), 0, 3)
    company = sequence(config.get('company', []), 5)
    for key in company:
        if key not in ('artifact', 'device', 'companion', 'dharma', 'ally'):
            raise ValueError('参战者类型无效')
    number(config['version'], 1, 1)
    number(config['seed'], 0, 2147483647)
    number(config['seconds'], 5, 30)
    number(config['distance'], 2, 14)
    number(config['zoom'], 5, 15)
    if number(config['opponents'], 1, 100) not in (1, 3, 10, 100):
        raise ValueError('请选择对决、围攻或军阵')
    spells = {entry['id']: entry for entry in data['spells']}
    for side in (config['left'], config['right']):
        fields(side, 'realm cards steps')
        number(side['realm'], 2, 4)
        for step in sequence(side['steps'], 9):
            if not spells[step]['step']:
                raise ValueError('身法必须能实际移动人物')
        if not sequence(side['cards'], 6):
            raise ValueError('双方至少各选一门主术')
        for card in side['cards']:
            fields(card, 'design size locked')
            if type(card.get('locked', False)) is not bool:
                raise ValueError('锁定状态无效')
            design = card['design']
            fields(design, 'Rules Basis Affixes Swarm Stages Cadence Companions Weights MemberTraits')
            number(design['Rules'], 3, 3)
            main = spells[design['Basis']]
            if not main['combat']:
                raise ValueError('主术需要自主战斗入口')
            for affix in sequence(design['Affixes'], 2):
                station = affix.removesuffix('_deep').removesuffix('_release')
                if station in ('device', 'artifact', 'companion', 'dharma') and (side is not config['left'] or station not in company):
                    raise ValueError('施法源需要对应的随行者或器身')
                if affix not in main['traits']:
                    raise ValueError('这门法术不支持所选词条')
            if 'Cadence' in design and len(design['Affixes']) > 1:
                raise ValueError('普通编排只能再加一个词条或施法源')
            if 'Swarm' in design and 'Cadence' in design:
                raise ValueError('变阵与普通编排只能选择一种')
            members = sequence(design.get('Companions', []), 7)
            if 'Companions' in design and (not members or 'Swarm' not in design or not main.get('join') or
                                          len(set(members)) != len(members) or main['id'] in members):
                raise ValueError('同阵成员需要不同的可编队法体')
            if not members and ('MemberTraits' in design or 'Weights' in design):
                raise ValueError('只有同阵成员可以分别指定份额与词条')
            if 'Swarm' in design:
                swarm = design['Swarm']
                fields(swarm, 'From To Window Beat Extent Wave Spacing Shift Path Distribute Returns Bond')
                for key, low, high in [('From', 0, 7), ('To', 0, 7), ('Window', 50, 3600), ('Beat', 50, 600),
                                       ('Extent', 4, 40), ('Wave', 1, 36), ('Spacing', 0, 1000), ('Shift', 240, 2200)]:
                    number(swarm[key], low, high)
                count = 1 + swarm['Window'] // swarm['Beat']
                last = (count - 1) // swarm['Wave'] * swarm['Spacing'] + (main['count'] - 1) * main.get('gap', 0)
                if not main['group'] or count < 2 or count * main['count'] > 36 or last > 6000:
                    raise ValueError('变阵需要 2 至 36 个阵位，放行时间最多 6 秒')
                if type(swarm['Distribute']) is not bool:
                    raise ValueError('分敌选项无效')
                path = sequence(swarm['Path'], 4)
                for leg in path:
                    number(leg, 0, 3)
                if 3 in path[:-1] or path and main['groupMode'] != 'RoutedFlight':
                    raise ValueError('请检查投送方式与折返路径')
                returns = number(swarm.get('Returns', 0), 0, 3)
                bond = number(swarm.get('Bond', 0), 0, 4)
                if members or returns or bond:
                    roster = [main, *(spells[k] for k in members)]
                    if count < len(roster) or not all(m.get('join') for m in roster):
                        raise ValueError('同阵需要足够的阵位和独立投送能力')
                    if (returns or bond) and (3 in path or not any(m.get('guide') for m in roster)):
                        raise ValueError('需要至少一组能改道的法体')
                    weights = sequence(design.get('Weights', [1] * len(roster)), 8)
                    traits = sequence(design.get('MemberTraits', [''] * len(roster)), 8)
                    if len(weights) != len(roster) or len(traits) != len(roster):
                        raise ValueError('每种成员需要对应的份额和词条')
                    for member, weight, trait in zip(roster, weights, traits):
                        number(weight, 1, 96)
                        if trait and trait not in member['formationTraits']:
                            raise ValueError('成员不能使用该词条')
                        for key in design['Affixes']:
                            if (key.startswith('scale_') or key not in main['formationTraits']) and key not in member['traits']:
                                raise ValueError('施法源无法投送该成员')
                    def prepare(member):
                        ring = member['groupMode'] in ('NativeFlight', 'RoutedFlight')
                        source = any(t.endswith('_release') for t in design['Affixes'])
                        return max(member['windup'], 150 + swarm['Shift'], 460 if ring else 0, 640 if source else 0)

                    shares = [0] * len(roster)
                    total = 0
                    for group in range(count):
                        index = min(range(len(roster)), key=lambda i: shares[i] / weights[i])
                        shares[index] += 1
                        entry = roster[index]
                        total += entry['count']
                        tail = max(0, prepare(entry) - prepare(main)) + (entry['count'] - 1) * entry['gap']
                        if total > 96 or group // swarm['Wave'] * swarm['Spacing'] + tail > 6000:
                            raise ValueError('原生多发展开后超过 96 份或 6 秒')
            if 'Cadence' in design and not any(design['Cadence'] == item['value'] for item in main['layout']):
                raise ValueError('请从这门法术现有的编排中选取')
            if number(card['size'], 50, 300) != 100 and not any(design.get(k) for k in ('Swarm', 'Affixes', 'Stages', 'Cadence')):
                raise ValueError('请先为原术选择词条或编排，再调整试验尺寸')
            if {'gather_force', 'gather_force_deep'} <= set(design['Affixes']):
                raise ValueError('聚势只能指定一个等级')
            if 'scale_divide' in design['Affixes'] and 'Swarm' in design and (
                    swarm.get('Returns') or swarm.get('Bond') or 3 in swarm['Path']):
                raise ValueError('分化与归阵不能并用')
            if 'Stages' in design:
                seen = set()
                for stage in sequence(design['Stages'], 3):
                    fields(stage, 'Spell On Limit Delay Repeat Interval Member Gather')
                    scope = number(stage.get('Member', -1), -1, len(members))
                    actors = [main, *(spells[k] for k in members)]
                    if scope >= 0:
                        actors = [actors[scope]]
                    if stage['Spell'] not in spells or not any(stage['On'] in actor['events'] +
                            ['Released', 'Expired', 'Travelled'] for actor in actors):
                        raise ValueError('所选成员无法触发这门后招')
                    number(stage.get('Gather', 0), 0, 96)
                    number(stage['Limit'], 1, 8)
                    number(stage['Delay'], 0, 2000)
                    number(stage.get('Repeat', 1), 1, 4)
                    number(stage.get('Interval', 180), 80, 1500)
                    target = spells[stage['Spell']]
                    event = stage['On']
                    if stage.get('Gather') and (not target.get('gatherTarget') or event not in ('Damage', 'Arrived', 'Ground') or
                            stage['Gather'] < 2 or 'Swarm' not in design or stage['Gather'] > count or
                            stage['Limit'] != 1 or stage.get('Repeat', 1) != 1):
                        raise ValueError('汇聚要求足够的阵位、独立落点和一次响应')
                    key = (event, stage['Spell'], stage['Delay'], scope)
                    if key in seen:
                        raise ValueError('同种后招请设置不同的触发条件或延迟')
                    seen.add(key)
                    if event in ('Released', 'Expired', 'Travelled'):
                        if not target['pointFollow']:
                            raise ValueError('这一阶段需要可在点位发动的后招')
                        if event == 'Travelled' and not any(a['step'] or a['groupMode'] in ('Surface', 'NativeFlight', 'RoutedFlight') for a in actors):
                            raise ValueError('沿途接续需要移动中的法体')
                    elif stage['Spell'] not in data['follow'].get(event, []):
                        raise ValueError('后招与实际结果不符')
                    if target.get('motion') and (len(design['Stages']) > 1 or stage['Limit'] > 1 or stage.get('Repeat', 1) > 1):
                        raise ValueError('需要独占运动的后招只能发动一次')


def export_run(config, result, dest):
    """按游戏时间编码，并从正式事件提取可跳转的实际出手、后招与伤害。"""
    raw = Path(result['video'])
    record = json.loads((raw / 'record.json').read_text())
    times = [t - record['startWorld'] for t in record['frameTimes']]
    if result['scripted'] or not times or times[-1] < .4 or record.get('error'):
        raise RuntimeError('录像缺失或存在非自主出招')
    if result['snapshots'] and result['snapshots'][-1]['t'] > times[-1] + 1:
        raise ValueError('录像时间短于战斗记录，请缩短场次后重录')
    timeline = []
    recipes = result['recipes']
    allies = {result['hero'], result.get('partner')} | {snapshot.get('beast') for snapshot in result['snapshots']}
    allies.difference_update({0, None})
    for action in result['orders']:
        key = action['EntryId']
        if key.startswith('v4.'):
            left = action['actor'] in allies
            slots = result['slots'].get('left' if left else 'right', {})
            slot = slots.get(key, -1)
            timeline.append(dict(t=round(action['t'], 2), left=left, slot=slot,
                                 spell=recipes.get(key, {}).get('design', {}).get('Basis', key), kind='order'))
    for event in record['events']:
        marker = event['Marker'] or ''
        if not marker.startswith(('V4 接续受理 · ', 'V4 Damage · ', 'V4 Released · ', 'V4 Interrupted · ', 'V4 Scale · ',
                                  'V4 Actor · ', 'V4 Blocked · ', 'V4 Intercepted · ', 'V4 Reflected · ',
                                  'V4 Obstacle · ', 'V4 Ground · ', 'V4 Healed · ', 'V4 StatusApplied · ',
                                  'V4 StatusCleared · ', 'V4 Arrived · ')):
            continue
        key = event['Ability']
        spell = recipes.get(key, {}).get('design', {}).get('Basis', key)
        if '接续受理' in marker:
            spell = marker.split(' · ')[-1]
            kind = 'follow'
        else:
            kind = marker.split()[1].lower()
        timeline.append(dict(t=round(event['Time'] - record['startWorld'], 5), left=event['Source'] in allies,
                             spell=spell, kind=kind, amount=event['Strength'], point=event['Point'],
                             target=event['Target'], cast=event['Cast'], member=marker.rsplit(' · ', 1)[-1]))
    if not any(event['left'] and event['kind'] == 'order' for event in timeline):
        raise ValueError('本场主角没有成功发动四代术，试试增加近身术、身法或减小起始距离')
    timeline.sort(key=lambda item: item['t'])
    # 逐帧时钟可能随负载起伏，按最近的世界时刻恢复正常播放速度。
    command = ['ffmpeg', '-loglevel', 'error', '-framerate', '30', '-f', 'image2pipe', '-vcodec', 'png',
               '-i', 'pipe:0', '-vf', 'pad=ceil(iw/2)*2:ceil(ih/2)*2', '-c:v', 'libx264', '-preset', 'fast',
               '-crf', '19', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', str(dest / 'battle.mp4')]
    with subprocess.Popen(command, stdin=subprocess.PIPE) as movie:
        idx = 0
        for frame in range(round(times[-1] * 30)):
            while idx + 1 < len(times) and times[idx + 1] + times[idx] < frame / 15:
                idx += 1
            movie.stdin.write((raw / 'frames' / f'frame_{idx:05d}.png').read_bytes())
        movie.stdin.close()
        if movie.wait():
            raise RuntimeError('视频编码失败')
    start = next((e['t'] for e in timeline if e['kind'] == 'damage'), times[-1] / 3)
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-ss', str(max(0, start - .24)), '-i', str(dest / 'battle.mp4'),
                    '-frames:v', '1', '-vf', 'scale=640:-2', '-q:v', '3', str(dest / 'cover.jpg')], check=True)
    info = dict(config=config, environment=result.get('environment'), timeline=timeline, alive=result['alive'], duration=round(times[-1], 2))
    frames = sorted(result.get('frames', ()))
    if frames:
        stages = result.get('measured', {})
        info['performance'] = dict(
            frames=len(frames), p95=round(frames[math.ceil(len(frames)*.95)-1], 2),
            slow=sum(ms > 1000/30 for ms in frames), collections=result['collections'],
            stages={name: round(total/len(frames), 3) for name, total in stages.items()},
            counts=result.get('counts', {}),
            views=result.get('views', []),
            frontStride=result.get('frontStride', 1),
            fronts=sorted(result.get('fronts', []), key=lambda item: item['t']),
            pathStride=result.get('pathStride', 1),
            paths=sorted(result.get('paths', []), key=lambda item: item['t']),
            touches=sorted(result.get('traces', []), key=lambda item: item['t']),
            contacts=[dict(t=round(f['t'], 3), x=round(f['x'], 2), y=round(f['y'], 2),
                           z=round(f['Height'], 2), loss=f['HealthLost'])
                      for f in sorted(result['facts'], key=lambda item: item['t']) if f['HealthLost'] > 0],
        )
    (dest / 'info.json').write_text(json.dumps(info, separators=(',', ':')))


def record(config, data, progress):
    validate(config, data)
    progress('实机交锋中')
    history = STATE / 'history'
    history.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='battle-', dir=STATE) as folder:
        work = Path(folder)
        result = run_battle(config, work)
        progress('正在整理录像和出招记录')
        release = work / 'release'
        release.mkdir()
        export_run(config, result, release)
        key = str(time.time_ns())
        release.rename(history / key)
    for path in sorted(history.iterdir(), reverse=True)[24:]:
        if path.name.isdigit() and (path / 'info.json').is_file():
            shutil.rmtree(path)
    return key
