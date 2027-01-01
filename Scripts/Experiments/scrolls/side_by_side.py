"""以真实交易、触点与去向为字幕。同组各取首个有效出手段。"""
import json,sys
import reel

def read(tag,index=0):
    d=reel.p.out/tag
    row=json.loads((d/'proof.json').read_text())[index]
    assert row.get('ended')and any('Released'in x['action']for x in row.get('marks',[])),tag
    return d,row

def comparison(key,name,kind,scope,pieces):
    assert len({(round(r['camera'],2),round(r['rise'],2))for _,r,*_ in pieces})==1
    target=reel.meta(scope,key,'joint'if scope=='joins'else'field',19)
    print(target,reel.compose(target,scope,kind,name,'joint'if scope=='joins'else'field',pieces))

def runoff():
    pieces=[]
    for suffix,caption in [('plain','两岸平地'),('north','北面横山'),('south','南面横山')]:
        d,r=read('runoff-'+suffix)
        assert r['n']==(suffix=='north') and r['s']==(suffix=='south')
        def label(s):return '仍中毒' if r[s] else '解毒'
        pieces.append((d,r,caption,'北侧'+label('n')+' · 南侧'+label('s')))
    comparison('wash_circle','返潮 · 隔山能否洗毒','金丹 · 蓄息深聚势','obstacles',pieces)
def compass(key,j,name):
    pieces=[]
    for suffix,caption in [('north','正北'),('south','正南'),('slope','东北斜向'),('west','正西'),('east','正东')]:
        d,r=read('words-tile-'+str(j)+'-'+suffix+'-w1')
        assert r['practiced']==2
        hit=next((m for m in r['marks']if 'Intercepted'in m['action'] or 'Reflected'in m['action']),None)
        if j in (67,118):assert hit
        pieces.append((d,r,caption,('反照'if 'Reflected'in hit['action']else '实拦')+f" · {hit['t']:.2f} 秒" if hit else '立起 · 收回'))
    comparison(key,name,'金丹 · 同一组词条换向','obstacles',pieces)

def bearing():
    # 同一术、同一组词条和镜头，只换来敌相对位置。回甲走整圈，转向随原版人物左右翻身。
    entries=['orbit_plate','iron_hammer','sand_jaws','prism_burst','forked_flame','sky_spear']
    catalog=reel.p.catalog()['originals']
    for index,k in enumerate(entries):
        pieces=[]
        for direction,where in [('north','正北'),('south','正南'),('slope','东北'),('west','正西'),('east','正东')]:
            d,row=read('words-tile-152-'+direction+'-w0') if k=='sky_spear'else read('words-tile-1-6-133-141-148-152-'+direction+'-w1',index)
            assert row['basis']=='v4.'+k and row['practiced']==2
            actual=sum(e['hp']for e in row['marks'])
            contacts=len(set(e['target']for e in row['marks'] if 'Actor'in e['action'] and e.get('target')))
            pieces.append((d,row,where+'来敌',f'触身 {contacts} 人 · 实伤 {round(actual)}'))
        comparison(k,catalog['v4.'+k]['title']+' · 五方来敌','金丹 · 抢先聚势'if k=='sky_spear'else'金丹 · 蓄息深聚势','obstacles',pieces)

def moving():
    sample=read('join-walking_post-alone')
    twin=read('join-walking_post-gust')
    saved=read('join-walking_post-carry')
    pairs=[]
    for (d,r),cap,rides in [(sample,'只用杀阵',False),(twin,'千机杀阵',True),(saved,'合参 · 先存再读',True)]:
        assert r['maxTravel']>.76 and bool(r['moves'])==rides
        assert abs(r['maxTravel']-twin[1]['maxTravel'])<.09
        if rides:assert max(m['x'] for m in r['seen']) - min(m['x'] for m in r['seen'])>.76
        pairs.append((d,r,cap,('随傀儡移位' if rides else '阵心驻地')+'   ·   付灵 '+str(round(r['net']))))
    comparison('walking_post','千机杀阵 · 击退时阵眼能否跟上','化神 · 同一击退外力','joins',pairs)

def incarnations():
    # 同一份真实配方、同一时段。只比较这次替换的显化，不把它当作两种招式。
    for tag,j in [('words-sabre-8-11-13',3),('words-healer-0-6-7',5),('words-moonfox-0-1-7',5)]:
        paths=[read('mantle-'+tag,j),read(tag,j)]
        origin=paths[0][1];now=paths[1][1]
        key=now['basis']
        for name in ('id','setup','net','loss','tier','camera','words'):
            assert origin[name]==now[name],(key,name,origin[name],now[name])
        assert 'avatar_release' in now['words']
        heading=reel.p.catalog()['originals'][key]['title']
        entries=[(*s,label,'共耗 '+str(round(s[1]['net'],1))) for s,label in zip(paths,('本轮初稿','新绘法相'))]
        comparison('avatar_'+key[3:],heading+' · 法相出手','蓄息与法相 · 同式同位','obstacles',entries)

def march():
    panels=[]
    for label,tag,mount in [('独用杀阵','unmounted',False),('以傀儡为阵眼','march',True),('合参 · 先存再读','trail',True)]:
        d,r=read('join-walking_post-'+tag)
        assert (r['moves']>0)==mount and r['maxTravel']>1.88
        last=r['steps'][-1]
        assert abs(last['x']-3)<.05 and abs(last['y']-1)<.05
        if mount:assert max(v['x']for v in r['seen'])-min(v['x']for v in r['seen'])>1.88
        panels.append((d,r,label,('阵眼跟随'if mount else '阵眼驻地')+f"  ·  行进 {r['maxTravel']:.2f} 格"))
    comparison('march','千机杀阵 · 择路而行','化神 · 预设相同目的地','obstacles',panels)
def mustering():
    rows=[]
    for mode,cap in [('order','合击 · 三人在场'),('legion','列宿军阵 · 三人在场'),
                     ('retreat','列宿军阵 · 预设实伤后撤队'),('evade','列宿军阵 · 预设对手移开')]:
        d=reel.p.out/('signal-'+mode)
        raw=json.loads((d/'signal.json').read_text())
        assert (raw['lostAt']<0)==(mode=='evade') and bool(raw['count'])==(mode in ('order','legion'))
        assert raw['used'] and all(r['done'] and r['when']>=raw['stop']-.05 for r in raw['answered'])
        caption='首击落空 · 未召集' if raw['lostAt']<0 else '命中后无人应令'
        if raw['answered']:
            steps=raw['answered'][0]
            caption=f"{steps['when']:.2f} 秒接令 · "+' · '.join(label+' '+str(steps[k])for k,label in [('charges','冲锋'),('shots','轮射'),('guards','护阵')]if steps[k])
        rows.append((d,dict(id=raw['name'],title=cap,tier=9,start=0,frameNo=raw['frameNo'],elapsed=raw['frameNo']/20,
           camera=7.33,rise=1.4,marks=raw['reports'],net=raw['paid'],receipt='signal.json'),cap,caption))
    comparison('orders','令出如山 · 实伤之后','九阶 · 队友自主响应','obstacles',rows)

def premature():
    d=reel.p.out/'interruption-14'
    failed=json.loads((d/'proof.json').read_text())[0]
    done,cert=read('pre-sabre-14')
    assert failed['ended'] and failed['loss']==0 and any('Interrupted'in event['action']for event in failed['marks'])
    assert cert['paid']==failed['paid']and cert['id']==failed['id']and cert['setup']==failed['setup']
    comparison('interruption','倚天劈浪 · 如何看出未离手','旧版 · 筑基实录','obstacles',[
        (d,failed,'离手前中断','付灵 '+str(round(failed['paid']))+' · 未伤敌'),
        (done,cert,'完整施放','付灵 '+str(round(cert['paid']))+' · 实伤 '+str(cert['loss']))])

def counterplay(art,title):
    import steel
    d=reel.p.out/('interruption-'+art)
    failed=json.loads((d/'proof.json').read_text())[0]
    if art=='knpike':
        done,cert=read('control-knpike',1)
    else:done,cert=reel.collect()['pre'][failed['id']]
    assert steel.continued(cert)and not steel.continued(failed)
    assert all(failed[k]==cert[k]for k in ('id','tier','paid','basis','x','y','kind'))
    comparison('counter-'+art,title+' · 后招何时会落空','旧版 · 同阶同位','obstacles',[
        (d,failed,'未接出','未命中'if not failed['contacts']else '碰到人 · 未触地'),
        (done,cert,'接出后招',steel.label(cert))])

def contracts():
    scenes=[]
    for index in range(2):
        d,r=read('post-pledge-3-4',index)
        before,after=r['receipts']
        assert not before['Certified']and round(after['time'],3)>=next(m['t']for m in r['marks']if 'Released'in m['action'])-.01
        client=after['theirPay']-before['theirPay']
        self=after['ownPay']-before['ownPay']
        assert self+client==0
        if index==0:
            assert not after['Certified']and self==2 and before['due']==-2 and after['due']==0
            detail='原保金退回二金'
        else:
            assert after['Certified']and self==0 and after['due']==before['due']
            detail='核验封存 · 无钱款转手'
        scenes.append((d,r,r['title'],detail))
    comparison('ledger_seal','一纸工契 · 保金与封蜡','金丹 · 同一作坊两种往来','obstacles',scenes)

def crop():
    d=reel.p.out/'first-grain'
    a=json.loads((d/'proof.json').read_text())[0]
    b,r=read('post-tile-93')
    assert a['id']==r['id'] and a['paid']==r['paid']and a['home']==r['home']and a['goal']==r['goal']
    assert any('Interrupted'in q['action']for q in a['marks'])and a['releasedControl']
    assert any('Grown'in q['action']for q in r['marks'])and r['releasedControl']
    harvest=r.get('crop')
    assert harvest and harvest['before'][0]<harvest['after'][0],harvest
    comparison('grain_breath','催穗 · 原来的麦株还在吗','金丹 · 同一块田，城中施工不同','obstacles',[
        (d,a,'营火占田','准备中断 · 付灵 '+str(round(a['paid']))),
        (b,r,'麦株仍在','实长 '+str(harvest['after'][0]-harvest['before'][0])+' 阶 · 付灵 '+str(round(r['paid'])))])

def boundary():
    samples=[]
    for mode in ("in","out"):
        d,r=read("range-world-"+mode)
        gap=r['setup'][2]-r['setup'][0]
        assert abs(gap-(7.83 if mode=='in'else 8.05))<.013
        events=[m['action']for m in r['marks']]
        assert any('StatusApplied · 0'in s for s in events)
        paid=round(r['net'])
        if mode=='in':
            assert any('接续受理 · v4.heart_lure' in s for s in events) and any('Released · 1' in s for s in events)
            assert any('StatusCleared · 1' in s for s in events)
            note='引动魔种'
        else:
            assert any('射程之外' in s for s in events) and paid==round(r['paid'])
            note='只种未引'
        samples.append((d,r,f'{gap:.2f} 格 · {note}',f'耗灵 {paid} · 实伤 {r["loss"]}'))
    comparison('heart_lure','一念心魔 · 退了少许还能否接招','金丹 · 后招射程 7.94 格','obstacles',samples)

if __name__=='__main__':
    if 'contracts'in sys.argv:contracts()
    if 'crop'in sys.argv:crop()
    if 'boundary'in sys.argv:boundary()
    if 'counter'in sys.argv:
        counterplay('knshield','不落城墙')
        counterplay('knpike','穿云一点')
    if 'interruption'in sys.argv:premature()
    if 'muster'in sys.argv:mustering()
    if 'march'in sys.argv:march()
    if 'avatar'in sys.argv:incarnations()
    if 'bearing'in sys.argv:bearing()
    if 'wood'in sys.argv:compass('bark_scale',118,'木鳞 · 五向拦箭')
    if 'mirror'in sys.argv:compass('return_mirror',67,'返镜 · 五向照敌')
    if 'moving'in sys.argv:moving()
    if 'runoff'in sys.argv:runoff()
