#!/usr/bin/env python3
"""在独立世界检查状态阶段和画面，导出原版实机试演。"""
import json
import os
from pathlib import Path
import tempfile

import baseline_scenarios as baseline
from common import PROJECT, write_json
from verify_weapon_flight_archive import FIXTURE, IMPORTS, world_helpers


def main():
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        raise SystemExit('请通过 dev.py exec 在独立游戏中运行')
    output = Path(tempfile.mkdtemp(prefix='status-motion-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    script = output / 'input.script'
    script.write_text(IMPORTS + world_helpers(output, PROJECT / FIXTURE)
                      + Path(__file__).with_suffix('.script').read_text())
    baseline.connect(False, validate_runtime=False)
    result = baseline.call('run', str(script), '90000')
    write_json(output / 'result.json', result)
    print(json.dumps(dict(output=str(output), result=result), ensure_ascii=False))
    if not result.get('passed'):
        raise SystemExit(1)


if __name__ == '__main__':
    main()
