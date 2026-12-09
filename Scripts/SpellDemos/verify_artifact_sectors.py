#!/usr/bin/env python3
"""录制法扇和葫芦，核对器缘、遮挡、真实结果和后招。"""
import argparse
import json
import os
from pathlib import Path
import tempfile

from common import PROJECT
from verify_weapon_flight_archive import FIXTURE, IMPORTS, SCRIPTS, world_helpers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--section', default='all', help='逗号分开的场景名，默认录制全部')
    args = parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        parser.error('请通过独立游戏的 dev.py exec 运行')
    import baseline_scenarios as baseline

    baseline.connect(False, validate_runtime=False)
    output = Path(tempfile.mkdtemp(prefix='artifact-sectors-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    program = output / 'input.script'
    fixture = world_helpers(output, PROJECT / FIXTURE)
    before_fire = fixture.split("async Task Fire", 1)[0]
    ready = "void Ready(" + fixture.split("void Ready(", 1)[1]
    program.write_text(IMPORTS + 'using Cultiway.Content.Visuals.PixelFx;\n'
                       + before_fire + ready
                       + (SCRIPTS / 'weapon_flight_scene.script').read_text()
                       + (SCRIPTS / 'verify_artifact_views.script').read_text()
                       + f'\nconst string selection = {json.dumps(args.section)};\n'
                       + Path(__file__).with_suffix('.script').read_text()
                       + (SCRIPTS / 'verify_artifact_rotating_array.script').read_text()
                       + (SCRIPTS / 'verify_sword_damage_frequency.script').read_text())
    print(output, flush=True)
    result = baseline.call('run', str(program), '210000')
    if not result['passed']:
        raise SystemExit('器缘扇面复验未通过')
    print(json.dumps(result, ensure_ascii=False))


if __name__ == '__main__':
    main()
