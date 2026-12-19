"""在已启动的独立游戏中逐场跑分。逐帧记录由游戏直接写入，绕开调试通道的数组长度限制。"""
import argparse
import json
import math
from pathlib import Path
from run import HERE, ROOT, dev, digest, read, write

ACTIONS = ROOT / 'Scripts/ActorActionTests'
SCENES = ('crowd', 'crowd-mixed', 'staged-core', 'staged-duel', 'staged-peers', 'staged-hundred',
          'unarmed', 'single', 'staged-century', 'town', 'mass', 'diffusion')


def combat(scene, folder):
    source = read(ACTIONS/'actor_action_scene.script').replace('__OUTPUT__', json.dumps(str(folder)))
    fixture = ROOT/'Scripts/WorldSaveTests/Fixtures/world-format-1'
    source = source.replace('__WORLD__', json.dumps(str(fixture)))
    stage = 'staged-century' if scene in ('single', 'unarmed') else scene
    source += '\nvar scene = ' + json.dumps(stage) + ';\n' + read(HERE/'performance/battle.script')
    if scene.startswith('crowd'):
        code = read(ACTIONS/'measure_actor_battle.script')
        code = code.replace('beginAllocation();', 'StartMeasure();').replace('stopAllocation();', 'EndMeasure();')
        code = code.replace('monoAllocated();', '0L;').replace('await Game.NextFrame();', 'await Game.NextFrame(); SampleFrame(-1);')
        return source + code
    camera = read(ACTIONS/'actor_action_camera.script')
    source += camera[:camera.index('var startRecording')] + '''
var startRecording = new Func<string,float,string>((title, seconds) => folder);
Task Finish() => Task.CompletedTask;
''' + camera[camera.index('async Task Settle'):]
    code = read(ACTIONS/'actor_action_company.script') + read(ACTIONS/'record_staged_combat.script')
    if scene == 'single':
        code = code.replace('EquipBlade(hero, scene == "staged-century")', 'EquipBlade(hero, false)')
    if scene == 'unarmed':
        code = code.replace('new[] { "artifact", "device", "companion" }','new[] { "device", "companion" }')
    code = code.replace('while (last - begin < stopAt)', 'StartMeasure();\n    while (last - begin < stopAt)')
    line = 'alive = foes.Count(a => a.isAlive() && ids.Contains(a.id));'
    code = code.replace(line, line + '\n        SampleFrame(hero.isAlive() ? alive : -1);')
    code = code.replace('CombatWorldService.RelayStarted -= Relay;', 'EndMeasure();\n    CombatWorldService.RelayStarted -= Relay;')
    return source + code


def summarize(row):
    frames = row.pop('framesMs')
    if len(frames) < 10 or row['frameCount'] != len(frames):
        raise ValueError('缺帧，检查运行记录')
    def stats(values):
        data = sorted(values)
        return dict(frames=len(data), fps=1000*len(data)/sum(data), wall=sum(data)/1000,
                    p50=data[math.ceil(len(data)*.5)-1], p95=data[math.ceil(len(data)*.95)-1],
                    p99=data[math.ceil(len(data)*.99)-1], worst=max(data), slow=sum(ms>1000/30 for ms in data))
    row.update(stats(frames))
    dense = [ms for ms, alive in zip(frames,row.pop('enemies', [])) if alive >= 50]
    if dense:
        row['dense'] = stats(dense)
    row['rate'] = row['elapsed']/row['wall']
    return row


def measure(folder, name, scene, world):
    folder.mkdir(parents=True)
    script = folder/'run.script'
    if scene in ('town', 'mass'):
        if not world or not (world/'map.wbox').is_file():
            raise ValueError('需要通过 --world 指定至少两座城市的输入存档')
        code = read(HERE/'population_world.script').replace('__FOLDER__',str(folder))
        code += read(HERE/'performance/cities.script').replace('__SOURCE__',str(world)).replace('__CASE__',scene).replace('__FOLDER__',str(folder))
        write(folder/'input.json',dict(hash=digest(world)))
    elif scene == 'diffusion':
        code = read(HERE/'benchmark_diffusion.script')
    else:
        code = combat(scene,folder)
    script.write_text(code,encoding='utf-8')
    result = dev(name,'run',script,'--timeout',300)['result']['Result']
    if scene == 'diffusion':
        write(folder/'summary.json',result)
        return
    rows = json.loads(read(folder/'raw.json'))
    for row in rows:
        summarize(row)
        print(scene,row.get('label',''),round(row['fps'],1),round(row['p95'],2),round(row['rate'],2), flush=True)
    if (folder/'combat.json').exists():
        data = json.loads(read(folder/'combat.json'))
        rows[0].update(damage=sum(f['HealthLost']>0 for f in data['facts']), orders=len(data['orders']),
                       array=any('SplittingSwordArray' in o['EntryId'] for o in data['orders'] if o['EntryId']))
    if isinstance(result,dict):
        for key in ('starts','hits','own','alive','passed','scripted'):
            if key in result:
                rows[0][key]=result[key]
        if not result.get('passed',True):
            raise RuntimeError('场景未完成')
    write(folder/'summary.json',rows)


if __name__ == '__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('output',type=Path)
    cli.add_argument('scenes',nargs='+',choices=SCENES)
    cli.add_argument('--world',type=Path)
    cli.add_argument('--name',default='default')
    args=cli.parse_args()
    for index,scene in enumerate(args.scenes):
        measure(args.output.resolve()/f'{index:02d}-{scene}',args.name,scene,args.world.resolve() if args.world else None)
