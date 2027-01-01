"""战报只读实录。保留每帧和起手时刻，开局气血、所学与真正出过的招分开记。"""
from pathlib import Path
from collections import defaultdict
from functools import lru_cache
import json,sys,csv,subprocess,os
import duels,reel,replay

out=reel.p.out
export=reel.delivery
@lru_cache(None)
def lexicon():
    labels={'combat.flight':'御空','Cultiway.ArtifactAbility.FlyingSwordAttack':'飞剑出鞘'}
    for src in ('skills.csv','ui.csv','basic_spells/skill_v4.csv'):
        with (reel.p.record.root/'Locales'/src).open(encoding='utf-8-sig') as f:
            for row in csv.reader(f):
                if len(row)>1 and row[0].startswith('Cultiway.'):labels[row[0]]=row[1]
    cat=reel.p.catalog()
    labels.update({k:r['title']for k,r in cat['originals'].items()})
    for book in cat['volumes'].values():
        for r in book['forms']:
            if r.get('id'):labels[r['id']]=r['title']
        for j in book.get('joins',[]):labels[j['key']]=j['link']
    return labels

def select(numbers=(),extras=False):
    groups=defaultdict(list)
    for f in sorted(out.glob('fight-*/duel.json'),key=lambda path:path.stat().st_mtime):
        n=int(f.parent.name.split('-')[1])
        if numbers and n not in numbers:continue
        d=json.loads(f.read_text())
        groups[n].append((d,f.parent))
    for n,rows in sorted(groups.items()):
        # 追加满血长场只更换开局条件，另存经过，保留先前正片的固定入口。
        actual=[v for v in rows if v[0]['fallen'] and '-shore'in v[1].name and not v[1].name.endswith(('-healthy','-round'))]
        if actual:
            def score(pair):
                v,_=compress(*pair)
                count=[len(p['nativeCast']) for p in v]
                return min(count)>0,('-adult'in pair[1].name if 26<=n<=30 else True),min(count),sum(count),min(h['times']for h in v)
            loaded=[q for q in actual if all(h.get('imprint')for h in q[0]['learned'])]
            decision,selected=max(reversed(loaded or actual),key=score)
            # 已单独交付的持枪整场保留原链接。同输入的三场新录分别标为应召估价后。
            if n==38:
                old=next(((d,f) for d,f in rows if f.name=='fight-38-vitality-company-283-5.71-8085-shore-camp-reverse-steady-clans'),None)
                if old:decision,selected=old
            yield n,decision,selected,False
        if extras:
            for d,folder in rows:
                if folder.name.endswith('-round'):
                    yield n,d,folder,'round'
                    continue
                if folder.name.endswith('-healthy') and any(v[1].name.endswith('-today-healthy') for v in rows) and not folder.name.endswith('-today-healthy'):continue
                if folder.name.endswith('-healthy'):
                    yield n,d,folder,'healthy'
                    continue
                if n==38 and '-camp-' in folder.name:
                    # 三场换武备各保留原始结果，枪阵保留原始正片。
                    label=next((gear for gear in ('bow','shield')if '-'+gear+'-'in folder.name),'pike')
                    if folder.name.endswith('-line'):yield n,d,folder,label+'-line'
                    elif label!='pike' and (not actual or folder!=selected):yield n,d,folder,label
                if folder.name in ('fight-38-vitality-company-0-5.4-3965-yard','fight-47-astral-sky-246-5.4-4082-yard',
                        'fight-8-altar-vow-246-5.4-3575-shore','fight-11-strings-stones-246-5.4-3614-shore',
                        'fight-17-garden-beasts-246-5.4-3692-shore','fight-12-script-landscape-246-5.4-3627-shore',
                        'fight-25-pledge-lots-246-5.4-3796-shore'):
                    yield n,d,folder,True

def compress(d,source):
    actors=d['learned']
    names={**lexicon(),**d['titleByKey']}
    log=[]
    for event in d['actions']+d['weapon']:
        key=event.get('Definition') or event.get('AbilityId')
        if not key or key.endswith('.Stroke') or event['actor']not in (d['left'],d['right']):continue
        label=names.get(key)
        if not label or label.startswith(('Cultiway.','v4.')):continue
        side=int(event['actor']==d['right'])
        log.append(dict(at=round(event['t'],3),side=side,key=key,label=label))
    log.sort(key=lambda row:row['at'])
    def rank(s):
        levels=reel.level_names(s)
        return levels[min(len(levels)-1,d['tier'])]
    schools=[]
    for i,person in enumerate(actors):
        assert set(person['verified'])<=set(person['skills']),source
        k=person['school']
        known=person['verified']
        spells=[x['key']for x in log if x['side']==i]
        used=list(dict.fromkeys(spells))
        schools.append(dict(key=k,title=reel.books_cn[k],rank=rank(k),max=person['max'],health=person['health'],
            imprint=person.get('imprint'),witnesses=person.get('fellowCount'),nativeCast=list(dict.fromkeys(x for x in spells if x in known)),learned=[names.get(s,s)for s in known],used=[names.get(s,s)for s in used],times=len(spells),
            left=d['sample'][-1][('left','right')[i]],unit=person['actor']))
    return schools,log


import film

def encode(folder,signs,dest,count):
    note=out/(folder.name+'.ass');note.write_text('\n'.join(signs.s)+'\n',encoding='utf-8-sig')
    temp=dest.with_suffix('.part.mp4')
    command=['ffmpeg','-nostdin','-hide_banner','-loglevel','error','-y','-filter_threads','2',*film.source(folder),'-frames:v',str(count),
        '-vf',f'scale=1280:720:flags=lanczos,setsar=1,pad=1280:900:0:104:color=0x0c2226,ass={note.name}',
        '-preset','fast','-crf','18','-threads','3','-pix_fmt','yuv420p','-c:v','libx264','-movflags','+faststart','-an',str(temp)]
    subprocess.run(command,cwd=out,check=True)
    actual=int(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=nb_frames','-of','csv=p=0',temp]))
    assert actual==count
    temp.replace(dest)

def movie(n,d,folder,bonus):
    edition=bonus if isinstance(bonus,str)else ''
    bonus=not d['fallen']
    fighters,log=compress(d,folder)
    last=d['sample'][-1]
    fps=d['fps'];count=d['frameNo'];end=count/fps
    assert count==len(d['sample']) and fps==20 and abs(d['elapsed']-end)<.17,folder
    assert film.available(folder,0,count),folder
    names=' · '.join(p['title']for p in fighters)
    if bonus:assert not d['fallen']and min(last['left'],last['right'])>0,folder
    apart=(last['ax']-last['bx'])**2+(last['ay']-last['by'])**2>=12**2
    tail='脱战'if d['departed'] and apart else '停手'if d['departed']else '未决'
    outcome=tail if bonus else '双方倒下' if not last['left']and not last['right'] else fighters[0 if last['left']else 1]['title']+'胜'
    if not bonus:assert d['fallen']and min(last['left'],last['right'])<=0,folder
    title=('旧场长战' if '-yard'in folder.name else '岸边交手') if bonus else '自主斗法'
    if n==38 and '-camp-'in folder.name:
        title='按同伴估价后' if edition.endswith('-line') else '按同伴估价前'
    if edition=='healthy':
        assert not d['limit']and all(h['health']==h['max']for h in fighters)
        title='满血再战'
    if edition=='round':title='新谱再战'
    caption='预设伤势' if any(m['health']<m['max']for m in fighters)else '满血开战'
    scenario=[]
    if '-wide-'in folder.name:scenario.append('开局相距 8.2 格')
    if '-lanterns'in folder.name:
        endowed=d['learned'][0]['pledges']
        assert endowed in (4,6)
        scenario.append(f'开场 {int(endowed/2)} 幡各拘一魂 · 可借 {int(endowed)} 次')
        fighters[0].update(pledges=endowed,left=d.get('remain'))
    if '-retinue'in folder.name:scenario.append('子体加强体魄')
    if '-adult'in folder.name:scenario.append('双方均成年')
    if '-stout'in folder.name:scenario.append('双方加生命特质')
    if '-classics'in folder.name:scenario.append('通用仙术含跨卷共修')
    for gear,label in zip(('sword','pike','shield','axe','hammer','bow'),('剑','长枪','盾','斧','锤','弓')):
        if n==38 and gear in folder.name.split('-'):scenario.append('领队携'+label)
    if '-camp'in folder.name:scenario.append('预置三名武装同伴')
    elif any(h['key']=='company'for h in fighters):scenario.append('预置一名武装同伴')
    if '-aid'in folder.name:scenario.append('预置受伤同伴')
    if any(h['key']in ('beasts','hive','doll','brood','ossuary')for h in fighters):scenario.append('携契兽、子体或机关')
    rel=reel.meta('sparring' ,f'{n+1:02d}-'+(edition or ('long'if bonus else 'full')),'duel',19)
    metadata=reel.parts/rel.with_suffix('.json')
    dest=export/rel
    metadata.parent.mkdir(exist_ok=True,parents=True);dest.parent.mkdir(exist_ok=True,parents=True)
    if dest.exists() and metadata.exists() and metadata.stat().st_mtime>(folder/'duel.json').stat().st_mtime:
        last_stamp=json.loads(metadata.read_text())
        if edition=='healthy'and last_stamp.get('source')==folder.name and all(h.get('supply')for h in last_stamp['vs']):return
        if last_stamp.get('source')==folder.name and last_stamp.get('scenario')==scenario and last_stamp.get('kind')==title and last_stamp.get('vs')==fighters:
            return
    signs=replay.Signs()
    signs.text(640,10,0,end,'诸 天 万 法',21,'bedfd4',8)
    signs.text(640,42,0,end,title,29,'e8c287',8,'Head')
    signs.text(640,837,0,end,f'预设所学与对手  ·  {caption}  ·  原速',20,'bdd4cb',8)
    statement=f"开场气血   {fighters[0]['health']} / {fighters[0]['max']}     {fighters[1]['health']} / {fighters[1]['max']}"
    if scenario:statement+='    ·    '+' · '.join(scenario)
    if not bonus:
        verdict=next((min(end-.62,j/fps)for j,q in enumerate(d['sample'])if min(q['left'],q['right'])<=0),end-.62)
    else:verdict=end-1.75
    signs.text(640,868,0,verdict,statement,18,'c6c5ae',8)
    signs.text(640,863,verdict,end,('时限到 · 胜负未分'if tail=='未决'else tail+' · 胜负未分')if bonus else outcome,24,'ffdd98',8,'Head')
    for i,(col,label,x,mode)in enumerate([('82dccc','left',30,7),('efb078','right',1250,9)]):
        hero=fighters[i];heading=hero['title']
        signs.text(x,14,0,end,heading,min(37,int(230/len(heading))),'fff4dc',mode,'Head')
        signs.text(x,53,0,end,hero['rank']+'   ·   已授 '+str(len(hero['learned']))+' 门'+('   ·   刻入 '+hero['imprint'] if hero['imprint']else ''),18,col,mode)
        signs.text(793 if i else 487,24,0,end,'乙   右起' if i else '左起   甲',21,col,7 if i else 9)
        signs.bar(793 if i else 30,85,0,end,457,7,'355254')
        curve=[]
        for f,s in enumerate(d['sample']):
            value=s[label]
            if not curve or curve[-1][1]!=value:curve.append((f/fps,value))
        for j,(start,hp) in enumerate(curve):
            until=curve[j+1][0] if j+1<len(curve)else end
            w=round(457*min(1,max(hp,0)/max(1,hero['health'])))
            signs.bar(1250-w if i else 30,85,start,until,w,7,col,2)
            signs.text(913 if i else 367,15,start,until,hp,36,'f3ebda',7 if i else 9)
        if edition=='healthy':
            supply='斗气' if d['scope']==12 else '妖力' if d['scope']==10 else '魔力' if d['scope']==11 or n==49 and i else '灵力'
            step=4
            amounts=[]
            for f,s in enumerate(d['sample']):
                value=s['breathB' if i else 'breathA']
                if f%step!=0 and value>=0 and f!=len(d['sample'])-1:continue
                if value<0:break
                amount=round(value)
                if not amounts or amounts[-1][1]!=amount:amounts.append((f/fps,amount))
            assert amounts,folder
            for j,(start,value)in enumerate(amounts):
                until=amounts[j+1][0]if j+1<len(amounts)else end
                signs.text(793 if i else 487,52,start,until,supply+'  '+str(value),19,'cfddc9',7 if i else 9)
            fighters[i]['supply']=[supply,amounts[0][1],min(c for t,c in amounts),amounts[-1][1]]
        use=[]
        for act in log:
            if act['side']!=i or act['at']>=end:continue
            if use and act['at']-use[-1]['at']<.16:
                if act['key'].startswith('v4.'):use[-1]=act
            else:use.append(act)
        for j,mark in enumerate(use):
            start=mark['at']
            until=min(end,start+1.92,use[j+1]['at']if j+1<len(use)else end)
            signs.text(x,838,start,until,mark['label'],min(35,int(382/len(mark['label']))),col,mode,'Head')
    encode(folder,signs,dest,count)
    metadata.write_text(json.dumps(dict(title=names,kind=title,section=19,school='sparring',mode='duel',size=[1280,900],
        file=rel.as_posix(),source=folder.name,frames=count,total=count,vs=fighters,log=log,seed=d['seed'],status=outcome,setup=caption,scenario=scenario,
        bonus=bool(bonus or edition),alternate=edition,assistance=d['learned'][1].get('offered'),responses=d.get('response'),match=n,duration=end,shots=[]),ensure_ascii=False,separators=(',',':')))
    print(n,names,count,'帧',outcome,round(dest.stat().st_size/1048576,1),'MB',flush=True)
if __name__=='__main__':
    from concurrent.futures import ThreadPoolExecutor
    args=[int(x)for x in sys.argv[1:]if x.isdigit()]
    rows=list(select(args,any(k in sys.argv for k in ['--extras','--healthy','--round'])))
    if '--round'in sys.argv:rows=[r for r in rows if r[-1]=='round']
    if '--healthy'in sys.argv:rows=[r for r in rows if r[-1]=='healthy']
    print(len(rows),'部')
    with ThreadPoolExecutor(max_workers=2)as pool:
        list(pool.map(lambda t:movie(*t),rows))
