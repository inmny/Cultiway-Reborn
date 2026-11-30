#!/usr/bin/env python3
"""5.05 B13：原地刺来源、真实涌出接触及一次支付。"""
import json
import os
from pathlib import Path

from common import PROJECT, version_stamp, write_json


def main():
    """复用现有世界与人物准备，仅验证本批的地面涌出。"""
    install = PROJECT / 'artifacts/skill_rebuild/performance-baseline/cultiway'
    os.environ['CULTIWAY_BASELINE_ROOT'] = str(install)
    os.environ['CULTIWAY_BASELINE_GAME'] = str(install / 'game/worldbox')
    import baseline_scenarios as baseline
    connected = baseline.connect(True, validate_runtime=False)
    started = json.loads((baseline.ROOT / 'process.json').read_text())['started']
    if any(p.stat().st_mtime > started for p in (PROJECT / 'Source').rglob('*.cs')):
        raise RuntimeError('当前独立游戏未加载本轮代码，请先正常退出再验证')
    folder = PROJECT / 'artifacts/skill_rebuild/trajectories/ground-spike'
    folder.mkdir(parents=True, exist_ok=True)
    helpers = Path(__file__).with_name('verify_body_footwork.script').read_text().split('var bindingType =', 1)[0]
    helpers = helpers.replace('artifacts/skill_rebuild/body-footwork', str(folder.relative_to(PROJECT)))
    helpers = helpers.replace('if (contact.AbilityId.StartsWith("test.body-footwork.")) contacts.Add(contact);', 'contacts.Add(contact);')
    helpers = helpers.replace('if (fact.AbilityId.StartsWith("test.body-footwork."))\n        ', '')
    imports = ('using Cultiway.Core.Skills.Shared;\nusing Cultiway.Core.Skills.Shared.Components;\n'
               'using Cultiway.Core.Skills.Shared.Utils;\nusing Cultiway.Core.Skills.Shared.Modifiers;\n'
               'using Cultiway.Core.Skills.Shared.Settings;\nusing Cultiway.Core.Skills.Shared.Blueprints;\n'
               'using Cultiway.Content.Components.Skill;\nusing Cultiway.Core.EventSystem.Events;\n'
               'using Friflo.Engine.ECS;\n')
    script = folder / 'input.script'
    body = Path(__file__).with_suffix('.script').read_text().replace('// GROUND_SURFACE', Path(__file__).with_name('verify_ground_spike_surface.script').read_text())
    script.write_text(imports + helpers + '\n' + body)
    write_json(folder / 'metadata.json', dict(version=version_stamp()[0], connection=connected))
    write_json(folder / 'result.json', dict(passed=False, status='running'))
    result = baseline.call('run', str(script), '180000')
    write_json(folder / 'result.json', result)
    if not result.get('passed'):
        raise RuntimeError('地刺未通过，请查看 ' + str(folder / 'checks.json'))
    print(json.dumps(result, ensure_ascii=False))


if __name__ == '__main__':
    main()
