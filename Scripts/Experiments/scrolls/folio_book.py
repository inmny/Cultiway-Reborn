"""以游戏里的术目、施放回执与成片共同生成离线影集。所有片段均为独立文件。"""
import argparse, collections, csv, json, os, re, shutil, subprocess
from functools import lru_cache
from pathlib import Path
import reel,motion_book
from appendix import banks

root=reel.p.record.root
output=reel.delivery
data=reel.p.catalog()
early=Path.home()/'Videos/Cultiway-诸天万法-六脉新形录'
volumes=data['volumes']
pages=data['originals']
schools=dict(reel.books_cn,start='开卷选映',joins='同修合参',sparring='自主斗法',obstacles='实地试招')
cover=['六脉合卷',*reel.sections]
headings={'short':'开卷十八式','long':'十九卷选映','pair':'重制前后','grades':'进阶与巨相','words':'同境异招','ranks':'各境同招',
    'duel':'自主斗法','field':'实地试招','joint':'合参对照',
    'past_pair':'前录对照','past_grades':'前录进阶','past_words':'前录词条','past_ranks':'前录各境'}
entry={'Combat':'战斗','Combat, World':'世界与战斗','World':'世界操作',None:'持械战技'}
trigger={'Damage':'造成实伤','Blocked':'成功格挡','Pulled':'牵动对手','Intercepted':'成功拦截','Healed':'实际疗伤',
         'Ground':'触地','StatusApplied':'状态生效','ResourceRestored':'实际补入','ResourceDrained':'实际取走',
         'Arrived':'抵达','Gone':'消散','WardPlaced':'护持生效','ObjectContact':'接触实物'}
actions={**trigger,'Released':'释放','Actor':'碰到人','Interrupted':'中断','Expired':'收势','TileChanged':'改动地块',
         'Reflected':'反射','StatusCleared':'解除状态','Ignited':'点燃','Extinguished':'灭火','Grown':'催生','断边存档':'断边存档',
         'Braked':'止步','Obstacle':'遇阻','AreaEntered':'入阵','AreaExited':'离阵','Repaired':'修复','Constructed':'成形','Gone':'退场'}
extra={key:[i for g,roster in banks().items() if g!='rivers' for k,i in roster if k==key] for key,n in reel.stage_of.items() if n>=17}
old_schools=list(reel.p.shoot.schools)
order=list(reel.stage_of)+['start','joins','obstacles','sparring']+old_schools
guide_file=Path(__file__).with_name('guides.txt')
hints={key:captions.split('|') for key,captions in (line.split(' ',1) for line in guide_file.read_text().splitlines() if line)}
assert set(hints)==set(volumes)
verses={(k,name):note for k,name,note in (line.split(' ',2)for line in (guide_file.parent/'verses.txt').read_text().splitlines()if line)}
assert len(verses)==len(set(verses.values()))==293

def spell(key):return pages[key]['title']
def ground(q):
    if q.get('condition')=='Displaced':return '牵到落点' if q['when']=='Pulled'else '击退收脚'
    if q.get('condition')=='Wound':return '受伤时的脚下'
    return trigger.get(q['when'],q['when'])
def traits(values):return [reel.terms.get(t,t) for t in values]
def article(name,section,k,title,group,original='',note=None,**fields):
    return dict(key=name,section=section,school=k,title=title,group=group,base=original,note=note or '',clips={},**fields)
def memberships():
    routes=collections.defaultdict(list)
    for school,v in volumes.items():
        for key in v['lessons']:routes[key].append(school)
    # 一个编号只留一段原片。游戏的通用课目和本卷授术分别保留入口。
    for part in motion_book.actual().get('common',[]):
        for key in part:
            if 'common'not in routes[key]:routes[key].append('common')
    return routes

def contents():
    taught=memberships()
    # 入口去重。共用的术保留全部出处，但同一录像只列一次。
    records={}
    by_id={}
    for k in list(reel.stage_of)+old_schools:
        s=reel.stage_of.get(k,0)
        book=volumes.get(k,{})
        for item in extra[k] if k in extra else book['lessons']:
            info=pages[item]
            n=k+'/'+item.split('.')[-1]
            assert item not in by_id and n not in records,(k,item)
            by_id[item]=n
            refs=[q for q in taught[item] if q!=k]
            records[n]=article(n,s,k,spell(item),'原术' if item.startswith('v4.') else '战技',item,info.get('note'),
                also=refs,other=[schools[q]for q in refs],use=entry[info.get('channel')],traits=traits(info.get('traits',[])))
            motion_book.establish(item,records[n])
        offset=0
        for j,f in enumerate(book.get('forms',[])):
            if 'id' in f:
                key=f['id'];b=f['basis'];events=f.get('links') or []
                kind='旁支'if f['extra']else '巨相' if f['level']==len(reel.level_names(k))-1 else '进阶'
                words=traits(f.get('traits',[]))
                count=f.get('parts',1)
            else:
                arm=book['joins'][j]
                key=arm['key'];b=arm['first'];kind='接招';words=[];count=1
                events=[dict(when=arm['when'],next=arm['second'])]
            n=k+'/form%02d'%j
            assert key not in by_id and n not in records
            by_id[key]=n
            steps=[]
            for v in events:
                dest=v['next']
                steps.append(dict(on=ground(v),key=dest,after=v.get('after') or 0,
                   name=spell(dest),need=v.get('need') or 0))
            note=''
            if kind=='进阶':note=verses[k,f['title']]
            if kind=='巨相':note=hints[k][0]
            if kind=='旁支':
                offset+=1
                note=hints[k][offset]
            if kind=='接招':note=hints[k][0 if j==len(book['joins'])-1 else j+1]
            records[n]=article(n,s,k,f['title'],kind,b,note=note,use=entry[pages[b].get('channel')],traits=words,
                gate=reel.level_names(k)[f['level']],method=spell(b),parts=count,steps=steps)
    assert all(q.get('note')for q in records.values()),'逐招看点缺失'
    return records,by_id
@lru_cache(64)
def receipt(src):
    file=reel.p.out/src/'proof.json'
    if file.is_file():return json.loads(file.read_text())
    if src.startswith('signal-'):
        r=json.loads((file.parent/'signal.json').read_text())
        return [dict(start=0,marks=r['reports'],paid=r['paid'])]
    return []
def moment(t):return max(0,round(t*1000))
def sampling(v,row):
    marks=[]
    seen=set()
    import outcomes
    edition='pre' if v.get('src','').startswith(('pre-','interruption-')) else 'post'
    if row.get("history") and row.get("piece"):
        # 两门分开计，右侧抢先释放时也不挪用它的离手时刻给左侧。
        for use in row["history"]:
            if not use["use"]:marks.append((moment(use["clock"]),spell(use["code"])+"受阻"))
        for hit in row["marks"]:
            key=hit["action"].removeprefix("V4 ").split(" ·")[0]
            if key not in ("Released","Damage","StatusCleared","Intercepted","Pulled","Arrived","ResourceDrained","Obstacle","Interrupted","StatusApplied"):continue
            cue=spell(hit["id"])+" · "+actions[key]
            if row.get('piece')=='image'and key=='Damage':
                if hit['id']==row['reply']:cue='余劲及身' if hit['target']==row['actor']else'影身受刀'
                elif hit['target']==row['victim']:cue=spell(hit['id'])+' · 扰敌'
            if cue not in seen:
                marks.append((moment(hit["t"]),cue))
                seen.add(cue)
        return sorted(marks)
    receipt=outcomes.events(row,edition)
    for e in row.get('actions',[]):
        if not isinstance(e,dict)or 't'not in e:continue
        tag={'Released':'持械发力','Contact':'兵器接触','Completed':'归还动作','Interrupted':'招式中断'}.get(e.get('kind'))
        if e.get('contact')=='World':tag='触及地物'
        if not tag or tag in seen:continue
        marks.append((moment(e['t']),tag));seen.add(tag)
    for q in row.get('marks',[]):
        tag=q['action'].removeprefix('V4 ').split(' ·')[0]
        if tag=='接续受理' and receipt:name='后招受理'
        elif tag in ('接续取消','接续拒绝'):name='未接出 · '+q['action'].split(' · ')[-1]
        elif tag=='Released'and receipt and q['t']==receipt[2] and row.get('follow'):continue
        else:name=actions.get(tag)
        if not name or name in seen or q['t']<0:continue
        marks.append((moment(q['t']),name));seen.add(name)
    if receipt and receipt[2] is not None:
        name=pages.get(receipt[0],{}).get('title','后招')
        marks.append((moment(receipt[2]),'接出'+name))
        if receipt[3]:
            what,t=receipt[3]
            marks.append((moment(t),'后招'+actions[what]))
    if row.get('traded'):marks.append((moment(next(m['t']for m in row['marks']if 'Arrived'in m['action'])),f"原人回生 · 代承 {row['traded']} 岁"))
    if len(row.get('receipts')or[])==2 and isinstance(row['receipts'][0],dict)and 'ownPay'in row['receipts'][0]:
        first,last=row['receipts']
        marks.append((moment(last['time']),"核验货品 · 落封"if last["Certified"]else f"作保者 {first['ownPay']} → {last['ownPay']} 金"))
    if row.get('product',0)>0:marks.append((moment(row['product']),'造物异象散尽'))
    if not marks and v.get('released') is not None:marks.append((moment(v['released']),'释放'))
    for attempt in row.get('stepsIn',[]):
        at=moment(attempt['at'])
        line=(at,'来敌引风步受理'if attempt['accepted']else '来敌身法受阻')
        if line not in marks:marks.append(line)
    for t,label in v.get('extraEvents',[]):
        if 0<=t<(v['stop']-v['start'])/20+.05:
            marks.append((moment(t),label))
    return sorted(marks)
def trace_seats(row):
    """保留同拍多席、同席多次接触的实际次序，收势未触人时不额外编一记命中。"""
    seats=collections.defaultdict(list)
    width=row['watching'][0]['length']
    for event in row['marks']:
        kind,sep,slot=event['action'].removeprefix('V4 ').partition(' · ')
        if not sep or not slot.isdecimal() or int(slot)>=width:continue
        title={'Released':'离手','Blocked':'受阻','Actor':'触身','Interrupted':'中断'}.get(kind)
        if not title:continue
        key=(moment(event['t']),title)
        if int(slot)+1 not in seats[key]:seats[key].append(int(slot)+1)
    return [(at,word+'　'+ '、'.join(map(str,seats[at,word]))+' 号') for at,word in sorted(seats)]
def detail(v,mode):
    import tally
    row=next((r for r in receipt(v['src']) if r.get('start')==v['start'] and r.get('id',v['id'])==v['id']),{})
    aside=v.get('aside') or row.get('outcome') or ''
    if row.get('bridgeTiles'):aside='铺出桥面 '+str(row['bridgeTiles'])+' 格'
    summary=tally.caption(row,'pre' if v['src'].startswith('pre-')else 'post') if mode in ('ranks','words','grades','pair')else ''
    return dict(label=v['label'],aside=aside,stop=v['stop']-v['start'],events=sampling(v,row),block=v.get('blocked'),
                **({'seats':trace_seats(row)} if v['src'].startswith('court-') and row.get('watching') else {}),
                **({'effects':summary} if summary else {}))
def landmarks(samples,story):
    """按视频帧定位整场气血变化。进场气血只作起点，不算一次受击。"""
    picks=[]
    first=last=None
    for i,row in enumerate(samples):
        current=row['hp']if 'hp' in row else (row['left'],row['right'])
        if i and current!=previous:
            if first is None and any(a<b for a,b in zip(current,previous)):first=i
            last=i
        previous=current
    if first is not None:picks.append((50*first,'首次损血'))
    if story:picks.append((max(at for at,_,_ in story),'最后出招'))
    if last is not None:picks.append((50*last,'末次气血变化'))
    return sorted(picks)

def simultaneous(raw,record,giants):
    shots=collections.defaultdict(dict)
    for e in record['log']:
        if e['key']not in giants or not 0<=e['at']<record['duration']:continue
        side=raw['learned'][e['side']].get('side',e['side'])
        shots[moment(e['at'])].setdefault(side,e['label'])
    return [(at,' · '.join(side[k]for k in sorted(side)))for at,side in sorted(shots.items())if len(side)>1]

def duel(book,m,stem,giants):
    team=m['vs']
    table=[]
    for i,r in enumerate(team):
        own=[e['label']for e in m['log']if e['side']==i and e['key']in r['nativeCast']]
        table.append(dict(key=r['key'],name=r['title'],rank=r['rank'],learned=r['learned'],all=r['used'],used=list(dict.fromkeys(own)),
            max=r['max'],hp=r['health'],supply=r.get('supply'),weapon=r.get('imprint'),pledges=r.get('pledges'),left=r.get('left')))
    scores=['甲','乙']
    if m['match']==38 and m.get('alternate'):scores[1]+=' · '+next((v.removeprefix('领队携')for v in m['scenario']if v.startswith('领队携')),'枪')
    timeline=[(moment(v['at']),v['side'],v['label']) for v in m['log'] if 0<=v['at']<m['duration']]
    summary=[m['setup'],*m.get('scenario',[])]
    post=m.get('alternate','').endswith('-line')
    healthy=m.get('alternate')=='healthy'
    import chronicles
    now=m.get('alternate')=='round'
    raw=chronicles.read(m['source'])
    for person,initial in zip(table,raw['learned']):
        if 'energy'in initial:person['energy']=round(initial['energy'],2)
    early=chronicles.outdated(raw)
    assert not (early and (healthy or now))
    lens='满血再战' if healthy else '新谱再战' if now else '计入同伴支援' if post else '支援调整前' if m['match']==38 else ''
    formation=m.get('alternate')=='assembly'
    if formation:
        assert not early and len(m['places'])==len(team)>2 and all(len(path)==m['frames']for path in m['places'])
        lens='合阵'
    if early:lens='改谱前'+(' · '+lens if lens else '')
    if m['match']==38 and not any(v.startswith('领队携')for v in summary):summary.append('领队携长枪')
    item=article(stem,19,m['school'],m['title'],'斗法',team=table,setup=summary,match=m['match']+1,verdict=m['status'],
        caption=lens,healthy=healthy,revised=now,prior=bool(early),wide='-wide-'in m['source'],bonus=bool(m.get('bonus')),series=scores,story=timeline,seed=m['seed'],
        occurrences=[(v['key'],moment(v['at']),v['side']if not early and not formation
                      and v['key']in team[v['side']]['nativeCast']else None)
                     for v in m['log'] if 0<=v['at']<m['duration']])
    item['landmarks']=landmarks(raw['sample'],timeline)
    clashes=simultaneous(raw,m,giants)
    if clashes:
        item['clashes']=clashes
        item['landmarks'].append((clashes[0][0],'巨相同起'))
        item['landmarks'].sort()
    if formation:item['places']=m['places']
    book[stem]=item
    return item
def connect(book,one,two):
    if one==two or one not in book or two not in book:return
    for a,b in ((one,two),(two,one)):
        group=book[a].setdefault('related',[])
        if b not in group:group.append(b)

def fieldnote(clean,m):
    if clean.startswith('同位三稿-'):
        return '按本轮改画的先后顺序看三次取景。镜位、站位、术式与修为一致。左为初稿，中为第一次改画，右为按层重排。点关联术名可看定稿与重制前的两版对照。'
    if clean.startswith('witness_'):
        return '两边都用重制前的同一本接招谱，机位与初始间距相同，对手个体不同。这次有逐击结算记录，左格的前招只碰到了人，右格前招扣了血才接起后招。'
    if clean.startswith('touch_'):
        return '每一行用同一招、同一组词条在原位重试，两场的对手个体不同。左格碰到了人，逐帧未见扣血，后招未出。右格在前招实伤结算后接出。左格没有单次结算记录，无法判断零扣血的具体原因。'
    if clean=='reflect':
        return '洞天里两人按同一位置出手。上排左格火球撞镜，右格火球晚来，镜散后伤及立镜者。下排四道剑锋撞上冰镜，左格连续录制，右格存读两次。存读暂停期间当地没有过时，画面按当地时钟接回。'
    if clean.startswith('court_'):
        return '左格不设屏。中格和右格在同场、同一列法体前偏置或正置灵屏。注意前面离手或被截的法体，和来不及出手的席位。总伤按实战入账。'
    if clean.startswith('ward_'):
        danger=spell('v4.fireball' if clean.endswith(('refract','rebound_scale'))else 'v4.spirit_blade')
        count=len(m['shots'])
        ranks='金丹来攻。'if count==3 else '上排金丹，下排化神。'
        if count==9:
            ranks='上排金丹来攻。中、下两排同为化神来攻。'
            if '正骑士守' in m['shots'][-1]['label']:
                ranks+='中排由苍穹骑士守，末排换成正骑士。'
            else:
                ranks+='末排守方开局魔力只够施法一次，余力看结束时的实数。'
        if count==12:
            return '三名来敌在场，用'+danger+'。上中下三排分别正挡、侧挡和背挡。每排先是金丹一剑与三剑，再换化神。侧挡仍可能拦住斜来的那一剑。护力在两次触身之间也会恢复，最后一剑可能既破护身又伤人。'
        if count==8:
            return ranks+'三人都在场，先看一人用'+danger+'，再看三人错时来攻。两两对照正挡和转开。偏开仍可能拦住斜来的一剑。实伤与护身吸收分开算，护力在两次碰撞之间也会逐渐恢复。'
        return ranks+'三名守岸人都在场。每排前两格仅正中一人用'+danger+'，换挡面朝向。末格三人错时出手。身挡是碰到本人后才被护住。实伤只算来招，反照另记它返回后碰到的人。'
    if not clean.startswith('link_'):return ''
    three=len(m['shots'])==3
    if m['shots'][0]['label'].startswith('调整前'):
        return '左侧记录本轮调整接法前的实录，中间保留同一个独靶和站位，右侧再让两人守在原来的落区。题签里的触身与实伤只算后招。'
    if len(m['shots'])==6:
        return '上排依次试一人、三人、两人从阵外直入。下排先走两侧，再比较同一条斜路提早和推迟半秒动身。来人有机会先被折返的罡风扫开。题签只记卷云罡的实效。'
    if len(m['shots'])==4:
        return '上排为独靶与近旁协防。下排两人各用一次引风步试图穿过。左格迎着来势，右格等前招过去再从两侧入阵。身法会受阻，能接到哪一手取决于当时的位置。'
    if three:return '一人独在阵前，两人近旁协防，最后一格让另外两人从阵外尝试引风步。人物按实际位置受力。题签只统计后招，未触人时可在时间线上核对它是否已经出手。'
    return '同一前招，一人独当与另两人在场。题签只列后招的触身或实效，前招的伤势没有算进来。'

def add_movies(book,by_id,allow_partial):
    giants={k for k,v in by_id.items()if book[v]['group']=='巨相'}
    missing=[]
    with (Path(__file__).parent/'watch_notes.csv').open(encoding='utf-8-sig')as f:
        notes={r['条目']:r['看点'] for r in csv.DictReader(f)}
    for file in sorted(reel.parts.rglob('*.json')):
        m=json.loads(file.read_text())
        k=m['school'];mode=m['mode'];path=m['file']
        if not (output/path).exists():missing.append(path);continue
        clean=Path(path).name.removesuffix('-'+mode+'.mp4')
        n=k+'/'+clean
        if mode=='duel':item=duel(book,m,n,giants)
        elif mode in ('field','joint','grades'):
            group={'field':'试招','joint':'合参','grades':'全卷'}[mode]
            label=m['title'] if mode!='grades'else schools[k]+' · '+m['title']
            item=book[n]=article(n,m['section'],k,label,group,note=notes.get(clean,'')or fieldnote(clean,m))
            if mode!='grades':
                for shot in m['shots']:
                    row=next((e for e in receipt(shot['src'])if e.get('start')==shot['start']and e.get('id',shot['id'])==shot['id']),{})
                    for code in [shot['id'],row.get('basis'),row.get('aid'),row.get('reply')]:
                        other=by_id.get(code)
                        if not other:continue
                        connect(book,n,other)
                        for step in book[other].get('steps',[]):
                            connect(book,n,by_id.get(step['key']))
                for probe in (clean,clean.removeprefix('breach_'),clean.removeprefix('avatar_')):
                    connect(book,n,by_id.get('v4.'+probe))
        elif mode=='pair':
            key=m['shots'][-1]['id']
            if key not in by_id and allow_partial:continue
            n=by_id[key]
            item=book[n]
        else:
            key=m['shots'][0 if mode=='words' else -1]['id']
            if key not in by_id and allow_partial:continue
            n=by_id[key]
            item=book[n]
        if mode in item['clips']:raise RuntimeError((file,n,mode))
        if mode=='words':
            # 候选词条和实拍词条分开。回到同一格的真实组合才算一次匹配。
            fixed=item['group'] in ('巨相','进阶','旁支')
            item['recorded']=[(item.get('traits') or []) if fixed and n==0 else traits(q.get('words') or [])
                              for n,q in enumerate(m['shots'])]
        item['clips'][mode]=dict(file=path,mode=mode,rank=m.get('level'),size=m['size'],cols=m.get('cols',1),
            frames=m['total'],title=m['kind'],actors=[detail(q,mode)for q in m['shots']])
    if missing and not allow_partial:raise RuntimeError(('成片不存在',missing[:5]))


def library(records,by_id,copy):
    if not (early/'timeline.json').is_file():return
    bank='00-六脉前录'
    if copy:(output/bank).mkdir(exist_ok=True,parents=True)
    for name,r in json.loads((early/'timeline.json').read_text()).items():
        if not name.endswith(('-pair.mp4','-tier.mp4','-mix.mp4')):continue
        old=r['clips'];k=old[0]['school'];mode={'mix':'words','tier':'ranks',None:'pair'}[r.get('mode')]
        if r.get('key')in old_schools:
            mode='grades';n=k+'/main'
            item=records.setdefault(n,article(n,0,k,schools[k]+' · 各境所学','全卷'))
        else:
            item=records[by_id[old[0]['basis']]]
            assert not item['section'],(name,item['title'])
        track=[]
        for i,q in enumerate(old):
            caption=(('上轮重制前','上轮重制后')[i] if mode=='pair'else re.sub(' +',' · ',q['caption']))
            track.append(dict(label=caption,stop=q['frameNo']-q['start'],aside='',events=sampling(q,q)))
        path=bank+'/'+name
        if copy:
            original=early/name;target=output/path
            if not target.exists() or target.stat().st_size!=original.stat().st_size:shutil.copyfile(original,target)
        mode='past_'+mode
        item['clips'][mode]=dict(file=path,mode=mode,prior=True,rank=None,size=[640*r['cols'],360*((len(old)+r['cols']-1)//r['cols'])],
            cols=r['cols'],frames=r['frames'],title='六脉前录',actors=track)
def arrange(book,ids):
    # 同源招式互相可查。若斗法用到它，可以直跳交手当时。
    historic=reel.p.out/'first-grounds.json'
    if historic.is_file():
        for code,line in json.loads(historic.read_text())['volumes'].items():
            for j,form in enumerate(line['forms']):
                if form.get('id'):ids.setdefault(form['id'],code+'/form%02d'%j)
    for x in book.values():
        if not x['clips']:continue
        if x['base'] and ids.get(x['base'])!=x['key']:x['parent']=ids.get(x['base'])
        if x['group']=='全卷' and x['school'] in volumes:
            x['note']=hints[x['school']][0]
        for s in x.get('steps',[]):
            if s.get('key')in ids:s['page']=ids[s['key']]
        for action,at,actor in x.pop('occurrences',[]):
            if action in ids:
                target=book[ids[action]]
                target.setdefault('duels',{}).setdefault(x['key'],at)
                x.setdefault('seen',{}).setdefault(target['key'],at)
                if actor is not None:
                    # 只取现谱中本人确实学会并自己选出的招式。满血优先，其次取最早出手的一场。
                    scene=target.get('demonstration')
                    if scene is None or (not x['healthy'],at)<(not book[scene[0]]['healthy'],scene[1]):
                        target['demonstration']=(x['key'],at,actor)
    return [x for x in book.values() if x['clips']]
def file_size(path):
    return path.stat().st_size if path.is_file() else -1
def segment(row,cut):
    if row.get('program'):return cut.get('start','records')
    if row['group']=='斗法' and 'rounds'in cut:
        # 阵战与选映同册。其余按场号分，初局、同开局改谱和满血场放在一起。
        if 'places'in row:return 'records'
        return next(name for last,name in cut['rounds'] if row['match']<=last)
    if row['group']=='斗法'and not row.get('healthy')and 'battles'in cut:return cut['battles']
    if row.get('healthy'):
        return next((name for through,name in cut.get('fights',[]) if row['match']<=through),'endurance')
    if row['section']in(0,19):return 'records'
    return next((name for through,name in cut.get('pages',[]) if row['section']<=through),'lessons')
def reference(r,group):
    # 其他分册只收姓名、接法与跳转所必需的资料，不在本页额外载入别卷的帧。
    info={k:r[k]for k in ('key','section','title','group','school','parent','match','caption',
      'healthy','revised','prior','bonus','setup','clashes','traits','demonstration','recorded','motion','gate','method','other','also','use')if r.get(k)!=None}
    info['collection']=group
    info['movies']=list(r['clips'])
    if 'team'in r:
        info['duration']=r['clips']['duel']['frames']
        info['actors']=[p['name'] for p in r['team']]
    return info
def test_rows(name):
    path=output/'复验'/(name+'.csv')
    if not path.is_file():return []
    with path.open(encoding='utf-8-sig',newline='')as file:return list(csv.DictReader(file))

def checks():
    trials=test_rows('同场并行与汇总人口')
    denizens=test_rows('回城与在场')
    chambers=test_rows('活动洞天与停钟旁界')
    block=test_rows('出手前的反制')
    if not all((trials,denizens,chambers,block)):return
    lines=[]
    for key in sorted(set(int(v['发起人数'])for v in trials)):
        cast=[v for v in trials if int(v['发起人数'])==key]
        parallel={int(v['并发上限'])for v in cast if v['并发上限'].isdigit() and int(v['同时采样峰值']or 0)>0}
        if parallel!={1,4,8}or not any(int(v['汇总人口'])==100000000 for v in cast):return
        fields=('出手次数','伤害回执','起手总耗','总损血')
        assert len({tuple(s[n]for n in fields)for s in cast})==1
        assert all(int(s[n])==0 for s in cast for n in ('残留施放','未交画稿','残留法域'))
        times=[float(v['最后活动时刻秒'])for v in cast]
        lines.append([key,*(int(float(cast[0][n]))for n in fields),min(times),max(times)])
    days,={v['快进天数']for v in denizens}
    returns=sum(v['二次唤回']=='仍是同一人'for v in denizens)
    fixed=sum(v['处理']=='留场保真身'and v['二次唤回']=='在场'for v in denizens)
    assert fixed+returns==len(denizens)
    assert all(v['旁界时钟']=='停钟' and not float(v['主图损血']or 0) for v in chambers)
    ended=sum(v['结果']=='已收势'for v in chambers)
    refused=[v['术名']for v in chambers if v['结果']=='未受理'and not float(v['起手耗'])]
    assert ended+len(refused)==len(chambers)
    assert all(v['封术']=='封术生效' and not float(v['封术时发起花费']) and not float(v['封术时发起损血'])
               and v['解封']=='解除后受理并收势'for v in block)
    across=test_rows('重启后的洞天追招')
    books=test_rows('重启后的师徒与藏书')
    per_version=[q for q in test_rows('各轮中位数')if q['场次']=='八道齐出 · 六十四人']
    costs=[]
    if len(per_version)==3:
        assert len({tuple(q[k]for k in ('出手次数','起手总耗','伤害回执','总损血'))for q in per_version})==1
        costs=[[q['批次'].split(' · ')[-1],q['战场中位毫秒'],q['战场95分位毫秒'],q['画笔最慢毫秒']]
               for q in per_version]
    return dict(casts=lines,costs=costs,days=days,returns=returns,fixed=fixed,ended=ended,refused=refused,block=len(block),
                flights=sum(v['方式']=='重新启动'for v in across),books=len(books))

def capture_meter(prefix='同帧录像'):
    read=test_rows
    rows=read(prefix+'计时')
    checks=read(prefix+'按门路复核')
    if not rows or not checks:return None
    def sums(label):
        return [sum(float(t[field])for t in checks if t['方式']==label)
                for field in ('净耗','释放次数','人物接触','伤害回执','初始气血不同')]
    measurement=sums(rows[0]['方式'])
    assert measurement[-1]==0 and all(sums(r['方式'])==measurement for r in rows)
    assert len({(r['实录帧数'],r['镜头数'])for r in rows})==1
    delta=[r for r in read(prefix+'回执差异') if r['方式']==rows[-1]['方式']]
    diff=[abs(int(t['逐图扣血'])-int(t['本次扣血'])) for t in delta]
    matched=[r for r in read(prefix+'逐格触点') if r['方式']==rows[-1]['方式']]
    moves=None
    if matched and len(matched)==int(rows[0]['镜头数']):
        moves=dict(other=sum(r['回执过程相符']=='0'for r in matched),
                   floor=sum(r['地块批回执相符']=='0'for r in matched),
                   point=sum(r['原终点地类']!=r['本次终点地类']for r in matched))
        if '起手不同冰格' in matched[0]:
            moves.update(
                iceStart=sum(int(r['起手不同冰格'])>0 for r in matched),
                iceEnd=sum(int(r['收势不同冰格'])>0 for r in matched),
                peakIce=max(int(r['收势不同冰格']) for r in matched))
            replay=read('不取帧复演逐格触点')
            if replay:
                moves.update(dry=len(replay),
                    dryLoss=sum(r['首次总扣血']!=r['再试总扣血'] for r in replay),
                    dryIce=sum(int(r['收势不同冰格'])>0 for r in replay))
    return dict(frames=rows[0]['实录帧数'],moves=moves,net=int(measurement[0]),scenes=rows[0]['镜头数'],releases=int(measurement[1]),
        changed=sum(n>0 for n in diff),change=max(diff,default=0),
        parallel=round(float(rows[-2]['整批秒数'])/float(rows[-1]['整批秒数']),2),
        touches=int(measurement[2]),damage=int(measurement[3]),tests=[
            [r['方式'],r['整批秒数'],r['相对逐图倍数'],round(float(r['连同归档兆字节']))]for r in rows])

def bundle(book,subset=None,proxy=None,short=False,links=None,cut=None):
    """便携版的目录与原片使用相同的时间和编号。只在转码后换路径。"""
    chosen=[];refs=[]
    index=cut or {}
    roads=index.get('links',{})
    for r in book:
        group=segment(r,index)
        if not subset or group in subset:
            chosen.append(json.loads(json.dumps(r,ensure_ascii=False)))
        elif group in roads:
            refs.append(reference(r,group))
    props=dict(volumes=cover,schools=schools,order=order,types=headings,small=short,
        checks=checks(),recording=capture_meter(),seated=capture_meter("同档录像"),library=roads,current=subset[0]if subset else '',refs=refs,links=links or {},entries=chosen)
    total=0;files={}
    for row in chosen:
        for video in row['clips'].values():
            path=video['file']
            if proxy:
                new='v/'+str(len(files)+1)+'.mp4'
                dest=proxy/path
                assert file_size(dest)>0,dest
                files[new]=str(dest)
                total+=file_size(dest)
                video['file']=new
    return props,files,total
def gather(rows,files,folder):
    # 便携版只合放小片段。视频本身不拼接，目录仍能直接定位到完整的独立片段。
    folder.mkdir(parents=True,exist_ok=True)
    collected={}
    batch=bytearray()
    number=0
    def commit():
        nonlocal number
        if not batch:return
        where=f'v/part{number:03}.bin'
        target=folder/('part%03d.bin'%number)
        target.write_bytes(batch)
        collected[where]=str(target)
        batch.clear();number+=1
    for r in rows:
        for v in r['clips'].values():
            name=v['file'];source=Path(files[name])
            if v['mode']in ('duel','short','long'):
                collected[name]=str(source);continue
            size=source.stat().st_size
            if len(batch)+size>6*2**20:commit()
            v['offset']=len(batch);v['bytes']=size
            v['file']=f'v/part{number:03}.bin'
            batch.extend(source.read_bytes())
    commit()
    assert len(collected)<=255,len(collected)
    return collected

def catalog(partial=False,keep=False):
    a,b=contents()
    add_movies(a,b,partial)
    library(a,b,keep)
    result=arrange(a,b)
    if not partial:
        for ref,r in a.items():
            expected={'原术':{'pair','words','ranks'},'战技':{'pair','words','ranks'},'接招':{'pair','ranks','words'},
                '巨相':{'pair','words'},'旁支':{'pair','words','ranks'},'进阶':{'pair','words','ranks'},'全卷':{'grades'},'试招':{'field'},'合参':{'joint'},'斗法':{'duel'}}[r['group']]
            if not r['section'] and r['group']in ('原术','全卷') and (early/'timeline.json').is_file():
                expected|={'past_'+key for key in expected}
            assert set(r['clips'])==expected, (ref,r['title'],set(r['clips']),expected)
        assert all(any(q['group']=='全卷' and q['school']==k for q in result) for k in list(volumes)), '缺各境所学'
    return result
def summary(book):
    return dict(entries=dict(collections.Counter(i['group']for i in book)),
        films=dict(collections.Counter(k for i in book for k in i['clips'])),
        seconds=round(sum(c['frames']for i in book for c in i['clips'].values())/20,2))
def pack(data,destination):
    page=(Path(__file__).parent/'shelf.template').read_text()
    encoded=json.dumps(data,ensure_ascii=False,separators=(',',':')).replace('<','\\u003c').replace('&','\\u0026')
    part=data.get('current')
    if part and part!='records':
        from html import escape
        title=escape(data['library'][part]['title'])
        page=page.replace('<title>诸天万法 · 观法录</title>',f'<title>诸天万法 · {title}</title>')
    html=page.replace('/*MATERIALS*/{}',encoded)
    assert encoded in html
    destination.parent.mkdir(exist_ok=True,parents=True)
    temp=destination.with_suffix('.tmp')
    temp.write_text(html)
    temp.replace(destination)
    print(destination,file_size(destination),summary(data['entries']))
def write_index(records,booklet):
    with (booklet/'术目与实录.csv').open('w',newline='',encoding='utf-8-sig')as f:
        w=csv.writer(f)
        w.writerow(['卷','门路','名称','类别','原术','用途','首授','词条','后招条件','说明',*headings.values()])
        for r in records:
            w.writerow([cover[r['section']],schools[r['school']],r['title'],r['group'],r.get('method',''),r.get('use',''),
                r.get('gate',''),'、'.join(r.get('traits',[])),'，'.join(t['on']+'接'+t['name']for t in r.get('steps',[])),r.get('note',''),
                *(r['clips'].get(k,{}).get('file','')for k in headings)])
def special(records,partial):
    # 选映用片段切点回到当时的原镜。题签、术名和词条从同一版节目单取。
    choices={movie['file']:(r['key'],movie)for r in records for movie in r['clips'].values()}
    intro=article('start/program',19,'start','诸天万法 · 选映','选映',program=True)
    def number(value):
        m,s=re.fullmatch(r'(\d+)分(\d+\.\d+)秒',value).groups()
        return int(m)*1200+round(float(s)*20)
    for mode,name in [('short','开卷十八式'),('long','诸天万法 · 十九卷选映')]:
        video=output/(name+'.mp4')
        csvfile=video.with_suffix('.csv')
        if not (video.is_file()and csvfile.is_file()):continue
        chapters=[]
        frames=0
        with csvfile.open(encoding='utf-8-sig')as stream:
            for line in csv.DictReader(stream):
                first,last=map(number,line['起止时刻'].split(' — '))
                assert first==frames and last>first
                frames=last
                if line['原片']not in choices and partial:continue
                key,movie=choices[line['原片']]
                if not partial:assert last-first==movie['frames'],line['原片']
                chapters.append(dict(at=first*50,stop=last*50,entry=key,mode=movie['mode'],title=line['术名'],
                   caption=line['看点'],school=line['门路'],lesson=line['片段']))
        if not chapters:continue
        intro['clips'][mode]=dict(file=video.name,mode=mode,frames=frames,size=[1920,1080],cols=1,title=headings[mode],
                rank=None,actors=[],parts=chapters)
    if intro['clips']:records.insert(0,intro)

def main():
    p=argparse.ArgumentParser()
    p.add_argument('dest',type=Path,nargs='?',default=output)
    p.add_argument('--partial',action='store_true')
    p.add_argument('--brief',action='store_true')
    p.add_argument('--proxy',type=Path)
    p.add_argument('--gather',action='store_true')
    p.add_argument('--volume',default='all')
    p.add_argument('--layout',type=Path)
    p.add_argument('--link',action='append',default=[])
    a=p.parse_args()
    rows=catalog(a.partial,not a.brief)
    special(rows,a.partial)
    if a.brief:print(summary(rows));return
    links=dict(e.split('=',1) for e in a.link)
    data,files,size=bundle(rows,None if a.volume=='all'else [a.volume],a.proxy,bool(a.proxy),links,
                           json.loads(a.layout.read_text()) if a.layout else {})
    if not data['entries']:raise ValueError('当前分册无影片 '+a.volume)
    if files:
        if a.gather:files=gather(data['entries'],files,a.dest/'batches')
        print('影集大小',size,len(files))
        (a.dest).mkdir(exist_ok=True,parents=True)
        (a.dest/'inventory.json').write_text(json.dumps(files,ensure_ascii=False))
    elif not a.partial:write_index(rows,a.dest)
    pack(data,a.dest/'index.html')
if __name__=='__main__':main()
