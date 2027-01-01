"""同一把盾砸向同一位置，敌人可在起跳后移步。退枪只改变朝向，检查满程指向与脚点。"""
import sys,json
import reprise as p
import steel,stage,side_by_side,findings

def tags():
    for arm in ('knshield','knpike'):
        for sign in ('still','inner','outer','side'):yield f'footfall-{arm}-{sign}'
def script(tag):
    _,arm,sign=tag.split('-')
    spear=arm=='knpike'
    raw=p.script('words-'+arm+('-5-w1'if spear else'-8-w1'))
    if spear:
        at={'still':'x,y','inner':'-x,y','outer':'x*.7071f,x*.7071f','side':'0f,-x'}[sign]
        raw=raw.replace('var spot=home+new Vector2(x,y);',f'var spot=home+new Vector2({at});')
    elif sign!='still':
        dest={'inner':'-.82f,0f','outer':'2.46f,0f','side':'0f,2.31f'}[sign]
        raw=raw.replace('if(kind=="set"&&accepted&&elapsed is > .29 and < .88&&delta>0)',
            'if(accepted&&elapsed is > .46 and < .86&&delta>0)').replace('if(kind=="set")target.setPossessedMovement(false);','target.setPossessedMovement(false);')
        raw=raw.replace('actor.current_position,2.5f*delta','spot+new Vector2('+dest+'),6.45f*delta')
    raw=raw.replace('double began=map.getCurWorldTime();bool accepted=false;', '''var steps=new List<object>();
    Vector2 heading=(spot-home).normalized;
    float reach=__RANGE__f;
    double began=map.getCurWorldTime();bool accepted=false;'''.replace('__RANGE__',str(p.catalog()['originals']['v4.pike_ranks']['range'])))
    raw=raw.replace('height=Mathf.Max(height,actor.position_height);','''Vector2 at=actor.current_position;
        Vector2 point=at+heading*reach;
        steps.Add(new{elapsed,x=at.x-center.x,y=at.y-center.y,u=target.current_position.x-center.x,v=target.current_position.y-center.y,
           excess=(point-at).sqrMagnitude-reach*reach,actor.position_height});
        height=Mathf.Max(height,actor.position_height);''')
    raw=raw.replace('var row=new{school,','var row=new{steps,goal=new[]{spot.x-center.x,spot.y-center.y},school,')
    return stage.bank(raw)

def inspect(tag):
    d=p.out/tag
    r=json.loads((d/'proof.json').read_text())[0]
    assert r['ended']and r['accepted']
    return d,r
def report(subset,render):
    shield=[];spear=[];ledger=[]
    for tag in subset or tags():
        _,arm,sign=tag.split('-')
        d,r=inspect(tag)
        accepted=steel.continued(r)
        hit=next((q for q in r['actions']if q['contact']=='World'),None)
        arrived=next((q for q in r['marks']if q['action'].startswith('V4 Arrived')),None)
        first=next((q for q in r['marks']if q['action'].startswith('V4 Damage')),None)
        t=hit['t']if hit else arrived['t']if arrived else 0
        before=min(r['steps'],key=lambda q: abs(q['elapsed']-t))
        print(tag,round(t,3),hit and hit['point'],before,r['loss'],r['net'],accepted,[q['action']for q in r['marks']if '接续'in q['action']])
        r['extraEvents']=[]
        if arm=='knshield':
            if hit:r['extraEvents'].append([hit['t'],'盾触地'])
            line={'still':'定足','inner':'迎着盾踏入','outer':'向后退','side':'向侧面让开'}[sign]
            note=('实伤接盾列'if accepted else'未接盾列')+f" · 失血 {r['loss']}"
            shield.append((d,r,line,note))
            if render:
                assert hit and accepted==bool(first)
                if first:assert first['t']>=hit['t']-.04
        else:
            line={'still':'向东','inner':'向西','outer':'向东北','side':'向南'}[sign]
            note=f"撤步 {r['furthest']:.2f} 格"+(' · 接排枪'if accepted else' · 未接')
            spear.append((d,r,line,note))
            if render:assert arrived and accepted
        ledger.append([tag,*r['goal'],round(t,4),before['x'],before['y'],before['u'],before['v'],
            *(hit['point'][:2] if hit else ['','']),r['loss'],r['net'],accepted])
    if render and not subset:
        assert len({steel.continued(r)for d,r,*_ in shield})==2
        findings.export('盾落与枪出','试场 原目标横 原目标纵 触地或落脚秒 本人横 本人纵 对手横 对手纵 触地点横 触地点纵 失血 耗气 后招',ledger)
        side_by_side.comparison('drop_ward','跃步砸盾 · 避开盾锋能否断招','同一落点 · 失血才出盾列','obstacles',shield)
        side_by_side.comparison('withdraw_volleys','燕回撤枪 · 四向重整排枪','同一后招 · 以脚步定新锋','obstacles',spear)

if __name__=='__main__':
    mode,*keys=sys.argv[1:]
    if mode=='take':
        p.record.script=script;p.run(keys or tags())
    elif mode in ('report','render'):report(keys,mode=='render')
