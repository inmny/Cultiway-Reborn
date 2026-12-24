"""使用开发副本的世界载入和脚本通道，验证正式技能身份与领悟。"""
import json
import os
from pathlib import Path
import tempfile

import baseline_scenarios as baseline
from common import PROJECT, write_json
from verify_weapon_flight_archive import FIXTURE


def main():
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        raise SystemExit('请在独立游戏中使用 dev.py exec')
    output = Path(tempfile.mkdtemp(prefix='skill-study-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    template = Path(__file__).with_suffix('.script').read_text()
    baseline.connect(False, validate_runtime=False)
    results = {}
    for name in ('study', 'locked', 'identity', 'save', 'book', 'beast'):
        script = output / (name + '.script')
        script.write_text(template.replace('__FIXTURE__', str(PROJECT / FIXTURE)).replace('__SCENARIO__', name))
        results[name] = baseline.call('run', str(script), '120000')
        write_json(output / 'result.json', results)
    print(json.dumps(results, ensure_ascii=False))


if __name__ == '__main__':
    main()
