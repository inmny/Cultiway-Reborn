"""按游戏实际登记的身份去重。原术、进阶和持械串招分别输出，避免把可选配方算作新术。"""
from collections import Counter,defaultdict
import csv,sys
from take import folder
from films import read,overview,root
from arms import index,first,melee
from directory import contents
from plan import compare

names={k:v[1] for k,v in overview().items()}
names.update(zip('metal wood water fire earth lightning wind ice poison yin yang space time chaos'.split(),'金 木 水 火 土 雷 风 冰 毒 阴 阳 空间 时间 混沌'.split(),strict=True))
motion={'ArtFlight':'离体飞行','Circle':'周身护持','PlacedArt':'落地留场','ScreenShape':'挡面',
        'JumpShape':'跃迁','StepShape':'身法','Errand':'行事','SpiritBladeV4':'御剑','AreaShape':'地表区域'}
def describe(x):
    kind=x['body']
    if kind=='BeatShape':return {'Strike':'随身实触','Guard':'向心吞招','Surface':'波面传递' if x['needs'].startswith('Body') else '地表蔓延'}[x['kind']]
    if kind=='PlacedArt' and x['gesture']=='Seal':return '逐边布阵'
    return motion.get(kind,x['bodyPath'].split('.')[-1].split('+')[0])
def write(file,rows):
    with (folder/file).open('w',encoding='utf-8-sig',newline='')as f:
        csv.writer(f).writerows(rows)
def audit():
    d=index(folder)
    assert not d['issues']
    entries=list(compare(d))
    group={b['school']for b in entries if b['school'] not in melee}
    raw=d['originals']
    native={first+r['code']:r for vol in d['volumes'].values()for r in vol.get('native',[])}
    ref=defaultdict(list)
    branches=[['门路','种类','题名','起手','词条','阵位数','接续和条件','成品编号']]
    count=Counter()
    for k,v in d['volumes'].items():
        for name in v['lessons']:
            ref[name].append(names[k])
        if k in melee:
            for r in v['joins']:
                branches.append([names[k],'持械招',r['link'],raw[r['first']]['title'],'','',r['when']+' → '+raw[r['second']]['title'],r['key']])
            continue
        for r in v['forms']:
            links='、'.join(t['when']+' ×'+str(t['need']or 1)+' → '+raw[t['next']]['title']+'（'+str(t['after'])+'毫秒）' for t in r['links']or [])
            branches.append([names[k],'旁支' if r['extra'] else '进阶'+str(r['level']),r['title'],raw[r['basis']]['title'],'、'.join(r['traits'] or []),r['parts'],links,r['id']])
            count['编法']+=1
        count['练习位置']+=len(v['variations'])
        if k in group:count['开篇 '+describe(raw[v['keys'][0]])]+=1
    rows=[['名称','关联门路','主要动作或实现类','姿势','目标','距离','起手秒','持续秒','使用说明','可选词条','结算结果','依托','编号','形体来源']]
    for name,x in raw.items():
        refs='、'.join(ref[name])or '通用或卷外'
        if name in native:
            m=native[name]
            rows.append([x['title'],refs,'持械战技',m['motion'],m['target'],m['range'],'','',x['note'],'',m['hit'],'兵器',name,m['code']])
        else:
            rows.append([x['title'],refs,describe(x),x['stroke'],x['mode'],x['range'],x['windup'],x['span'],x['note'],'、'.join(x['traits']),x['observed'],x['needs'],name,x['bodyPath']])
            count['四代']+=1
            count['通用飞行']+=int(x['body']=='ArtFlight')
    write('原术与战技.csv',rows)
    write('进阶与接续.csv',branches)
    print('独立登记',len(rows)-1,'持械',len(native),'规划门路',len(entries),dict(count))
    if '--write' in sys.argv:
        (root/'Doc/系统/法术/诸天万法目录.md').write_text(contents(d))
if __name__=='__main__':audit()
