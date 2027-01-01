"""保存已离开脚印但回牵尚未发动的那一瞬。检查读回后的相同编号、预警余时、脚点和效果。"""
import json,sys
import appendix,side_by_side,findings,stage
p=appendix.p

def script(name):
    _,t=name.split('-')
    src=stage.bank(appendix.testbed('post-hand-35')).replace('setWorldSpeed("x2"','setWorldSpeed("x1"')
    if t.startswith("foe"):
        src=src.replace('  Stay(a,origin);Stay(b,end);','  b.addTrait("madness");b.setKingdom(map.kingdoms_wild.get("mad"));Stay(a,origin);Stay(b,end);')
        t=t[3:]
    inc=(p.here/'recall_book.inc').read_text().replace('__AT__',str(int(t)*.01))
    start=src.index('   double began=map.getCurWorldTime();')
    stop=src.index('\n  }\n  foreach(var patient',start)
    return src[:start]+inc+src[stop:]
def report(keys,write=False):
    rows=[]
    for stamp in keys or ('foe96',):
        prefix='bookmark-'+stamp
        slots=[]
        for i in (0,1):
            d,r=side_by_side.read(prefix,i)
            foot=next(e for e in r['marks']if ' Actor ·'in e['action']and e['target']==r['visitor'])
            pulls=[e for e in r['marks']if ' Pulled ·'in e['action']and e['target']==r['visitor']]
            stamp=r['warnings'][0]
            cast=[r['title'],r['readBack'],r['owner'],r['visitor'],r['serial'],r['cutAt'],foot['x'],r['first'],r['continued'],
                stamp['x'],stamp['remaining'],len(pulls),pulls[0]['t']if pulls else '',r['finish'],r['current'],r['net'],r['loss']]
            print(cast)
            rows.append(cast)
            assert all(actor['actual']and actor['common']and actor['bodies']>=1 for actor in r['cause'])
            assert r['drift']<.01 and abs(r['current']-r['reserved'])<.01
            assert len(r['warnings'])==1 and abs(foot['x']-stamp['x'])<.001 and stamp['remaining']>0
            assert len(pulls)==1 and pulls[0]['t']>r['cutAt']and abs(r['finish']-stamp['x'])<.22
            r['extraEvents']=[[foot['t'],'记下脚点'],[r['cutAt'],'存档再来'if i else'同一存点']]
            slots.append((d,r,'读回'if i else '直行',f"{r['cutAt']:.2f} 秒存 · 回牵 {pulls[0]['n']:.2f} 格"))
        a,b=rows[-2:]
        assert a[2:8]==b[2:8] and abs(a[10]-b[10])<.041 and abs(a[12]-b[12])<.06 and abs(a[13]-b[13])<.04 and a[-1]==b[-1]
        if write:
            findings.export('记忆与读回','术名 读回 施术者 受术者 出手号 存点秒 原印横 存前横 接续横 印记横 印记余时秒 回牵数 回牵秒 收势横 余力 净耗 失血',rows)
            side_by_side.comparison('memory_after',a[0]+' · 一印等半息','存于踏步后 · 两路看收脚','obstacles',slots)
if __name__=='__main__':
    action,*items=sys.argv[1:]
    if action=='take':
        p.record.script=script;p.run('bookmark-'+k for k in items or ['foe96'])
    else:report(items,action=='render')
