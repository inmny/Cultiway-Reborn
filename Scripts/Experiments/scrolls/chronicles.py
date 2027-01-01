"""逐一拿现行成品与开局实授对照。旧接法保留原片，原条件下再授新谱，不重选对手和随机数。"""
import collections,json,sys
from functools import lru_cache
from pathlib import Path
import bouts,duels,endurance
p=duels.p
reference=(Path(__file__).parent/'battles.txt').read_text().splitlines()
@lru_cache(1)
def books():
    import folio_book
    materials,world=folio_book.contents()
    pages=collections.defaultdict(set)
    for code,name in world.items():
        item=materials[name]
        pages[item['school']].add(code)
        for extra in item.get('also',[]):pages[extra].add(code)
    assert len(set().union(*pages.values()))==1454
    return pages
def outdated(data):
    return set().union(*(books()[who['school']].difference(who['verified']) for who in data['learned']))
def read(tag):
    return json.loads((p.out/tag/'duel.json').read_text())
def renew(indices=()):
    for i,source in enumerate(reference):
        if indices and i not in indices:continue
        original=read(source)
        missing=outdated(original)
        if not missing:continue
        yield source+('-line' if i==38 else '')+'-round'
def opening(tag,record):
    if not tag.endswith('-round'):return True
    before=read(reference[int(tag.split('-')[1])])
    if any(before[attr]!=record[attr]for attr in ('limit','scope','seed','tier')):return False
    def seats(d):return [(t['school'],t['health'],t['energy'])for t in d['learned']]
    return seats(before)==seats(record)

def complete(tag):
    import film
    path=p.out/tag
    if not (path/'duel.json').exists():return False
    record=read(tag)
    return record['frameNo']==len(record['sample']) and opening(tag,record) and not outdated(record) and film.available(path,0,record['frameNo'])
def draft(tag):
    assert tag.endswith('-round')
    src=duels.script(tag)
    # 首场若用满血开局，后来抽到的人物上限不一定相同。复录保留两人原来的实际气血，上限照录。
    first=read(reference[int(tag.split('-')[1])])
    if first['limit']!=0:return src
    a,b=first['learned']
    anchor='a.setHealth(limit==0?a.getMaxHealth():Math.Min(limit,a.getMaxHealth()));'
    assert src.count(anchor)==1
    if 'float Energy(ActorExtend p,int n)=>p.Base.getMana();'in src:
        mana='  a.setMana(a.getMaxMana());\n  var h='
        assert src.count(mana)==1
        src=src.replace(mana,f"""
      int entryMana=a==first?{int(a['energy'])}:{int(b['energy'])};
      Check(a.getMaxMana()>=entryMana,"不能按首场法力开局");
      a.setMana(entryMana);
      var h=""")
    return src.replace(anchor,f"""
      int entryHealth=a==first?{a['health']}:{b['health']};
      Check(a.getMaxHealth()>=entryHealth,"不能按首场气血开局");
      a.setHealth(entryHealth);
    """)
def status():
    import folio_book as shelf
    book,idx=shelf.contents()
    selected=list(renew())
    recorded=0
    for tag in selected:
        i=int(tag.split('-')[1])
        current=read(reference[i])
        ready=complete(tag)
        recorded+=int(ready)
        print(i,'已录' if ready else '待录','，'.join(book[idx[x]]['title']for x in sorted(outdated(current))))
    print('新谱再战共',len(selected),'组，已录',recorded,'组，待录',len(selected)-recorded,'组')
def deliver():
    import findings as f,folio_book as shelf
    book,idx=shelf.contents()
    sheets=[];skills=[];activities=[];rounds=[];finished=collections.Counter()
    known=set();actual=set();by_school=collections.defaultdict(set);schools=set()
    rematches={int(t.split('-')[1]):t for t in renew()}
    root=bouts.reel.parts/'19-合参斗法'/'sparring'
    for path in sorted(root.glob('*-duel.json')):
        meta=json.loads(path.read_text())
        i=meta['match'];tag=meta['source'];raw=read(tag)
        missing=outdated(raw)
        long=meta.get('alternate')=='healthy'
        changed=meta.get('alternate')=='round'
        section='改谱前' if missing else '满血场' if long else '新谱再战' if changed else '正片' if not meta['bonus']else'加录'
        assert not (missing and (changed or long)),tag
        if changed:
            assert tag==rematches[i]
            assert opening(tag,raw),tag
        if long:
            assert raw['limit']==0 and all(fighter['max']==fighter['health'] for fighter in raw['learned']),tag
        leg='满血场'if long else'正片'if not meta['alternate'] and not meta['bonus']else'复录'if changed else '加录'
        if leg!='加录':rounds.append((leg,i))
        finished[section,meta['status']if meta['status']in ('脱战','停手','未决')else'分胜负']+=1
        assert meta['frames']==raw['frameNo']==len(raw['sample'])
        assert all(q['actor']==r['unit']for q,r in zip(raw['learned'],meta['vs']))
        turns=meta['log']
        for slot,(fighter,team)in enumerate(zip(raw['learned'],meta['vs'])):
            hand=set(fighter['verified'])
            assert hand.issubset(fighter['skills'])
            own=books()[fighter['school']]
            present=own & hand
            name=team['title']
            spells=set(team['nativeCast'])
            assert spells<=hand
            cast=[e for e in turns if e['side']==slot]
            known.update(present)
            if not missing:
                actual.update(spells)
                by_school[fighter['school']].update(spells&own)
                if long:schools.add(fighter['school'])
            missing_names='、'.join(book[idx[e]]['title']for e in sorted(own-present))
            sheets.append([i+1,section,meta['status'],round(meta['duration'],2),'甲'if slot==0 else'乙',name,team['rank'],
                           team['health'],team['max'],team['left'],fighter['energy'],len(hand),len(own),len(present),missing_names,len(cast),len(spells),
                           '、'.join(team['learned']),'、'.join(team['used']),meta['seed'],tag,meta['file']])
            for e in cast:
                activities.append([meta['file'],i+1,section,name,e['at'],e['label'],'本门' if e['key']in hand else '其他',e['key']])
    assert all(sorted(i for l,i in rounds if l==expected)==list(range(50))for expected in ('正片','满血场'))
    assert sorted(i for l,i in rounds if l=='复录')==sorted(rematches)
    assert known==set(idx) and schools==set(books())
    for code,ref in idx.items():
        stem=book[ref]
        skills.append([f.schools[stem['school']],stem['title'],stem['group'],stem['use'],'已授','有出手'if code in actual else '未见出手',code])
    f.export('斗法开局所学与结果','场号 版本 终局 秒数 位置 门路 修为 开局 上限 收场 起手供力 实授数 本卷现行总数 确认现行数 接法已改的篇目 全部出手 本门不同招式 所学 实际出招 随机种子 试场 文件',sheets)
    f.export('斗法时间轴','文件 场号 版本 门路 秒数 出手 所属 编号',activities)
    f.export('现行全谱与自主出手','门路 术名 类别 入口 实授 自主斗法记录 法术编号',skills)
    print('所有现行门路',len(schools),'实授',len(known),'在现行场出过',len(actual&known),'结果',dict(finished))
    print('未见用本门招式的门路',[f.schools[k]for k in books()if not by_school[k]])
if __name__=='__main__':
    action,*args=sys.argv[1:]
    if action=='status':status()
    elif action=='deliver':deliver()
    elif action in ('take','fix','draft'):
        tags=list(renew(list(map(int,args))))
        if action=='draft':
            for tag in tags:(p.out/('round-'+tag.split('-')[1]+'.check')).write_text(p.camera_view(tag,draft(tag)))
        else:
            p.record.script=draft
            p.run(t for t in tags if action=='take' or not complete(t))
