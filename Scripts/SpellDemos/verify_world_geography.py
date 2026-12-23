#!/usr/bin/env python3
"""在既有原城世界核对远隔地貌、原版植被或整图抬升。"""
import argparse
import json
import os
from pathlib import Path
import shutil
import tempfile

import baseline_scenarios as baseline
from common import with_construction_fixtures, write_json
from verify_weapon_flight_archive import world_helpers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', type=Path, required=True, help='11.03 已通过的城市用术存档准备目录')
    parser.add_argument('--case', nargs='+', choices=('terrain', 'ecology', 'terrain-dense'),
                        default=('terrain', 'ecology'))
    args = parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        parser.error('请通过独立游戏的 dev.py exec 运行')

    archive = args.archive.resolve()
    prepared = json.loads((archive / 'result.json').read_text())
    if not prepared['passed']:
        parser.error('城市档的准备段未通过')

    folder = Path(tempfile.mkdtemp(prefix='world-geography-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    world = folder / 'input-world'
    shutil.copytree(archive / 'archive', world)
    helpers = world_helpers(folder, world, restore=True)
    start = helpers.index('for (int x = 60; x <= 75; x++)')
    helpers = helpers[:start] + helpers[helpers.index('var holdStats', start):]
    script = folder / 'input.script'
    script.write_text('using Cultiway.Const;\nusing Cultiway.Core.Components;\nusing HarmonyLib;\n' + helpers
                      + f'\nlong sourceId = {prepared["actor"]};\nbool testTerrain = {str("terrain" in args.case).lower()};\n'
                      + f'bool testEcology = {str("ecology" in args.case).lower()};\n'
                      + f'bool testDenseTerrain = {str("terrain-dense" in args.case).lower()};\n'
                      + with_construction_fixtures(Path(__file__).with_suffix('.script').read_text(), "WorldUtility"))
    baseline.connect(False, validate_runtime=False)
    try:
        result = baseline.call('run', str(script), '320000')
    except RuntimeError as error:
        write_json(folder / 'failure.json', {'passed': False, 'error': str(error)})
        raise RuntimeError(f'世界地貌及生态复验失败，见 {folder}') from None
    write_json(folder / 'result.json', result)
    if not result.get('passed'):
        raise SystemExit(f'世界地貌及生态未通过，见 {folder}')
    print(folder)


if __name__ == '__main__':
    main()
