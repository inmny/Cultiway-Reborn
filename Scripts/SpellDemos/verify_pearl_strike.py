#!/usr/bin/env python3
"""用正式炼制的原件逐轮复验五行连珠。"""
import argparse
import json
import os
from pathlib import Path
import tempfile

from common import PROJECT, write_json
from verify_weapon_flight_archive import FIXTURE, IMPORTS, SCRIPTS, world_helpers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--skip-views', action='store_true', help='只核对实机结果，不录制镜头')
    parser.add_argument('--natural', action='store_true', help='从人物自然交战启动原法珠')
    parser.add_argument('--case', choices=('open', 'wall', 'recall', 'late-follow'), default='open')
    args = parser.parse_args()
    if args.natural and args.case != 'open':
        parser.error('自主出招使用开阔场地')
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        parser.error('请通过独立游戏的 dev.py exec 运行')

    import baseline_scenarios as baseline

    baseline.connect(False, validate_runtime=False)
    output = Path(tempfile.mkdtemp(prefix='pearl-strike-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    program = output / 'input.script'
    program.write_text(IMPORTS + world_helpers(output, PROJECT / FIXTURE)
                       + (SCRIPTS / 'weapon_flight_scene.script').read_text()
                       + (SCRIPTS / 'verify_artifact_views.script').read_text()
                       + (SCRIPTS / 'artifact_pearl_projectiles.script').read_text()
                       + f'const string scenario = {json.dumps(args.case)};\n'
                       + f'const bool shots = {str(not args.skip_views).lower()};\n'
                       + f'const bool natural = {str(args.natural).lower()};\n'
                       + Path(__file__).with_suffix('.script').read_text())
    try:
        result = baseline.call('run', str(program), '170000')
    except RuntimeError as error:
        write_json(output / 'result.json', dict(passed=False, error=str(error)))
        raise RuntimeError(f'五行连珠复验记录位于 {output}') from error
    write_json(output / 'result.json', result)
    if not result['passed']:
        raise SystemExit(f'五行连珠复验未通过，见 {output}')
    print(json.dumps(dict(output=str(output), result=result), ensure_ascii=False))


if __name__ == '__main__':
    main()
