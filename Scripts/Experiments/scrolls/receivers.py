"""前招命中了谁，后招是否仍能笼住人。在同一施法位比较独靶和另有人守在落处的情况。"""
import sys,json,math
from pathlib import Path
import reprise as p,stage,appendix,returning,outcomes,reel
root=Path(__file__).parent
base=p.script
retreat='rivers-11 rivers-27 sabre-19 maw-11 altar-13 elixir-13 convoy-13'.split()
late={'rivers-27':2.24,'altar-13':2.35,'convoy-13':2.42}
roster={x.split()[0]:x.split()[1:]for x in (root/'receivers.txt').read_text().splitlines()}
def tag(prefix,key):return 'reach-'+key+'-'+prefix
def read(prefix,key):
    w=p.out/tag(prefix,key)/'proof.json'
    if w.is_file():
        r=json.loads(w.read_text())[0]
        if r['ended']:return w.parent,r
    return None,None
def at(first):
    _,row=read('single',first)
    if not row:return 1.38,.19
    clocks=row['witnesses']
    if clocks:
        closest=clocks[len(clocks)//3]
        return closest['cx'],closest['cy']
    event=outcomes.events(row,'post')
    if event and event[2]is not None:
        mark=next(m for m in row['marks']if m['t']==event[2]and 'Released'in m['action'])
        if mark.get('point'):return mark['point'][:2]
    return 1.38,.19

def script(name):
    _,school,j,kind=name.split('-')
    full='post-'+school+'-'+j
    river=school=='rivers';weapon=school in p.arms.melee
    raw=stage.bank(appendix.testbed(full) if river else base(full))
    prepare=''
    if kind not in ('single','revised'):
        x,y=at(school+'-'+j)
        around=f'center+new Vector2({x:.4f}f,{y:.4f}f)'
        if not weapon:
            prepare='''
foreach(int flank in new[]{1,-1}){
 var dest=__AT__+new Vector2(.49f,flank*.81f);
 var nearby=Human(GroundAt(1),2,"同阵人").Base;
 nearby.setKingdom(map.kingdoms_wild.get("mad"));
 nearby.addTrait("super_health"); nearby.setStatsDirty();nearby.updateStats();
 Stay(nearby,dest);nearby.setHealth(nearby.getMaxHealth());
 nearby.attack_timer=999;nearby.makeWait(15f);
 nearby.addAggro(a);a.addAggro(nearby);
 audience.Add(nearby);
}
'''.replace('__AT__',around)
        else:
            raw=raw.replace('    foreach(var a in others.Append(target)){',"""
    Second(spot+new Vector2(1.76f,.24f));Second(spot+new Vector2(3.21f,.18f));
    foreach(var a in others.Append(target)){""")
    if kind in ('return','late','pass','gone'):
        # 由第一轮记录选出发地和施放时刻。只发出一次引风步的正常操作，所有移动和承伤都由游戏处理。
        old=read('single',school+'-'+j)[1]
        send=old['witnesses'][0]['t']-.16
        dx,dy=at(school+'-'+j)
        departure=5.24
        prepare=prepare.replace('new Vector2(.49f,flank*.81f)',f'new Vector2({departure:.3f}f,flank*1.69f)')
        if kind in ('pass','gone'):
            send=2.319 if kind=='pass' else 2.87
            prepare=prepare.replace(f'new Vector2({departure:.3f}f,flank*1.69f)','new Vector2(-3.63f,flank*3.61f)')
        if kind=='late':
            send=late[school+'-'+j]
            prepare=prepare.replace(f'new Vector2({departure:.3f}f,flank*1.69f)','new Vector2(-1.29f,flank*5.23f)')
        prepare=prepare.replace(' Stay(nearby,dest);',''' Learn(nearby.GetExtend(),"v4.wind_step");
 Stay(nearby,dest);''')
        prepare+='bool marched=false;var stepsIn=new List<object>();'
        begin=f'''if(!marched && map.getCurWorldTime()-began>{send:.3f}){{
        marched=true;
        foreach(var soldier in audience.Skip(1)){{
           var swift=soldier.GetExtend();
           var stride=ResolveMove(swift,"v4.wind_step");
           var dest={around}+new Vector2(.08f,soldier==audience[1]?.31f:-.31f);
           float w=swift.GetCultisys<Xian>().wakan;
           bool accepted=ActiveAbilityService.TryUse(swift,stride,new ActiveAbilityTarget(null,dest,attackKingdom:soldier.kingdom),ActiveAbilityUseOrigin.Script);
           stepsIn.Add(new{{soldier.id,at=map.getCurWorldTime()-began,accepted,cost=w-swift.GetCultisys<Xian>().wakan}});
        }}
    }}'''
    observe=(root/'receivers.inc').read_text().replace('__PREPARE__','audience.AddRange(others);'if weapon else prepare)
    observe=observe.replace('__FOE__','target'if weapon else'b')
    if not weapon:
        place='  int start=frameNo,'
        raw=raw.replace(place,observe+'\n'+place)
        watch='    var age=map.getCurWorldTime()-began;' if river else 'if(capture&&map.getCurWorldTime()-began>='
        if kind in ('return','late','pass','gone'):raw=raw.replace(watch,begin+'\n    '+watch)
        raw=raw.replace(watch,'ObserveWave('+('cast'if river else'spell')+',map.getCurWorldTime()-began);\n    '+watch)
        row='   evidence.Add(new{' if river else '   var row=new{'
        raw=raw.replace(row,row+'audienceIds,setupFeet,witnesses,')
        raw=raw.replace('target=x.Target}).ToArray();','target=x.Target,point=new[]{x.Point.x-center.x,x.Point.y-center.y,x.Height}}).ToArray();')
    else:
        raw=raw.replace('    int start=frameNo;int hp=',observe+'\n    int start=frameNo;int hp=')
        raw=raw.replace('        int current=target.getHealth();','        foreach(var shot in casts)ObserveWave(shot,map.getCurWorldTime()-began);\n        int current=target.getHealth();')
        raw=raw.replace('    var row=new{school,','    var row=new{audienceIds,setupFeet,witnesses,school,')
    if kind in ('return','late','pass','gone'):raw=raw.replace('audienceIds,setupFeet,witnesses,','stepsIn,audienceIds,setupFeet,witnesses,')
    assert 'setupFeet,witnesses' in raw and raw.count('ObserveWave(')>=2,name
    return raw
if __name__=='__main__':
    returning.enable()
    task,kind,*picks=sys.argv[1:]
    todo=picks or (retreat if kind=="return"else list(late)if kind=="late"else list(roster))
    if task in ('take','fix'):
        p.record.script=script
        p.run(tag(kind,key) for key in todo if task=='take' or not read(kind,key)[1])
    if task=='report':
        for key in todo:
            d,r=read(kind,key)
            if not d:print(key,'未录');continue
            trial=outcomes.events(r,'post')
            _,accept,leave,hit,stop,why=trial
            print(key,*roster[key],len(r['witnesses']),r['net'],round(leave,3)if leave!=None else '未出',hit or why or '未中')
