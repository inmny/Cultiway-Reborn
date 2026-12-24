"""用同一份真实人物和地图验证定式课程、骑士战技和状态结算。"""
import argparse
import json
import os
from pathlib import Path
import tempfile

import baseline_scenarios as baseline
from common import PROJECT, write_json
from action_scene import FIXTURE, IMPORTS, world_helpers


GROUPS = {
    'short_weapons': ('thrust', 'cut', 'sweep', 'miss', 'deflect'),
    'heavy_weapons': ('drop', 'hammer-miss'),
    'knight_duelist': ('committed', 'flurry', 'flurry-swap'),
    'knight_stances': ('guard', 'guard-hammer'),
    'knight_repulse': ('repulse', 'repulse-swap'),
    'knight_bulwark': ('bulwark', 'bulwark-swap'),
    'knight_thrust': ('knight', 'knight-miss', 'knight-immune', 'knight-swap', 'knight-building'),
    'knight_charge': ('charge', 'charge-wall', 'charge-swap', 'charge-building'),
    'knight_skyfall': ('skyfall', 'skyfall-evade', 'skyfall-swap', 'skyfall-building'),
    'body_footwork': ('footwork',),
    'status_removal': ('cleanse',),
}
CASES = {key: group for group, keys in GROUPS.items() for key in keys}
SCRIPTS = Path(__file__).parent


def prepare(output, key):
    group = CASES[key]
    body = (SCRIPTS / f'verify_{group}.script').read_text()
    if group == 'body_footwork':
        return world_helpers(output, PROJECT / FIXTURE, prefix='test.body-footwork.') + body
    if group == 'status_removal':
        return ('using Cultiway.Const;\n' + IMPORTS +
                world_helpers(output, PROJECT / FIXTURE, prefix='test.status-removal.') + body)
    setup = (SCRIPTS / 'weapon_pair.script').read_text()
    prefix = {'short_weapons': 'Cultiway.Body.ShortBlade',
              'heavy_weapons': 'Cultiway.Body.HeavyHammer'}.get(group, 'Cultiway.KnightTechnique.')
    if key == 'deflect':
        body = body.split('var clock =', 1)[0] + (SCRIPTS / 'verify_short_weapons_deflect.script').read_text()
    move = 'miss' if key == 'hammer-miss' else key
    options = f'const string selected = "all", move = "{move}", selection = move;\n'
    imports = ('using Friflo.Engine.ECS;\nusing Cultiway.Core.Skills.Utils;\n'
               'using Cultiway.Content.KnightCombat;\nusing Cultiway.Core.Combat;\n'
               'using Cultiway.Core.EventSystem.Events;\nusing Cultiway.Core.EventSystem.Systems;\n')
    return imports + world_helpers(output, PROJECT / FIXTURE, prefix=prefix) + setup + options + body


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cases', choices=CASES, nargs='+')
    args = parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        parser.error('请通过 dev.py exec 使用独立游戏')
    baseline.connect(False, validate_runtime=False)
    output = Path(tempfile.mkdtemp(prefix='actions-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    results = {}
    for key in args.cases:
        folder = output / key
        folder.mkdir()
        script = folder / 'input.script'
        script.write_text(prepare(folder, key))
        result = baseline.call('run', str(script), '140000')
        if not result.get('passed'):
            raise RuntimeError(f'{key} 未通过，见 {folder}')
        results[key] = result
        write_json(output / 'result.json', results)
        print(key, '通过', folder, flush=True)


if __name__ == '__main__':
    main()
