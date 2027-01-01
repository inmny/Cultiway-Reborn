"""读取独立游戏的真实回执。缺档、脚本异常或换图后人物和物件不符均直接报错。"""
from pathlib import Path
import csv, json, sys
from films import overview, titles
from books import books

folder=Path(__file__).resolve().parents[3]/'artifacts'/'folio'
sets={
    '目录':'catalog steel knaves',
    '修炼':'study-3-body study-31-vow study-4-crimson study-5-maw study-6-script study-7-seal study-8-loom study-9-pulp study-10-talon',
    '五境':' '.join(f'study-{route}-{grade}' for route in ('3-body','4-crimson','5-maw') for grade in (0,1,3,4)),
    '各卷':'incense reborn board inscription ferry treatment workbench manuscripts disarm table grove forecast veins clause bonds wing molt litter pack enrol pupil bells familiar citadel disperse returning riders corps',
    '洞天':'scene-3-mind scene-31-vow scene-4-crimson scene-5-hostility scene-6-script scene-7-seal scene-8-loom scene-9-pulp scene-10-moonfox scene-11-arcana scene-12-vitality',
    '兵器':'scene-12-knblade scene-12-knpike-9-1 scene-12-knshield scene-12-knaxe-9-1-diagonal-human scene-12-knmaul scene-12-knbow-9-7',
    '人口':'ledger-3-mind ledger-31-reverie ledger-4-crimson ledger-5-hostility ledger-6-script ledger-7-seal ledger-8-loom ledger-9-pulp ledger-10-moonfox ledger-11-arcana ledger-12-knblade ledger-12-knmaul',
    '并行':'formations brushes ranges',
}

def read(path):
    return json.loads(path.read_text())

def load(tag):
    reply=read(folder/(tag+'.log'))
    assert not reply.get('error'),tag
    data=reply['result']['Result']
    if type(data)==dict:
        assert not data.get('error'),(tag,data.get('error'))
        data.pop('dir',None)
    return data

def growth(data,library):
    schools=overview()
    lines=[]
    for tag in (sets['修炼']+' '+sets['五境']).split():
        checks=read(folder/tag/'students.json')
        before=read(folder/tag/'opening.json')
        grade=data[tag].get('grade',2)
        for i,row in enumerate(before):
            path=row['school']
            stage,name=schools[path]
            answer=[c['course'][i] for c in checks]
            assert all(s['school']==path for s in answer)
            assert not set(row['known']).intersection(library['volumes'][path]['lessons'])
            counts=[len(d['basic'])for d in answer]
            assert counts==sorted(counts) and counts[-1]>=2, (tag,path,counts)
            known='、'.join(library['originals'][k]['title']for k in answer[-1]['basic'])
            lines.append([3 if stage==31 else stage,name,titles(stage)[grade],0,*counts,known])
    with (folder/'growth.csv').open('w',encoding='utf-8-sig') as f:
        table=csv.writer(f)
        table.writerow(['阶段','门路','境界','初始本门','第1月','第16月','第48月','第84月','第84月本门原术'])
        table.writerows(lines)
    print('各境修习样本',len(lines),'人次')

def snapshot():
    data={tag:load(tag)for names in sets.values()for tag in names.split()}
    assert not data['catalog']['issues'] and not data['knaves']['missed']
    course={}
    opening={}
    library=read(folder/'catalog/all.json')['volumes']
    for tag in sets['修炼'].split():
        info=read(folder/tag/'students.json')
        for row in read(folder/tag/'opening.json'):
            key=row['school']
            opening[key]=row['known']
            assert not set(opening[key]).intersection(library[key]['lessons']),key
        assert [s['month']for s in info]==[1,16,48,84]
        for student in info[-1]['course']:
            path=student['school']
            assert path not in course and len(set(student['basic']))>=2,(tag,path,student)
            course[path]=student['basic']
    assert set(course)=={k for n,v in books.items() if n not in (11,12)for k in v.split()}
    for tag in (sets['洞天']+' '+sets['兵器']).split():
        r=data[tag]
        assert r['id']!=r['other'] and r['paid']>0 and r['lost']>0 and r['ended'],tag
        assert r['frozen'] and r['parked']==0,tag
        if tag in sets['兵器'].split():
            assert r['count']>=1 and r['chain']==1 and len(r['releases'])==1,(tag,r)
            _,trigger=r['releases'][0].split()
            assert any(s.startswith(trigger+' ')for s in r['receipts']),tag
    for tag in sets['人口'].split():
        r=data[tag]
        if r.get('kept'):
            assert r['ready'] and r['body'] and r['lineage']
        else:
            record=read(folder/tag/'recalled.json')
            assert record['days']==720 and record['same']
            assert record['serial']==record['actual'] and record['skill'] in record['after']
            assert not any(record['diff'].values()) and len(record['after'])==record['count'],tag
    rows=data['formations']
    assert [r['lanes']for r in rows]==[1,4,8] and len({(r['checks'],r['positions'],r['paths'])for r in rows})==1
    assert [r['width']for r in data['brushes']['results']]==[1,4,8]
    for size in [10**6,10**8]:
        same=[r for r in data['ranges']['split']if r['count']==size]
        assert {x['parts']for x in same}=={1,10,1000} and len({x['expected']for x in same})==1
    assert data['ranges']['days']==720
    for item in data['returning']:
        assert item['ended'] and not item['again']
        assert (item['oldId']!=item['end'])==item['swap']
    moves=data['riders']['notes']
    assert {x['n']for x in moves}==set(range(6))
    assert all(x['started'] and x['accepted'] and x['loss']>0 and x['ended'] and x['shots']==1 for x in moves)
    assert data['corps']['everyoneFree'] and not data['corps']['solo']
    assert data['reborn']['original']==data['reborn']['restoredId'] and not data['reborn']['second']
    assert data['incense']['after']==data['incense']['loaded'] and not data['incense']['remote']
    assert data['board']['broken'] and data['board']['left']==data['board']['count']-1
    assert data['inscription']['away'] and data['ferry']['safeLanding']
    assert data['treatment']['treated']>data['treatment']['before']
    assert data['manuscripts']['unavailable'] and data['disarm']['recovered']
    assert data['workbench']['original']==data['workbench']['doll'] and data['workbench']['aim']==data['workbench']['moved']
    assert data['table']['asleep'] and not data['table']['repeat'] and not data['table']['expired']
    assert data['grove']['infant']==data['grove']['after'] and not data['grove']['repeat']
    assert data['forecast']['Revised'] and data['forecast']['survived']==1
    vein=data['veins']
    assert vein['shut']==vein['read']<vein['month']<=vein['restored']
    bond=data['bonds']
    assert bond['locked'] and bond['Delivered']==1 and bond['Paid']==bond['Quote'] and bond['after']==bond['total']
    assert not data['clause']['twice'] and data['clause']['Delivered']==0
    assert data['wing']['healthy'] and data['wing']['fragments'] and data['molt']['regrown']
    assert data['pack']['healed'] and data['litter']['pupilId']
    assert data['enrol']['ready'] and data['pupil']['after']>data['pupil']['knownCount']
    assert data['bells']['clean'] and data['bells']['paid']>0
    assert not data['familiar']['stolen'] and data['familiar']['gone'] and data['citadel']['collapsed']
    assert set(opening)==set(course)
    growth(data,read(folder/'catalog/all.json'))
    data['initial']=opening
    data['learned']=course
    return data

if __name__=='__main__':
    if len(sys.argv)>1:
        for name in sys.argv[1:]:
            print(sets[name])
    else:
        result=snapshot()
        (folder/'validation.json').write_text(json.dumps(result,ensure_ascii=False,indent=2))
        print('修习',len(result['learned']),'人，本门原术合计',sum(map(len,result['learned'].values())))
        print('两洞天与主图',len(sets['洞天'].split())+len(sets['兵器'].split()),'组，身份与所学',len(sets['人口'].split()),'组')
        print('已写入',folder/'validation.json')
