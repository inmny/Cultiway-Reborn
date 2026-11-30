#!/usr/bin/env python3
"""5.05 B30：原土脊、潮浪和灵藤的实际贴地推进。"""
import argparse
import json
import os
import re
import tempfile
from pathlib import Path

from common import PROJECT, version_stamp, write_json


def main():
    """复用现有世界、人物及调试通道，保留本批实际输入和结果。"""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--section', choices=('all', 'sources', 'common', 'visuals', 'tidal', 'earth'), default='all')
    parser.add_argument('--pair', action='store_true', help='原版与 Worldfall 同时刻取景，需独立游戏环境')
    options = parser.parse_args()
    section = options.section
    if options.pair and section not in ('earth', 'tidal'):
        parser.error('--pair 仅用于 earth 或 tidal')
    active = bool(os.environ.get('CULTIWAY_DEV_ACTIVE'))
    if options.pair and not active:
        parser.error('--pair 请通过 dev.py exec 运行')
    if not active:
        install = PROJECT / 'artifacts/skill_rebuild/performance-baseline/cultiway'
        os.environ['CULTIWAY_BASELINE_ROOT'] = str(install)
        os.environ['CULTIWAY_BASELINE_GAME'] = str(install / 'game/worldbox')
    import baseline_scenarios as baseline
    connected = baseline.connect(not active, validate_runtime=False)
    if active:
        folder = Path(tempfile.mkdtemp(prefix=f'ground-waves-{section}-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    else:
        started = json.loads((baseline.ROOT / 'process.json').read_text())['started']
        if any(p.stat().st_mtime > started for p in (PROJECT / 'Source').rglob('*.cs')):
            raise RuntimeError('当前独立游戏未加载本轮代码，请先正常退出再验证')
        folder = PROJECT / 'artifacts/skill_rebuild/trajectories/ground-waves'
        if section != 'all':
            folder = folder / section
        folder.mkdir(parents=True, exist_ok=True)
    helpers = Path(__file__).with_name('verify_body_footwork.script').read_text().split('var bindingType =', 1)[0]
    fixture = 'Scripts/WorldSaveTests/Fixtures/world-format-1'
    helpers = helpers.replace('Path.Combine(root, "artifacts/skill_rebuild/body-footwork")', json.dumps(str(folder)))
    helpers = helpers.replace(f'Path.Combine(root, "{fixture}")', json.dumps(str(PROJECT / fixture)))
    helpers = helpers.replace('if (contact.AbilityId.StartsWith("test.body-footwork.")) contacts.Add(contact);', 'contacts.Add(contact);')
    helpers = helpers.replace('var hold = Cultiway.Core.Libraries.StatusEffectAsset.StartBuild',
                              'var hold = Cultiway.ModClass.L.StatusEffectLibrary.get("Cultiway.Verify.SourceLoss.Hold") ?? '
                              'Cultiway.Core.Libraries.StatusEffectAsset.StartBuild')
    helpers = helpers.replace('if (fact.AbilityId.StartsWith("test.body-footwork."))\n        ', '')
    imports = ('using UnityEngine.UI;\nusing Cultiway.UI;\nusing Cultiway.UI.Prefab;\nusing Cultiway.Core.Skills.Shared;\nusing Cultiway.Core.Skills.Shared.Components;\n'
               'using Cultiway.Core.Skills.Shared.Utils;\nusing Cultiway.Core.Skills.Shared.Modifiers;\n'
               'using Cultiway.Core.Skills.Shared.Settings;\nusing Cultiway.Core.Skills.Shared.Blueprints;\n'
               'using Cultiway.Content.Components.Skill;\nusing Cultiway.Core.EventSystem.Events;\n'
               'using Friflo.Engine.ECS;\n')
    wall = Path(__file__).with_name('verify_wall_migration.script').read_text()
    shot = 'async Task Shot' + wall.split('async Task Shot', 1)[1].split('var activeCasts', 1)[0]
    shot = shot.replace('new Vector3(68,74,', 'new Vector3(69,72,')
    script = folder / 'input.script'
    body = re.sub(r'const string section\s*=\s*"all";', f'const string section="{section}";', Path(__file__).with_suffix('.script').read_text(), count=1)
    camera = ''
    pair = 'Task GroundPair(string stage, AbilityCast cast) => Task.CompletedTask;'
    if options.pair:
        recording = Path(__file__).with_name('record_shared_shapes.script').read_text()
        camera = "bool threeDimensional = false;\nType external =" + recording.split("Type external =", 1)[1].split("/// <summary>命中胶囊", 1)[0]
        camera = camera.replace(">= version + 2, 1200", ">= version + 2, 320")
        camera = re.sub(r'(?<!\.)\bcamera\b', 'groundCamera', camera)
        pair = Path(__file__).with_name('capture_ground_wave_pair.script').read_text()
        body = body.replace('const bool capturePair = false;', 'const bool capturePair = true;')
        body = body.replace('    // 归还场景', """    viewport.Release();
    UnityEngine.Object.Destroy(viewport);
    UnityEngine.Object.Destroy(pixels);
    // 归还场景""", 1)
    body = body.replace('// 双视角取景助手', pair)
    script.write_text(imports + helpers + '\n' + camera + shot + body)
    write_json(folder / 'metadata.json', dict(version=version_stamp()[0], connection=connected))
    write_json(folder / 'result.json', dict(passed=False, status='running'))
    try:
        result = baseline.call('run', str(script), '180000')
    except RuntimeError as error:
        write_json(folder / 'result.json', dict(passed=False, error=str(error)))
        raise
    write_json(folder / 'result.json', result)
    if not result.get('passed'):
        raise RuntimeError('地面推进来源接入未通过，请查看 ' + str(folder / 'checks.json'))
    print(json.dumps(dict(result, output=str(folder)), ensure_ascii=False))


if __name__ == '__main__':
    main()
