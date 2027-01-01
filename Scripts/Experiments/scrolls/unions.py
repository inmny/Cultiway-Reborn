"""从两篇的实际施放明细取对照字幕。触发、支出、授术和实物变更须同时符合。"""
from pathlib import Path
import json,sys
import side_by_side as compare
import joins
import reel

terms={
    'blade_chorus':'弦音独奏','echo_song':'只取琴意','blood_temper':'剑不饮血',
    'running_script':'落笔续碑','living_ink':'只依墨形','bitter_dose':'散药救人',
    'bolt_forging':'有雷未蓄','grave_bloom':'原种生根','drunken_bronze':'醉步避敌',
    'oracle_stones':'只落本手','aether_house':'只借阵旗','vigor_blade':'近身发劲','spirit_body':'只运拳力',
}
def amounts(row,name):
    return [x['amount']for x in row['marks']if x['action'].startswith('V4 '+name+' ·')]

def proof(key,x,y,a,b):
    if x['route']=='Follow':
        assert x['id']==x['basis'] and y['id']!=y['basis'] and not x['use']and y['use']
        if key=='ice_mirror':
            assert amounts(x,'Intercepted')and amounts(y,'Intercepted')
            return '成功拦截','拦截后铺出霜滩'
        if key=='draw_poison':assert amounts(y,'StatusApplied')
        if key in ('river_lotus','fast_hour'):assert amounts(y,'Damage')
        return '耗灵 '+str(round(x['net'])),b+'接续 '+str(len(y['use']))+' 次   ·   耗灵 '+str(round(y['net']))
    assert x['id']==y['id'] and x['learned']==x['id'] and y['learned']==y['id']
    assert not x['use']and x.get('resumed',-1)<0 and not x.get('knowsAtStart')
    n=len(y['use'])
    if key=='blade_chorus':
        assert n==6 and round(y['net']-x['net'])==36
        return '弦音消耗 6','三拍六剑   ·   共耗灵 42'
    if key=='echo_song':
        assert n==2 and round(y['net']-x['net'])==10
        return '未引魂念','两拍唤魂   ·   共耗灵 16'
    if key=='blood_temper':
        assert not x['swell'] and y['swell']>0 and y['blood']>0 and amounts(y,'ResourceRestored')
        return '剑身未涨','取血 '+'%.2f'%sum(amounts(y,'ResourceRestored'))+'   ·   凝血养锋'
    if key=='running_script':
        assert amounts(x,'Repaired')and amounts(y,'Repaired')and not x['paper']and y['paper']==1
        return '续笔一处','续笔一处   ·   得符一纸'
    if key=='living_ink':
        assert not x['likeness']and y['likeness']
        return '依画成形','契兽入画   ·   '+{'rabbit':'兔','fox':'狐','wolf':'狼'}.get(y['likeness'],'实契兽')
    if key=='bitter_dose':
        assert y['gain']>0 and x['gain']>0 and len(amounts(y,'StatusApplied'))>len(amounts(x,'StatusApplied'))
        return f"友方回春 {x['gain']}",f"友方回春 {y['gain']}   ·   敌方另中毒"
    if key=='bolt_forging':
        assert not x['charge']and y['charge']==6
        return '雷落器外','原器积雷 '+str(round(y['charge']))
    if key=='grave_bloom':
        assert not x['remains']and y['remains']==1 and amounts(x,'Grown') and amounts(y,'Grown')
        return '原种生根   ·   未用遗骸','遗骸一份   ·   催生异种'
    if key=='drunken_bronze':
        t=amounts(y,'StatusApplied');initial=amounts(x,'StatusApplied')
        assert len(t)>len(initial)
        return '身法生效','借酒护身 %.2f 秒'%next(v for v in t if v not in initial)
    if key=='oracle_stones':
        assert y['firstCount']>x['firstCount']
        return f"起手 {x['firstCount']} 子",f"推演后起手 {y['firstCount']} 子"
    if key=='aether_house':
        assert not x['mana']and y['mana']>0 and n>0
        return '耗灵 %.0f'%x['net'],'阵上出弹 %d 次   ·   另耗法力 %.0f'%(n,y['mana'])
    if key=='vigor_blade':
        assert n>=1 and y['vigor']>0 and y['net']>0
        return '耗斗气 %.0f'%x['vigor'],'剑随拳出   ·   耗斗气 %.0f   ·   耗灵 %.0f'%(y['vigor'],y['net'])
    if key=='spirit_body':
        assert n>0 and y['yao']>0 and y['net']>0
        return '耗灵 %.0f'%x['net'],'随拳出爪 %d 次   ·   另耗妖力 %.0f'%(n,y['yao'])
    raise KeyError(key)

def join(key):
    if key=='walking_post':return compare.moving()
    earlier=compare.read('join-'+key+'-without')
    after=compare.read('join-'+key+'-cast')
    x=earlier[1];y=after[1]
    assert x['route']==y['route'] and x['basis']==y['basis'] and x['aid']==y['aid']
    catalog=reel.p.catalog()['originals']
    a=catalog[y['basis']]['title']
    b=catalog[y['aid']]['title']
    short,detail=proof(key,x,y,a,b)
    first=a if x['route']=='Follow' else terms[key]+' · 撤去'+b
    compare.comparison(key,y['title'],'化神 · '+a+'合'+b,'joins',[
        (*earlier,first,short),(*after,a+' ＋ '+b,detail)])
if __name__=='__main__':
    failures=[]
    for k in sys.argv[1:] or joins.schools:
        try:join(k)
        except Exception as e:
            failures.append(k);print('复查',k,repr(e))
    if failures:print('未交割',*failures);sys.exit(1)
