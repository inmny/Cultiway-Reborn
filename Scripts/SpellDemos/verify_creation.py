"""在独立游戏中验证四代创法的实际施放与跨进程恢复。"""
import argparse
import json
import os
from pathlib import Path

import baseline_scenarios as baseline
from action_scene import FIXTURE, SCRIPTS
from common import PROJECT, write_json


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('stage', choices=('prepare', 'restart', 'battle'))
    parser.add_argument('archive', type=Path, help='指定本次测试的独立目录，重启后继续用同一目录')
    args = parser.parse_args()
    if not os.environ.get('CULTIWAY_DEV_ACTIVE'):
        parser.error('请通过 dev.py exec 运行')
    archive = args.archive.resolve()
    if args.stage == 'restart':
        if not all((archive / f).is_file() for f in ('save/map.wbox', 'expected.json')):
            parser.error('需要先在另一进程中运行 prepare')
    elif archive.exists() and any(archive.iterdir()):
        parser.error('首次运行请选择空目录')
    archive.mkdir(parents=True, exist_ok=True)
    program = (SCRIPTS / 'verify_skill_v4_creation.script').read_text()
    script = archive / (args.stage + '.script')
    script.write_text(program.replace('"__FIXTURE__"', json.dumps((PROJECT / FIXTURE).as_posix()))
                      .replace('"__ARCHIVE__"', json.dumps(archive.as_posix())).replace('__STAGE__', args.stage))
    baseline.connect(False, validate_runtime=False)
    result = baseline.call('run', str(script), '220000')
    write_json(archive / (args.stage + '.json'), result)
    if not result.get('passed'):
        raise RuntimeError(f'{args.stage} 未通过，见 {archive}')
    print(args.stage, len(result['checks']), archive)


if __name__ == '__main__':
    main()
