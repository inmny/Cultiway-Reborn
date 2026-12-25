"""按同一初档和同一时钟比较天地机缘。不同起点、倍速、工作量或未跑完时拒绝汇总。"""
import argparse
import csv
import json
from pathlib import Path


def read(folder):
    data = json.loads((folder / 'result.json').read_text(encoding='utf8'))
    run = data['run']
    if run['elapsed'] < data['plan']['seconds']:
        raise ValueError(f'{folder} 未完成')
    size = sum(f.stat().st_size for f in (folder / 'sample-0').rglob('*')
               if f.is_file() and f.name != 'sample.json')
    if not size:
        raise ValueError(f'{folder} 缺少终档')
    return data, size


def row(data, size):
    run = data['run']
    events = run['counters']
    status = data['records'][-1]['trend']
    sent, arrived = status['Dispatched'], status['Arrived']
    lives = data['lives']
    turned = sum(int(value) for key, value in events.items() if key.startswith(('fortune.help.', 'fortune.harm.')))
    return [int(run['samples'][-1]['values']['population']), sent, arrived,
            round(100 * arrived / sent, 1) if sent else '', status['Gathered'], status['Bargains'],
            status['Pursuits'], status['Blows'], int(events.get('omen.journey.MoveFailed', 0)),
            int(events.get('omen.journey.Cancelled', 0)), turned, int(events.get('fortune.help.Defense', 0)),
            int(events.get('fortune.help.Reaction', 0)), int(events.get('fortune.help.Discovery', 0)),
            int(events.get('fortune.help.Study', 0)), int(events.get('fortune.help.Craft', 0)),
            round(events.get('fortune.cost', 0), 2), int(events.get('omen.mandate', 0)),
            data['chosenIds'], data['peakChosen'], len(lives),
            sum(1 for first, high, _, _ in lives.values() if high > first >= 0),
            sum(1 for first, high, _, _ in lives.values() if high >= 0 > first),
            round(run['realSeconds'], 2), round(run['p95'], 3), run['gc'],
            round(size / 1048576, 3), round(data['eventBytes'] / 1024, 2),
            run['steps'], round(run['elapsed'], 1), data['source']['sha256'], data['snapshot']]


def compare(root, samples):
    result = []
    for sample in samples:
        start = None
        for speed in (40, 150):
            for group in ('old', 'new'):
                folder = root / group / str(speed) / sample
                data, size = read(folder)
                plan = data['plan']
                signature = (data['source']['sha256'], data['run']['samples'][0]['values'],
                             plan['seconds'], plan['daySeconds'], plan['seed'], plan['largeStep'])
                if start is None:
                    start = signature
                if start != signature:
                    raise ValueError(f'{folder} 起点或工作量不一致')
                result.append([sample, speed, group, *row(data, size)])
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path)
    parser.add_argument('csv', type=Path)
    parser.add_argument('--samples', nargs='+', default=['plain', 'plenty', 'fire', 'rich'])
    args = parser.parse_args()
    rows = compare(args.root, args.samples)
    with args.csv.open('w', newline='', encoding='utf-8-sig') as table:
        writer = csv.writer(table)
        writer.writerow(('初档 倍率 版本 期末人口 出发 抵达 抵达率% 领取 分采 追夺 实伤 移动失败 撤回 偏转 '
                         '防御有利 应变有利 发现有利 学习有利 制作有利 支出 授予 受助编号 在助峰值 有活动记录 '
                         '受助采样期间晋阶 受助采样期间入道 实耗秒 帧间隔P95毫秒 GC0 全档MiB 机缘KiB 步数 模拟秒 初档SHA256 快照').split())
        writer.writerows(rows)
