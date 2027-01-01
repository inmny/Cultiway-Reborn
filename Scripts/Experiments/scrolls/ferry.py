"""渡口短试。以两门原术对照影身、拦截、退避和牵引，受理、出手和实效由游戏判定。"""
import sys,json
import reprise as p,stage,side_by_side,findings
cases={
 # 篇名、主客所学、间距、镜头、跟拍时长。各格只改要对照的条件。
 'image':('刀下问真身','mirage','sabre',5.22,6.91,4.3,
       *[(level+'刀 · '+title,spell,0,'draw_cut',.748)
         for level in ('金丹','筑基') for title,spell in (('借影成身','false_body'),('原地留影','afterimage'))]),
 'lamp':('灯火照出藏影','mind','mirage',3.16,6.14,2.11,
       ('朝着足迹','reveal_gleam',.52,'veil_self',0),('偏出灯照','reveal_gleam',.52,'veil_self',0)),
 'thread':('一线牵魂 · 丝止墙前','mind','sabre',5.74,6.78,3.3,
       ('通路','thread_pull',0,'',0),('铁墙','thread_pull',0,'',0)),
 'clash':('识海交锋 · 两针相抵','mind','mirage',5.74,6.19,2.76,
       ('识海相接','sense_duel',0,'',0),('一墙之隔','sense_duel',0,'',0)),
 'eyes':('六识观照 · 有几分可取','mind','mirage',5.36,7.13,2.79,
       *[(line,'open_eyes',0,'',0)for line in ('灵力已空','仅余三点','尚有四十')]),
 'lake':('水月回廊 · 旧脚印','mirage','sabre',5.61,7.52,4.06,
       ('守在原位','mirror_lake',0,'',0),('踏出斜影步','mirror_lake',0,'side_shade_step',.59)),
 'guard':('横刀封门 · 抢在锋前','sabre','mirage',5.6,6.87,3.03,
        ('早来一记','sheath_guard',0,'fireball',0),('晚来一记','sheath_guard',0,'fireball',.92),
        ('无人叩关','sheath_guard',0,'',0)),
 'dodge':('拔刀惊鸿 · 让开刃口','sabre','mirage',1.84,5.93,2.19,
        ('守在原位','draw_cut',.54,'',0),('向上先行','draw_cut',.54,'side_shade_step',.074),
        ('向上晚行','draw_cut',.54,'side_shade_step',.86),
        ('向下先行','draw_cut',.54,'side_shade_step',.074)),
 'edge':('拔刀惊鸿 · 刀锋尽处','sabre','mirage',2.08,5.93,2.32,
        ('守在原位','draw_cut',.54,'',0),('先撤出一步','draw_cut',.54,'side_shade_step',.074),
        ('晚撤出一步','draw_cut',.54,'side_shade_step',.98))
}
cases['nearer']=('刀未出鞘',*cases['image'][1:])
cases['image']=(*cases['image'][:3],5.83,*cases['image'][4:])
def name(key,i):return f'ferry-{key}-{i}'
def script(tag):
    _,k,n,*extra=tag.split('-')
    title,first,second,gap,lens,end,*shots=cases[k]
    caption,cast,lead,reply,delay=shots[int(n)]
    src=stage.bank(p.capture('post-mirage-1'))
    src=src[:src.index(' foreach(var item in new string[]{',src.index('if(capture){lens='))]
    script=(p.here/'ferry.inc').read_text()
    roles='sword sabre body mind mirage mandate astral'.split()
    lesson=dict(TITLE=title,SCENE='image' if k=='nearer' else k,FIRST=cast,REPLY='v4.'+reply if reply else '',LEAD=lead,DELAY=delay,
                ROLE=roles.index(first),FOE=roles.index(second),CHALLENGER=1 if k in ("image","nearer")and int(n)>1 else 2,SLOT=n,LENS=lens,GAP=gap,END=end)
    for token,q in lesson.items():script=script.replace('__'+token+'__',str(q))
    return 'using CombatMark=Cultiway.Content.Combat.CombatStatusEffects;\n'+src+script
def titles(keys):
    for k in keys or cases:
        for i,row in enumerate(cases[k][6:]):yield name(k,i)
def read(tag):
    d=p.out/tag
    return d,json.loads((d/'proof.json').read_text())[0]
def brief(tag):
    d,r=read(tag)
    assert r['ended']and abs(r['elapsed']-r['frameNo']/20)<.103
    print(tag,' / '.join(x['code']+' '+str(x['use'])+' '+str(round(x['due'],1))for x in r['history']),'最远与最终位移',round(r['largest'],2),round(r['moved'],2),'隐匿',r['hidden'],'损血',r['hpA'],r['hpB'])
    print('   ',*['%s %.2f %s(%s)'%(m['id'][3:5],m['t'],m['action'].split(' ·')[0][3:],str(m['target'])+(' 伤'+str(m['hp']) if m['hp']else ' 取'+str(m['amount']) if 'Drained'in m['action']else'')) for m in r['marks'] if not any(q in m['action']for q in ('Scale','Pulse','TileBatch','Travelled','Ignited','Ground','TileChanged'))][:20])
def readout(k,n):
    title=cases[k][0]
    caption=cases[k][6+n][0]
    where=name(k,n)
    path,row=read(where)
    hist=row['history']
    assert row['ended'] and abs(row['elapsed']-row['frameNo']/20)<.103
    assert row['piece']==('image' if k=='nearer' else k) and row['slot']==n and any(e['use'] and e['code']==row['basis']for e in hist)
    assert len(hist)==1+bool(row['reply'])
    assert all(x['can']==x['use'] and (x['use'] or x['due']==0) for x in hist)
    events=row['marks']
    def hit(kind,code=None,who=None):
        return [m for m in events if m['action'].startswith('V4 '+kind+' ·') and
               (not code or m['id']==code) and (not who or m['target']==who)]
    def sumof(kind,field='hp',**kwargs):return sum(e[field]for e in hit(kind,**kwargs))
    left=row['actor']
    right=row['victim']
    transfer=round(sumof('ResourceDrained','amount',who=right),2)
    hurtA=sumof('Damage',who=left)
    hurtB=sumof('Damage',who=right)
    joins=[e['target']for e in hit('Arrived','v4.false_body')if e['target']>0]
    decoy=sum(sumof('Damage',who=unit)for unit in joins)
    move=max(q['delta']for q in row['steps'])
    pulls=len(hit('Pulled',who=right))
    intercepted=len(hit('Intercepted','v4.sheath_guard'))
    seen=any(q['hidden']for q in row['steps'])
    caught=bool(hit('StatusCleared','v4.reveal_gleam',right))
    if k in ('image','nearer'):
        real=n%2==0
        assert len(joins)==int(real) and (decoy>0)==real
        stopped=k=='nearer' and not real
        assert row['foeTier']==(2 if n<2 else 1)
        assert hist[-1]['use']==bool(hit('Released','v4.draw_cut'))== (not stopped)
        if stopped:
            assert not hist[-1]['can'] and hist[-1]['due']==0 and hurtB>0
            assert hit('StatusApplied','v4.afterimage',right)[0]['t'] < hist[-1]['clock']
        assert row['wave']==(n==0) and (hurtA>0)==(n==0)
        if hurtA:assert hit('Damage',who=left)[0]['t']>hit('Damage',who=joins[0])[0]['t']
        note=f'影身实伤 {decoy} · '+('余劲伤身 '+str(hurtA) if row['wave']else '本体无伤') if real else '无影身 · 无余劲'
        if stopped:note=f'残影扰敌 · 刀未出 · 未扣费'
    elif k=='lamp':
        assert seen and caught==(n==0) and row['hidden']==(n==1)
        note='照破藏影'if caught else '仍在藏形'
    elif k=='thread':
        assert (pulls>0)==(n==0) and (move>.21)==(n==0)
        note=f"牵动 {move:.2f} 格"if pulls else '牵引未成'
    elif k=='clash':
        reach=bool(hit('Actor',who=right))
        assert reach==(n==0)
        note='已触身 · 实伤 '+str(hurtB)if reach else'未触身'
    elif k=='eyes':
        assert abs(transfer-[0,3,7][n])<.1
        note=f"实取 {transfer:g} 点"
    elif k=='lake':
        assert (pulls>0)==(n==1)
        note=f"离位 {move:.2f} 格 · 回牵 {pulls} 次"if pulls else '未离位'
    elif k=='guard':
        assert (intercepted>0)==(n==0)
        note=f"拦截 {intercepted} 次 · 刀修损血 {hurtA}"
    elif k in ('dodge','edge'):
        assert hit('Released','v4.draw_cut')
        if k=='edge':assert (hurtB==0)==(n==1)
        else:assert (move>1)==(n in (1,3))and (hurtB==0)==(n==3)
        note=f"刃下实伤 {hurtB} · 移步 {move:.2f} 格"
        if len(hist)>1 and any(not h['use']for h in hist):
            note=f'刃下实伤 {hurtB} · 移步未成'
    print(where,title,caption,note)
    return (path,row,caption,note),[title,caption,note,len(hist),sum(int(e['use'])for e in hist),
        hurtA,hurtB,*[round(v,3)for v in (move,row['moved'],transfer)],pulls,intercepted,len(joins),decoy,seen,caught,where]
def export(keys,render):
    rows=[];facts=[]
    for k in keys or cases:
        clips=[]
        for n in range(len(cases[k])-6):
            clip,evidence=readout(k,n)
            rows.append(evidence);clips.append(clip)
            path,r,caption,note=clip
            for e in r['marks']:
                facts.append([path.name,caption,e['t'],e['action'],e['target'],e['hp'],e['amount'],e['x'],e['y'],e['z'],e['id']])
        assert len({(tuple(r['setup']),r['camera'],r['rise'],r['tier']) for _,r,*_ in clips})==1
        if render:side_by_side.comparison('ferry_'+k,cases[k][0],'金丹幻修 · 同位换刀修境界'if k in ('image','nearer')else '渡口试招 · 金丹','obstacles',clips)
    if render and not keys:
        findings.export('渡口试法','试法 条件 结果 发起 受理 左方受伤 右方受伤 最远离位格 收势离位格 实取灵力 牵动次数 截来法次数 实有影身 影身受伤 一度藏形 被灯照破 试场',rows)
        findings.export('渡口交手各拍','试场 条件 秒 结果 对象 实伤 数量 横坐标 纵坐标 高度 编号',facts)
if __name__=='__main__':
    act,*keys=sys.argv[1:]
    if act in ('take','pick','fix'):
        p.record.script=script
        p.run(keys if act=='pick'else (tag for tag in titles(keys)if act!='fix'or not (p.out/tag/'proof.json').exists()))
    elif act in ('report','render'):export(keys,act=='render')
    elif act=='brief':
        for tag in titles(keys):brief(tag)
