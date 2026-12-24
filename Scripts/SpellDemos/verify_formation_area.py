"""使用开发副本的世界载入和脚本通道，验证结丹领域真实作用与地表权限。"""
import argparse
import json
import os
from pathlib import Path
import tempfile

import baseline_scenarios as baseline
from common import PROJECT, write_json
from action_scene import FIXTURE, IMPORTS, world_helpers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--derived', choices=('vital', 'reservoir', 'ward', 'delivery', 'echo', 'casting', 'survival', 'dragon',
        'strikes', 'status', 'tracking', 'flight-lost', 'counters', 'blasts', 'blast-lost', 'support'))
    derived = parser.parse_args().derived
    if not os.environ.get("CULTIWAY_DEV_ACTIVE"):
        parser.error("请在独立游戏中使用 dev.py exec")
    output = Path(tempfile.mkdtemp(prefix='formation-area-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    template = Path(__file__).with_suffix('.script').read_text()
    ids = ['Cultiway.CoreFormation.Skill.' + name for name in
           ('PureYangDomain', 'DragonAspectBurst', 'MysteriousYinDomain')]

    if derived:
        template = ('const string caseName = "__SCENARIO__";\n' +
                    Path(__file__).with_name('verify_formation_derived.script').read_text())
    imports = ('using Cultiway.Core.Skills.Utils; using Cultiway.Content.Const; '
                'using Cultiway.Content.Combat.SkillV4;\n' + IMPORTS)
    baseline.connect(False, validate_runtime=False)
    results = {}
    for name in ([derived] if derived else ('fixture', 'natural', 'marks', 'wet')):
        folder = output / name
        folder.mkdir()
        filters = dict(prefix='Cultiway.CoreFormation.Skill.') if derived else dict(assets=ids)
        prelude = world_helpers(folder, PROJECT / FIXTURE, **filters)
        script = folder / 'input.script'
        script.write_text(imports + prelude + template.replace('__SCENARIO__', name))
        result = baseline.call('run', str(script), '120000')
        checks = json.loads((folder / 'checks.json').read_text())['checks']
        if not result.get('passed') or not checks or not all(item['pass'] for item in checks):
            raise RuntimeError(f'{name} 未通过，见 {folder}')
        results[name] = dict(result, checks=checks)
        write_json(output / 'result.json', results)
    print(json.dumps(results, ensure_ascii=False))


if __name__ == '__main__':
    main()
