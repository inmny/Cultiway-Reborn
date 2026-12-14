"""筛选可供下次运行的阶段存档，对应目录可直接传给 --save。"""
import argparse
from pathlib import Path
from run import samples


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path)
    parser.add_argument('--min',action='append',default=[],metavar='指标=下限')
    parser.add_argument('--origin')
    args = parser.parse_args()
    requirements = {}
    for row in args.min:
        name, value = row.split('=',1)
        requirements[name] = float(value)
    for path in samples(args.folder, requirements, args.origin):
        print(path)


if __name__ == '__main__':
    main()
