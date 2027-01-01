"""借势。固定书版、镜头、人物和出招，只换一项依托或给同一依托施加禁言。"""
import json,sys
import reprise as p,stage
from pathlib import Path
here=Path(__file__).resolve().parent
# 左列为本组不受打断的施放。每组的施术者都保留相同师承和依托。
trials={
    'channel':('借雷行冰 · 雷过水面','lightning','雷入河心','原处平地'),
    'frost':('晴川飞雪 · 借水为锋','ice_lance','河滩借冰','借到远水','铁墙截冰','旱地无水'),
    'spark':('野火续烽 · 借火再起','fireball','五点留焰','中途灭火','转燃北岸'),
    'spring':('涌泉报生 · 愈伤方还','spring_well','有伤可医','气血已满'),
    'guard':('罡衣藏雷 · 受击回敬','spirit_guard','铁劲叩关','无人叩关'),
    'incense':('五更散毒 · 余毒为引','poison_pool','随毒发作','中途清毒'),
    'ashes':('毒尽燎原 · 逐尽成薪','poison_pool','驱毒起火','等待自行消退'),
    'smoke':('毒尽燎原 · 香尽成烬','poison_pool','等待自行消退','驱毒断火'),
    'rabbit':('灵犀并辔 · 灵兽吐锋','spirit_blade','灵兽结契','中途封口','退至界外'),
    'gear':('金匮火弩 · 机关吐锋','fireball','机括在位','中途禁言','退至界外'),
    'image':('法天象地 · 法身承火','fireball','法相在场','未立法相'),
    'sword':('一叶剑舟 · 借剑横波','ice_lance','法宝承诀','本人结印')
}
def script(tag):
    _,key,slot=tag.split('-')
    heading,basis,*modes=trials[key]
    assert 0<=int(slot)<len(modes)
    course={'rabbit':'beasts','gear':'doll'}.get(key,'script')
    src=stage.bank(p.capture('post-'+course+'-1'))
    src=src[:src.index(' foreach(var item in new string[]{',src.index('if(capture){lens='))]
    setup={'rabbit':'var person=Adept(1,tier);carrier=ResidentOf(person);',
           'gear':'var person=Adept(5,tier);carrier=Doll(person);',
           'sword':'var person=Student(0,tier);'}.get(key,'var person=Student(4,tier);')
    extra=(here/'agency.inc').read_text().replace('__SETUP__',setup).replace('__KEY__',key).replace('__SLOT__',slot).replace('__TITLE__',heading).replace('__BASIS__',basis)
    return 'using Kinetic=Cultiway.Core.Skills.Spells.SpellEventKind;\nusing CombatMark=Cultiway.Content.Combat.CombatStatusEffects;\n'+src+extra
def runs(keys=()):
    for key in keys or trials:
        for i in range(len(trials[key])-2):yield f'source-{key}-{i}'
def missing(tag):
    f=p.out/tag/'proof.json'
    if not f.exists():return True
    row=json.loads(f.read_text())[0]
    return not row['ended']or not row['use']and not row['refused']
def series(key):
    for tag,title in zip(runs([key]),trials[key][2:]):
        path=p.out/tag
        if not (path/'proof.json').exists():
            print(tag,'没有结果');continue
        t=json.loads((path/'proof.json').read_text())[0]
        air=[e for e in t['marks']if 'Released' in e['action']and e['z']>.1]
        yield path,t,title,air
def report(keys):
    for k in keys or trials:
        for path,t,cap,air in series(k):
            print(path.name,cap,t['use'],t['ended'],round(t['net'],2),t['gain'],t['loss'],len(air),round(t['shift'],2),
                  [(v['t'],round(v['x'],1),round(v['y'],1))for v in air][:6],
                  sorted(set(m['action'].split(' · ')[0] for m in t['marks'] if 'Released'not in m['action'])))

def render(keys):
    import side_by_side,findings
    events=[];summary=[]
    for key in keys or trials:
        clips=[];marks=[];counts=[]
        for path,t,caption,air in series(key):
            assert t['ended'] and not missing(path.name),path
            if not t['use']:assert t['paid']==0 and not t['marks']
            else:assert t['possible'] and t['marks']
            from_point=lambda a:'，'.join(f'{i:.2f}'for i in a)
            cost=t['paid']
            effects=[m for m in t['marks'] if m['hp']>0]
            hit=sum(m['hp']for m in effects)
            shots=len(air)
            markers=t['marks']
            def happens(code):return any((' '+code+' ·')in v['action']for v in markers)
            shift=t['shift']
            changed=shift>=0
            title=trials[key][0]
            counts.append(shots)
            if key=='channel':
                assert happens('WaterReached')==(t['slot']==0)
                note=('雷触水' if happens('WaterReached') else '旱岸')+f' · 高处出手 {shots} 次'
            elif key=='frost':
                if t['slot']==2:assert happens('Obstacle')
                if t['slot']==1:assert shots and all(abs(e['x'])>6.5 or abs(e['y'])>5.5 for e in air)
                if t['slot']==3:assert not t['use'] and not shots and not cost
                note=('触墙' if happens('Obstacle')else f'引冰 {shots} 次')+f' · 实伤 {hit}'
            elif key=='spring':
                assert happens('Healed')==(t['slot']==0)
                note=f"回春 {sum(1 for v in markers if ' Healed ·' in v['action'])} 次 · 凝珠 {shots} 次"
            elif key=='guard':
                assert happens('Blocked')==(t['slot']==0)
                note=('格挡' if happens('Blocked')else'未格挡')+f' · 火球 {shots} 次'
            elif key in ('smoke','ashes','incense'):
                assert changed==(t['slot']==(0 if key=='ashes' else 1))
                note=('驱毒' if changed else '留毒')+f" · 实伤 {hit}"
            elif key in ('gear','rabbit') and t['slot']==1:
                assert changed and t['sealedOff']
                note=f"{shift:.2f} 秒封口 · 放出 {shots} 次"
            else:note=f'放出 {shots} 次 · 实伤 {hit}'
            if not t['use']:note='未受理 · 未扣费'
            for e in markers:events.append([title,caption,e['t'],e['action'],e['target'],e['hp'],*map(lambda v:round(v,3),(e['x'],e['y'],e['z'])),path.name])
            summary.append([title,caption,t['use'],t['possible'],round(cost,3),round(t['net'],3),t['gain'],t['loss'],hit,shots,round(shift,3) if changed else '',
                from_point(t['setup'][:2]),from_point(t['setup'][2:4]),from_point(t['setup'][4:]),from_point(t['station'][:2]) if t['mount'] else '',t['camera'],t['rise'],path.name,t['id']])
            clips.append((path,t,caption,note))
            marks.append(markers)
        assert len(clips)==len(trials[key])-2,key
        assert len({(tuple(t['setup']),t['camera'],t['rise'],t['tier'],t['basis'])for _,t,*_ in clips})==1
        if key!='sword':assert len({t['id'] for _,t,*_ in clips})==1
        if key in ('gear','rabbit'):assert counts[0]>counts[1]>0 and counts[2]==0,(key,counts)
        if key in ('image','spring','guard'):assert counts[0]>0 and counts[1]==0,(key,counts)
        if key=='spark':
            assert counts[0]>counts[1]>0 and counts[2]>counts[1]
            assert any(e['t']>clips[2][1]['shift'] and e['y']>3.6 and 'Released' in e['action'] for e in marks[2])
        if key=='sword':assert counts[0]==counts[1] and counts[0]>1
        side_by_side.comparison('source_'+key,trials[key][0],'化神 · 借势出招','obstacles',clips)
    if not keys:
        findings.export('借势与离手','试招 依托 受理 预检 离手实付 净耗 施术者净恢复 靶净失血 法术实伤 高处发出次数 改变条件秒 本人相对坐标 靶相对坐标 指向 依托相对坐标 镜头半高 抬高 试场 成品',summary)
        findings.export('借势触点','试招 依托 时间秒 事件 对象 实伤 横坐标 纵坐标 高度 试场',events)

if __name__=='__main__':
    what,*keys=sys.argv[1:]
    if what in ('take','fix','pick'):
        p.record.script=script
        p.run(keys if what=='pick'else(tag for tag in runs(keys)if what=='take'or missing(tag)))
    elif what=='render':render(keys)
    elif what=='report':report(keys)
    else:print([tag for tag in runs(keys)if missing(tag)])
