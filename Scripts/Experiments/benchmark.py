"""在同一台空闲机器上比较关闭、轻量、标准和详细观察的运行耗时。"""
import argparse
from pathlib import Path
import shutil
from statistics import mean
import tempfile
from run import HERE, dev, digest, read, write


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('save', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--name', default='default')
    args = parser.parse_args()
    if args.output.exists():
        parser.error('输出已存在')
    with tempfile.TemporaryDirectory(prefix='measure-') as folder:
        sample = shutil.copytree(args.save, Path(folder)/'world')
        script = Path(folder)/'benchmark.script'
        script.write_text(read(HERE/'benchmark.script').replace('__SAVE__',str(sample).replace('"','""')),encoding='utf-8')
        records = dev(args.name,'run',script,'--timeout',210)['result']['Result']
        times = {mode:mean(row['seconds'] for row in records if row['detail']==mode) for mode in range(-1,3)}
        args.output.parent.mkdir(parents=True,exist_ok=True)
        write(args.output,dict(sha256=digest(sample),runs=records,meanSeconds=times))
        print(times)


if __name__ == '__main__':
    main()
