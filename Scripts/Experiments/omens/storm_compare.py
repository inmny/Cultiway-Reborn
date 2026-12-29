"""只比较同一份起档、同机位、等量工作的两份实测输出。"""
import argparse
import json
from pathlib import Path


def read(root, name):
    return json.loads((root / f'{name}.json').read_text(encoding='utf8'))


def compare(before, after):
    for case in ('storm_film', 'storm_measure'):
        old, new = read(before, case), read(after, case)
        film = case == 'storm_film'
        if len(old) != len(new) or len(old) != (2 if film else 4):
            raise ValueError(f'{case} 缺少对照')
        common = ['size', 'ledger']
        common += (['peak', 'peopleSeen', 'distant'] if film else
                   ['count', 'active', 'visible', 'signs', 'mapMode', 'device'])
        for a, b in zip(old, new):
            for key in common:
                if a[key] != b[key]:
                    raise ValueError(f'{case} 缩放 {a["size"]} 的 {key} 不一致')
            if film:
                if a['deviation'] or b['deviation'] or len(a['ledger']) != 32 or b['peak'] != 4:
                    raise ValueError('镜头漂移或未达到实物上限')
                if max(b['costs']) > 240 or max(b['clips']) > 48:
                    raise ValueError('人物画稿超过预算')
                for bill in b['ledger']:
                    cost = json.loads(bill['paid'])
                    if bill['phase'] != 5 or abs(cost['Draw'] - cost['Given'] - cost['Returned']) > .001:
                        raise ValueError('交割未完成或收支不平')
                print(f'缩放 {a["size"]}，人物突破峰值 {max(a["costs"])} → {max(b["costs"])} 笔')
            else:
                for key in ('cues', 'realm', 'locations', 'interval'):
                    if a[key]['n'] != b[key]['n']:
                        raise ValueError(f'{key} 工作量不同')
                    print(f'{a["count"]} 人，缩放 {a["size"]}，{key} 中位数 '
                          f'{a[key]["median"]:.3f} → {b[key]["median"]:.3f} 毫秒')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('before', type=Path)
    parser.add_argument('after', type=Path)
    args = parser.parse_args()
    compare(args.before, args.after)
