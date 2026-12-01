#!/usr/bin/env python3
"""在独立世界检查状态阶段和画面，导出原版实机试演。"""
import argparse
import json
import os
from pathlib import Path
import tempfile

import baseline_scenarios as baseline
from common import PROJECT, write_json
from verify_weapon_flight_archive import FIXTURE, IMPORTS, world_helpers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    section = parser.add_mutually_exclusive_group()
    section.add_argument('--catalog', action='store_true', help='试演剩余状态并检查本次保存后读回')
    section.add_argument('--poison', action='store_true', help='核对毒矢与中毒的共用画层')
    section.add_argument('--ambient', action='store_true', help='核对飞行、突破和境界的画层')
    section.add_argument('--systems', action='store_true', help='核对四套修炼体系的共用特效与存档')
    args = parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        raise SystemExit('请通过 dev.py exec 在独立游戏中运行')
    output = Path(tempfile.mkdtemp(prefix='status-motion-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    script = output / 'input.script'
    scenario = Path(__file__).with_suffix('.script')
    if args.catalog:
        scenario = scenario.with_name('verify_status_catalog.script')
    if args.poison:
        scenario = scenario.with_name('verify_status_poison.script')
    if args.ambient:
        scenario = scenario.with_name('verify_ambient_effects.script')
    if args.systems:
        scenario = scenario.with_name('verify_cultivation_visuals.script')
    script.write_text(IMPORTS + world_helpers(output, PROJECT / FIXTURE) + scenario.read_text())
    baseline.connect(False, validate_runtime=False)
    result = baseline.call('run', str(script), '90000')
    write_json(output / 'result.json', result)
    print(json.dumps(dict(output=str(output), result=result), ensure_ascii=False))
    if not result.get('passed'):
        raise SystemExit(1)


if __name__ == '__main__':
    main()
