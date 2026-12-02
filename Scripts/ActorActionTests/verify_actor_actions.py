#!/usr/bin/env python3
"""在独立原版 WorldBox 中核对整身动作、持物、四代和换世界。"""
import json
import os
from pathlib import Path
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Scripts' / 'SpellDemos'))
import baseline_scenarios as baseline
from common import write_json


def main():
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        raise SystemExit('请通过 dev.py exec 在独立游戏中运行')
    output = Path(tempfile.mkdtemp(prefix='actor-actions-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    main_script = Path(__file__).with_suffix('.script').read_text()
    fixture = ROOT / 'Scripts/WorldSaveTests/Fixtures/world-format-1'
    helpers = Path(__file__).with_name('actor_action_scene.script').read_text().replace(
        '__OUTPUT__', json.dumps(str(output))).replace('__WORLD__', json.dumps(str(fixture)))
    script = output / 'input.script'
    script.write_text(helpers + main_script)
    baseline.connect(False, validate_runtime=False)
    result = baseline.call('run', str(script), '110000')
    write_json(output / 'result.json', result)
    print(json.dumps(dict(output=str(output), result=result), ensure_ascii=False))
    if not result.get('passed'):
        raise SystemExit(1)


if __name__ == '__main__':
    main()
