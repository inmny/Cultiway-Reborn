"""双向渡门按原本的门沿、关系、停留和冷却走。另观测途中火球经过时停域的暂停时长。"""
import json,sys
import stage,reprise as p,appendix,findings,side_by_side
here=p.here
def trial(style,mode):
    magic=style=='magic'
    raw=stage.bank(p.capture('post-summoning-2'))if magic else stage.bank(appendix.testbed('post-hand-30'))
    lead=(here/'door.inc').read_text().replace('__MODE__',mode)
    cut='var handle=ResolveMove(person,id);'if magic else 'var h=ResolveMove(p,id);'
    assert raw.count(cut)==1
    raw=raw.replace(cut,lead+cut)
    if magic:
        marker='    if(capture&&map.getCurWorldTime()-began'
        assert marker in raw
        raw=raw.replace(marker,'    Encounter(map.getCurWorldTime()-began);\n'+marker)
        raw=raw.replace('if(basis=="v4.translocate")Check(Vector2.Distance(b.current_position,point)<1.39f,',
                        'if(basis=="v4.translocate"&&crossingMode==1)Check(Vector2.Distance(b.current_position,point)<1.39f,')
        raw=raw.replace('lookAt=center+Vector2.up*upward;lens=framed;', 'framed=7.95f;upward=1.11f;lookAt=center+Vector2.up*upward;lens=framed;')
        at='var row=new{'
    else:
        raw=raw.replace('ally_portal"){\n   aim+=Vector2.right;', 'ally_portal"){\n   aim=origin+Vector2.right*7.45f;')
        raw=raw.replace('var age=map.getCurWorldTime()-began;', 'var age=map.getCurWorldTime()-began;\n    Encounter(age);')
        raw=raw.replace('lookAt=center+Vector2.up*rise;lens=scale;', 'rise=1.11f;scale=7.95f;lookAt=center+Vector2.up*rise;lens=scale;')
        raw=raw.replace('if(key=="ally_portal"&&moved>1.39f)',
            'if(key=="ally_portal"&&((moved<=1.39f)!=(crossingMode==1)||eventsSeen.Count!=1+crossingMode))')
        at='evidence.Add(new{'
    assert raw.count(at)==1
    return raw.replace(at,at+'membersAtGate,journey,entrance,eventsSeen,footAt,crossingMode,reached=previousAt.Select(t=>new[]{t.x-center.x,t.y-center.y}).ToArray(),')
def script(tag):
    _,style,n=tag.split('-')
    return clock(n) if style=='clock'else trial(style,n)
def listof(kinds):
    for k in kinds or ['magic','river','clock']:
        for i in range(2):yield 'door-'+k+'-'+str(i)


def clock(n):
    raw=stage.bank(appendix.testbed('post-hand-34'))
    raw=raw.replace('aim=center;Stay(b,center+Vector2.right*4.87f);',
        'aim=center+Vector2.up*'+('7.14f' if n=='1'else '0f')+';Stay(b,center+Vector2.right*4.87f);')
    raw=raw.replace('lookAt=center+Vector2.up*rise;lens=scale;', 'rise=3.15f;scale=11.62f;lookAt=center+Vector2.up*rise;lens=scale;')
    raw=raw.replace('   float minimum=','''   Cultiway.Content.Visuals.PixelFx.PixelWorldCast comet=null;
   float stopped=0;
   var journey=new List<object>();
   float minimum=''')
    raw=raw.replace('    if(age>=','''
    if(fired){
        if(comet==null)comet=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().Single(c=>c.Definition=="v4.fireball"&&Read(c,"Caster")==b);
        if(!comet.Finished&&((IEnumerable)Read(Read(comet,"runner"),"Parts")).Cast<object>().FirstOrDefault() is object unit){
            var freeze=Convert.ToSingle(Read(unit,"PausedSeconds"));
            var coord=(Vector3)Read(Read(unit,"Frame"),"Position");
            stopped=Mathf.Max(stopped,freeze);
            journey.Add(new{age,freeze,x=coord.x-center.x,y=coord.y-center.y,coord.z});
        }
    }
    if(age>=''')
    return raw.replace('   evidence.Add(new{','''   Check(fired&&comet!=null&&comet.Finished,"火球没有落尽");
   var crossing=comet.Facts.Select(q=>new{action=q.Phase,t=q.WorldTime-began,target=q.Target,hp=q.HealthLost}).ToArray();
   evidence.Add(new{aid="v4.fireball",crossing,stopped,journey,''')


def report(keys,write=False):
    crossing=[];times=[];gates=[];freeze=[]
    for tag in listof(keys):
        d,r=side_by_side.read(tag)
        _,who,n=tag.split('-');n=int(n)
        if who=='clock':
            release=next(e['t'] for e in r['crossing'] if 'Released'in e['action'])
            hit=next((e['t'] for e in r['crossing'] if 'Damage'in e['action'] and e['target']==r['caster']),-1)
            stop=r['stopped']
            print(who,n,stop,release,hit,r['self'])
            assert r['fired']and hit>release and (stop>1)==(n==0)
            z=dict(r)
            z['extraEvents']=[[release,'火球离手'],[hit,'火球命中']]
            if stop>0:
                z['extraEvents'].append([next(q['age']for q in r['journey']if q['freeze']>0),'火球停住'])
                z['extraEvents'].append([next(q['age']for q in r['journey']if q['freeze']>=stop-.001),'火球续行'])
            freeze.append((d,z,['穿过时停','错开法域'][n],f'停 {stop:.2f} 秒 · {hit:.2f} 秒中招'))
            times.append([tag,release,round(stop,4),hit,r['self'],r['caster']])
            continue
        counts=[sum(q['member']==j for q in r['eventsSeen'])for j in range(3)]
        title='传送'if who=='magic'else '渡门'
        print(title,n,r['entrance'],counts,r['reached'],r['footAt'])
        assert counts==[n,1,0] and r['reached'][2]==r['entrance'][2]
        assert abs(r['reached'][1][0]+2)<.01
        assert abs(r['reached'][0][0]-(4 if n else -2))<.01
        if n:assert 0<r['footAt']<next(q['t']for q in r['eventsSeen']if q['member']==0)
        z=dict(r)
        z['extraEvents']=[[q['t'],['近门同伴通过','远门同伴返回'][q['member']]]for q in r['eventsSeen']]
        if n:z['extraEvents'].append([r['footAt'],'试着踏入'])
        gates.append((d,z,title+(' · 近处踏进'if n else' · 近处静候'),f'同伴过门 {sum(counts)} 人 · 拦住敌方'))
        for i,who in enumerate(('近门同伴','远门同伴','近门来敌')):
            at=[u for u in r['eventsSeen']if u['member']==i]
            crossing.append([title,tag,who,r['membersAtGate'][i],*r['entrance'][i],*r['reached'][i],len(at),round(at[0]['t'],4) if at else ''])
    if write and not keys:
        assert len({tuple(tuple(b)for b in r['entrance'])for _,r,*_ in gates})==1
        assert abs(times[0][1]-times[1][1])<.001 and times[0][-2]==times[1][-2]
        assert abs((times[0][3]-times[1][3])-times[0][2])<.075
        findings.export('渡门来往','术名 试场 位置 人物编号 起横 起纵 止横 止纵 实际通行次数 通过秒',crossing)
        findings.export('时停与火球','试场 离手秒 途中暂停秒 实际命中秒 损血 受术者',times)
        side_by_side.comparison('return_gate','两界借道 · 渡门与传送','双向通行与敌我','obstacles',gates)
        side_by_side.comparison('held_sun','时停 · 余焰复行','同一火球与法域','obstacles',freeze)
if __name__=='__main__':
    mode,*keys=sys.argv[1:]
    if mode in ('take','fix','pick'):
        p.record.script=script
        p.run(keys if mode=='pick'else(tag for tag in listof(keys)if mode=='take'or not(p.out/tag/'proof.json').exists()))
    elif mode in ('render','report'):report(keys,mode=='render')
