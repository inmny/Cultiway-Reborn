"""在指定的独立游戏里对照同一快照。每次读档均使用新副本。"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('save', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--name', default='default')
    parser.add_argument('--seconds', type=int, default=2160)
    parser.add_argument('--speed', choices=['x1', 'x40'], default='x40')
    parser.add_argument('--era', choices=['original', 'second'], default='original')
    parser.add_argument('--verify-relief', action='store_true', help='以固定样本验证城市灭火和取消')
    args = parser.parse_args()
    if args.seconds < 1 or args.output.exists():
        parser.error('时长必须为正，输出文件须为新文件')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='population-') as folder:
        save = shutil.copytree(args.save, Path(folder) / 'world')
        digest = hashlib.sha256((save / 'map.wbox').read_bytes()).hexdigest()
        source = Path(__file__).with_suffix('.script')
        if args.verify_relief:
            source = source.with_name('verify_city_relief.script')
        script = source.read_text(encoding='utf-8')
        values = dict(SAVE=str(save), SECONDS=str(args.seconds), SPEED=args.speed, ERA=args.era)
        for key, value in values.items():
            script = script.replace(f'__{key}__', value.replace('"', '""'))
        case = Path(folder) / 'case.script'
        case.write_text(script, encoding='utf-8')
        run = subprocess.run(['python3', '.agents/skills/develop/scripts/dev.py', '--name', args.name,
                              'run', str(case), '--timeout', '490'], capture_output=True, text=True,
                             env=dict(os.environ, DOTNET_ROLL_FORWARD='Major'))
        if run.returncode:
            print((run.stdout + run.stderr)[:1600])
            raise SystemExit(run.returncode)
        data = json.loads(run.stdout)['result']['Result']
        data['sha256'] = digest
        args.output.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
        if args.verify_relief:
            print(args.output.name, data['passed'])
        else:
            print(args.output.name, data['samples'][0], data['samples'][-1], round(data['planningMs'], 2))


if __name__ == '__main__':
    main()
