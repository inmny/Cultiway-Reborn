#!/usr/bin/env python3
"""5.05 B2—B12：原已学飞剑、普通轨迹与实际逐发支付。"""
import argparse
import json
import os
import tempfile
from pathlib import Path

from common import PROJECT, version_stamp, write_json


def main():
    """完整输入和实际结果留在同一批目录；失败保留原进程及现场。"""
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument('--snap', action='store_true', help='验证B12间隔转移、空隙无伤及折线闪击来源')
    modes.add_argument('--ground', action='store_true', help='验证B11沿地追踪、水平速度与地面爬行来源')
    modes.add_argument('--descent', action='store_true', help='验证B10下落、雨落与真实触地结束')
    modes.add_argument('--arc', action='store_true', help='验证B9有限正弦弧线与原目标弧线来源')
    modes.add_argument('--boomerang', action='store_true', help='验证B8飞行起点距离与回旋来源')
    modes.add_argument('--orbit', action='store_true', help='验证B7移动追逐点与环绕来源')
    modes.add_argument('--vortex', action='store_true', help='验证B6独立周期叠加与慢涡旋来源')
    modes.add_argument('--spiral', action='store_true', help='验证B5周期方向衰减与螺旋来源')
    modes.add_argument('--steering', action='store_true', help='验证B4目标方向曲线与漂移来源')
    modes.add_argument('--periodic', action='store_true', help='验证B3波形、折线和路程曲线')
    args = parser.parse_args()
    install = PROJECT / 'artifacts/skill_rebuild/performance-baseline/cultiway'
    os.environ['CULTIWAY_BASELINE_ROOT'] = str(install)
    os.environ['CULTIWAY_BASELINE_GAME'] = str(install / 'game/worldbox')
    import baseline_scenarios as baseline
    connected = baseline.connect(True, validate_runtime=False)
    if os.environ.get('CULTIWAY_DEV_ACTIVE'):
        folder = Path(tempfile.mkdtemp(prefix='flying-sword-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    else:
        started = json.loads((baseline.ROOT / 'process.json').read_text())['started']
        if any(p.stat().st_mtime > started for p in (PROJECT / 'Source').rglob('*.cs')):
            raise RuntimeError('当前独立游戏未加载本轮代码，请先正常退出再验证')
        folder = PROJECT / 'artifacts/skill_rebuild/trajectories' / ('snap-flight' if args.snap else 'ground-flight' if args.ground else 'descent-flight' if args.descent else 'arc-flight' if args.arc else 'boomerang-flight' if args.boomerang else 'orbit-flight' if args.orbit else 'vortex-flight' if args.vortex else 'spiral-flight' if args.spiral else 'steering-flight' if args.steering else 'periodic-flight' if args.periodic else 'flying-sword')
    folder.mkdir(parents=True, exist_ok=True)
    helpers = Path(__file__).with_name('verify_body_footwork.script').read_text().split('var bindingType =', 1)[0]
    helpers = helpers.replace('Path.Combine(root, "artifacts/skill_rebuild/body-footwork")', json.dumps(str(folder)))
    world = PROJECT / 'Scripts/WorldSaveTests/Fixtures/world-format-1'
    helpers = helpers.replace('Path.Combine(root, "Scripts/WorldSaveTests/Fixtures/world-format-1")', json.dumps(str(world)))
    helpers = helpers.replace('var hold = Cultiway.Core.Libraries.StatusEffectAsset.StartBuild',
                              'var hold = Cultiway.ModClass.L.StatusEffectLibrary.get("Cultiway.Verify.SourceLoss.Hold") ?? '
                              'Cultiway.Core.Libraries.StatusEffectAsset.StartBuild')
    helpers = helpers.replace('if (contact.AbilityId.StartsWith("test.body-footwork.")) contacts.Add(contact);', 'contacts.Add(contact);')
    helpers = helpers.replace('if (fact.AbilityId.StartsWith("test.body-footwork."))\n        ', '')
    script = folder / 'input.script'
    body = Path(__file__).with_suffix('.script').read_text()
    body = body.replace('// PERIODIC_NUMERIC', Path(__file__).with_name('verify_periodic_path.script').read_text() if args.periodic else '')
    body = body.replace('// PERIODIC_EDITOR', Path(__file__).with_name('verify_periodic_path_editor.script').read_text() if args.periodic else '')
    for phase in ('NUMERIC', 'LIVE', 'EDITOR'):
        body = body.replace('// SNAP_' + phase, Path(__file__).with_name('verify_flight_snap' + ('' if phase == 'NUMERIC' else '_' + phase.lower()) + '.script').read_text() if args.snap else '')
    body = body.replace('// GROUND_NUMERIC', Path(__file__).with_name('verify_flight_ground.script').read_text() if args.ground else '')
    body = body.replace('// GROUND_LIVE', Path(__file__).with_name('verify_flight_ground_live.script').read_text() if args.ground else '')
    body = body.replace('// GROUND_EDITOR', Path(__file__).with_name('verify_flight_ground_editor.script').read_text() if args.ground else '')
    body = body.replace('// DESCENT_NUMERIC', Path(__file__).with_name('verify_flight_descent.script').read_text() if args.descent else '')
    body = body.replace('// DESCENT_LIVE', Path(__file__).with_name('verify_flight_descent_live.script').read_text() if args.descent else '')
    body = body.replace('// DESCENT_EDITOR', Path(__file__).with_name('verify_flight_descent_editor.script').read_text() if args.descent else '')
    body = body.replace('// ARC_NUMERIC', Path(__file__).with_name('verify_flight_arc.script').read_text() if args.arc else '')
    body = body.replace('// ARC_EDITOR', Path(__file__).with_name('verify_flight_arc_editor.script').read_text() if args.arc else '')
    body = body.replace('// ARC_LIVE', Path(__file__).with_name('verify_flight_arc_live.script').read_text() if args.arc else '')
    body = body.replace('// BOOMERANG_NUMERIC', Path(__file__).with_name('verify_flight_boomerang.script').read_text() if args.boomerang else '')
    body = body.replace('// BOOMERANG_EDITOR', Path(__file__).with_name('verify_flight_boomerang_editor.script').read_text() if args.boomerang else '')
    body = body.replace('// BOOMERANG_LIVE', Path(__file__).with_name('verify_flight_boomerang_live.script').read_text() if args.boomerang else '')
    body = body.replace('// ORBIT_NUMERIC', Path(__file__).with_name('verify_flight_orbit.script').read_text() if args.orbit else '')
    body = body.replace('// ORBIT_EDITOR', Path(__file__).with_name('verify_flight_orbit_editor.script').read_text() if args.orbit else '')
    body = body.replace('// VORTEX_NUMERIC', Path(__file__).with_name('verify_flight_vortex.script').read_text() if args.vortex else '')
    body = body.replace('// VORTEX_EDITOR', Path(__file__).with_name('verify_flight_vortex_editor.script').read_text() if args.vortex else '')
    body = body.replace('// SPIRAL_NUMERIC', Path(__file__).with_name('verify_flight_spiral.script').read_text() if args.spiral else '')
    body = body.replace('// SPIRAL_EDITOR', Path(__file__).with_name('verify_flight_spiral_editor.script').read_text() if args.spiral else '')
    body = body.replace('// STEERING_NUMERIC', Path(__file__).with_name('verify_flight_steering.script').read_text() if args.steering else '')
    body = body.replace('// STEERING_EDITOR', Path(__file__).with_name('verify_flight_steering_editor.script').read_text() if args.steering else '')
    script.write_text('using Cultiway.UI;\nusing Cultiway.UI.Prefab;\nusing UnityEngine.UI;\nusing Cultiway.Core.Skills.Shared;\nusing Cultiway.Core.Skills.Shared.Components;\nusing Cultiway.Core.Skills.Shared.Utils;\nusing Cultiway.Core.Skills.Shared.Modifiers;\nusing Cultiway.Core.Skills.Shared.Settings;\nusing Cultiway.Core.Skills.Shared.Blueprints;\nusing Cultiway.Content.Components.Skill;\nusing Cultiway.Core.EventSystem.Events;\nusing Friflo.Engine.ECS;\n' + helpers + '\nbool snapMode = ' + str(args.snap).lower() + ';\nbool groundMode = ' + str(args.ground).lower() + ';\nbool descentMode = ' + str(args.descent).lower() + ';\nbool arcMode = ' + str(args.arc).lower() + ';\nbool boomerangMode = ' + str(args.boomerang).lower() + ';\nbool orbitMode = ' + str(args.orbit).lower() + ';\nbool periodicMode = ' + str(args.periodic).lower() + ';\nbool vortexMode = ' + str(args.vortex).lower() + ';\nbool spiralMode = ' + str(args.spiral).lower() + ';\nbool steeringMode = ' + str(args.steering).lower() + ';\n' + body)
    write_json(folder / 'metadata.json', dict(version=version_stamp()[0], connection=connected))
    write_json(folder / 'result.json', dict(passed=False, status='running'))
    try:
        result = baseline.call('run', str(script), '180000')
    except RuntimeError as error:
        (folder / 'error.json').write_text(str(error))
        raise RuntimeError('原飞剑验证未完成，保留现场：' + str(folder / 'error.json')) from None
    write_json(folder / 'result.json', result)
    (folder / 'error.json').unlink(missing_ok=True)
    if not result.get('passed'):
        raise RuntimeError('原飞剑未通过，请查看 ' + str(folder / 'checks.json'))
    print(json.dumps(result, ensure_ascii=False))


if __name__ == '__main__':
    main()
