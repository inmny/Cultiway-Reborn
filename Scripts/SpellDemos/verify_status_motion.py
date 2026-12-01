#!/usr/bin/env python3
"""在独立世界检查状态阶段和画面，导出原版实机试演。"""
import argparse
import json
import os
from pathlib import Path
import shutil
import tempfile
import zlib

import baseline_scenarios as baseline
from common import PROJECT, write_json
from verify_weapon_flight_archive import FIXTURE, IMPORTS, world_helpers


def read_world(path):
    native = json.loads(zlib.decompress(path.read_bytes()))
    custom = native['mapStats']['custom_data']['custom_data_string']
    document = json.loads(custom['cultiway.world'])
    return native, custom, document, document['sections']['objects']


def make_legacy_copy(seed, legacy, actors):
    shutil.copytree(seed, legacy)
    path = legacy / 'map.wbox'
    native, custom, document, objects = read_world(path)
    records = {record['Id']: record for record in objects['data']['Objects']}
    objects['version'] = 3
    for i, actor_id in enumerate(actors):
        actor_parts = json.loads(records[f'actor:{actor_id}']['Parts'])['sections']
        links = actor_parts['link.status']['data']['Values']
        status_id = 'Slow' if i == 3 else 'Concealed'
        for link in links:
            status = records[link['status']]
            parts = json.loads(status['Parts'])
            sections = parts['sections']
            value = sections['status']['data']['Value']
            if value['id'] != status_id:
                continue
            sections.pop('status.animation', None)
            if i == 0:  # 更早的藏影档没有单独保存来源人物编号。
                value.pop('SourceActorId', None)
            if i >= 2:  # 带旧粒子的普通隐匿和减速。
                sections['status.particle'] = dict(version=1, data=dict(Value={}))
            status['Parts'] = json.dumps(parts, separators=(',', ':'))
            break
        else:
            raise ValueError(f'缺少旧档测试状态 {status_id}')
    custom['cultiway.world'] = json.dumps(document, separators=(',', ':'))
    path.write_bytes(zlib.compress(json.dumps(native, ensure_ascii=False, separators=(',', ':')).encode()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--catalog', action='store_true', help='试演剩余状态并读回旧档')
    args = parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        raise SystemExit('请通过 dev.py exec 在独立游戏中运行')
    output = Path(tempfile.mkdtemp(prefix='status-motion-', dir=os.environ['CULTIWAY_DEV_OUTPUT']))
    script = output / 'input.script'
    scenario = Path(__file__).with_suffix('.script')
    if args.catalog:
        scenario = scenario.with_name('verify_status_catalog.script')
    prepare = '\nlong[] legacyActors = null;\n' if args.catalog else ''
    script.write_text(IMPORTS + world_helpers(output, PROJECT / FIXTURE) + prepare + scenario.read_text())
    baseline.connect(False, validate_runtime=False)
    result = baseline.call('run', str(script), '90000')
    if not result.get('passed'):
        write_json(output / 'result.json', result)
        raise SystemExit(1)
    if args.catalog:
        write_json(output / 'catalog.json', result)
        actors = result['legacyIds']
        legacy = output / 'legacy-save'
        make_legacy_copy(Path(result['prepared']), legacy, actors)
        script = output / 'load-legacy.script'
        restore = '\nlong[] legacyActors = { ' + ', '.join(map(str, actors)) + ' };\n'
        script.write_text(IMPORTS + world_helpers(output, legacy, restore=True) + restore + scenario.read_text())
        restored = baseline.call('run', str(script), '90000')
        _, _, _, objects = read_world(Path(restored['archive']) / 'map.wbox')
        if objects['version'] != 4 or any('"status.particle"' in record.get('Parts', '')
                                         for record in objects['data']['Objects']):
            raise ValueError('再次保存时仍有上一版状态资料')
        result['restored'] = restored
    write_json(output / 'result.json', result)
    print(json.dumps(dict(output=str(output), result=result), ensure_ascii=False))


if __name__ == '__main__':
    main()
