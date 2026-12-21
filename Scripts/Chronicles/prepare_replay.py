"""把五境列传首版的只读网页转为逐世界回放输入。只在测试时使用。"""
import argparse
import collections
import json
import re
from pathlib import Path


def decode(path):
    payload = path.read_text(encoding='utf-8').split('const db=', 1)[1]
    return json.JSONDecoder().raw_decode(payload)[0]['worlds']


def replay(world):
    people = [view for view in world['best'] if view['key'].startswith('actor:')]
    roles = collections.defaultdict(list)
    for view in world['best']:
        seen = set()
        for paragraph in view['texts']:
            for number in paragraph['proof']:
                assert number not in seen
                seen.add(number)
                roles[number].append((view['key'], view['who']))
        assert len(seen) == view['count']
    records = []
    objects = {}
    for row in sorted(world['records'], key=lambda x: x['Id']):
        number, kind, actor = row['Id'], row['Kind'], row['actor']
        assert number == len(records) + 1
        who = row['name']
        prefix = str(row['year']) + '年，' + (who or '佚名')
        assert row['text'].startswith(prefix), row
        body = row['text'][len(prefix):-1]
        parties = [[actor, who, '']]
        place = ''
        level = ''
        cause = ''
        process = ''
        value = 0

        def add(role, name, category='actor'):
            # 未展示过的对象只给逐条独立键，禁止按同名合并人物。
            keys = [k for k, _ in roles[number] if k.startswith(category + ':') and k != actor]
            key = keys[0] if len(keys) == 1 else f'unknown:{number}/{role}'
            parties.append([key, name, role])

        if kind in ('Enter', 'Exit'):
            place = body.removeprefix('入').removeprefix('离开')
            process = f"visit/{actor}/{row['Space']}"
        elif kind == 'Born':
            if body.startswith('生于'):
                place = body[2:]
            for key, name in roles[number]:
                if key.startswith('actor:') and key != actor:
                    parties.append([key, name, 'parent'])
        elif kind == 'Family':
            add('clan', body.split('号', 1)[1], 'clan')
        elif kind in ('Decline', 'Recover', 'Dry'):
            process = actor if row['links'] else ''
        else:
            match = re.fullmatch(r'(?:在(.+?))?(采得|伐去|领取|缴获|从|晋入|卒|溺亡|寿终|因饥饿去世|身负重伤|被|斩杀|击杀了一名对手)(.*)', body)
            assert match, row
            place, verb, target = match.groups()
            if kind == 'Advance':
                add('level', target, 'level')
                level = '魔法' if target.endswith('魔法师') else target
                value = ['见习魔法师','初级魔法师','中级魔法师','高级魔法师'].index(target)+1 if level=='魔法' else 1
            elif kind == 'Death':
                cause = {'溺亡':'Drowning', '寿终':'Age', '因饥饿去世':'Starvation'}.get(verb, '')
            elif kind in ('Kill','Cut'):
                add('victim', target)
            elif kind == 'Wound':
                add('opponent', target.removesuffix('重创'))
            elif kind in ('Gather','Collect','Loot'):
                if verb == '从':
                    former, target = target.split('身上取得', 1)
                    add('previous', former)
                elif kind == 'Loot':
                    add('previous', '')
                add('item', target, 'object')
                for link in row['links']:
                    if link['Id'] in objects:
                        parties[-1][0] = objects[link['Id']]
                objects[number] = parties[-1][0]
        if place:
            if row['Space']:
                parties.append(['space:'+str(row['Space']), place, 'place'])
            else:
                add('place', place, 'city')
        records.append(dict(id=number, year=row['year'], local=row['Local'], space=row['Space'], kind=kind,
                            parties=parties, process=process, subject=level, value=value, death=cause,
                            links=row['links'], cause=row['Cause'], original=row['text']))
    # 已发布的战果段明确指认原主时，两个均未收录个人卷的身份可以共用一枚局部键。
    for view in people:
        for paragraph in view['texts']:
            events = [records[n-1] for n in paragraph['proof']]
            for role in (w for e in events for w in e['parties'] if w[2] == 'previous' and w[0].startswith('unknown:')):
                if not role[1] or '击杀' + role[1] + '，取得' not in paragraph['text']:
                    continue
                named = [w for e in events if e['kind'] == 'Kill' and e['parties'][0][0] == view['key']
                         for w in e['parties'] if w[2] == 'victim' and w[1] == role[1]]
                if len(named) == 1:
                    role[0] = named[0][0]
    return dict(facts=records, people=[dict(key=v['key'], ids=[n for t in v['texts'] for n in t['proof']]) for v in people])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('page', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    worlds = decode(args.page)
    data = {key: replay(w) for key, w in worlds.items()}
    assert sum(len(w['facts']) for w in data.values()) == 2940
    assert sum(len(w['people']) for w in data.values()) == 808
    args.output.write_text(json.dumps(data, ensure_ascii=False), encoding='utf-8')
