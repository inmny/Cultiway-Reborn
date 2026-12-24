"""独立实机共用场景。数值探针仅编译临时计划，正式身份从角色能力栏取得。"""
import json
from pathlib import Path
from common import FIXTURE_DIR

SCRIPTS = Path(__file__).parent
FIXTURE = FIXTURE_DIR
IMPORTS = ('using Friflo.Engine.ECS;\nusing Cultiway.Content.Artifacts;\nusing Cultiway.Content.Artifacts.Baibao;\n'
           'using Cultiway.Content.Extensions;\nusing Cultiway.Content.Libraries;\n'
           'using Cultiway.Core.Components;\nusing Cultiway.Core.Skills;\n'
           'using Cultiway.Core.Skills.Components;\n')


def world_helpers(output, world, restore=False, *, prefix=None, assets=None):
    """仅订阅用例声明的施放，复读存档时保留原有位置和状态。"""
    if prefix and assets:
        raise ValueError('施放筛选只指定一种方式')
    if assets:
        predicate = ('string[] chosenAssets = new string[] {' + ', '.join(map(json.dumps, assets)) +
                     '};\nbool Tracks(string id) => chosenAssets.Contains(id);')
    elif prefix:
        predicate = f'bool Tracks(string id) => id.StartsWith({json.dumps(prefix)}, StringComparison.Ordinal);'
    else:
        predicate = 'bool Tracks(string id) => false;'
    watch = ('ActionSimulation.CastEnded += Ended;\nActionSimulation.ContactConfirmed += Hit;'
             if assets or prefix else '')
    return ((SCRIPTS / 'action_scene.script').read_text()
            .replace('__OUTPUT__', json.dumps(str(output)))
            .replace('__FIXTURE__', json.dumps(str(world)))
            .replace('__RESTORE__', str(restore).lower())
            .replace('__FILTER__', predicate)
            .replace('__WATCH__', watch))
