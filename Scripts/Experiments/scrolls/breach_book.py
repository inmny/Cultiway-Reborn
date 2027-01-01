"""以空缺阵位和未耗尽的挡面为存点。只在两手都能独立推进时保存。"""
import json,sys
import colonnade,side_by_side,findings
p=colonnade.p
def script(tag):
    kind,name,mode=tag.split('-')
    src=colonnade.script('court-'+name+'-'+mode).replace('setWorldSpeed("x2"','setWorldSpeed("x1"')
    if kind=='foe':
        # 狼群阵营是试场临时指派，读回后人会回到游民阵营。让守屏人和受护人均为本人原有阵营。
        src=src.replace('var foe=map.units.createNewUnit("wolf",GroundAt(x,y)','var foe=map.units.createNewUnit("human",GroundAt(x,y)')
        src=src.replace('var keeper=Human','a.addTrait("madness");a.setKingdom(map.kingdoms_wild.get("mad"));var keeper=Human')
    cut=src.index('   double began=map')
    end=src.index('  if(guest!=null&&guest.isAlive())Ready',cut)
    return src[:cut]+(p.here/'breach_book.inc').read_text()+'\n  }\n'+src[end:]
def report(names,render):
    rows=[]
    for name in names:
        d=p.out/name
        windows=json.loads((d/'window.json').read_text())
        print(name,'可存',windows['safe'],'最大挡力',windows['initialHold'],'缺位时机',windows['before'],'错位',len(windows['failures']))
        if not windows['safe']:
            if render:raise RuntimeError(name+' 没有独立留存的时点')
            continue
        clips=[]
        for i in (0,1):
            path,r=side_by_side.read(name,i)
            held=len(r['blocks'])
            cut=r['cutAt']
            info=[r['title'],r['loadBack'],r['castNo'],r['wardNo'],round(cut,4),r['size'],r['bits'],r['gap'],r['newBits'],
                r['initialHold'],r['holdAt'],r['left'],r['balance'],r['energyAfter'],r['spirit'],r['wardAfter'],
                r['firstLife'],r['firstBack'],r['otherLife'],r['otherBack'],r['vitality'],r['rejoined'],r['drift'],held,len(r['later']),r['loss'],r['net'],len(r['failures'])]
            rows.append(info)
            print(' '.join(str(round(q,4)if isinstance(q,float)else q)for q in info))
            r['extraEvents']=[[cut,'保存后读回'if i else '同一存点'],[r['blocks'][0]['t'],'首次挡住']]
            clips.append((d,r,'读回再战'if i else '原地继续',f'{cut:.2f} 秒存 · 挡力尚余 '+str(round(r['left'],2))))
        if render or name.startswith('foe-'):
            a,b=clips[0][1],clips[1][1]
            assert a['relation']==b['relation'] and a['relation']['opposed'] and a['relation']['hunted']
            assert a['relation']['wall']==a['relation']['protectedUnit']
            for field in ('castNo','wardNo','bits','gap','cut','cutAt','loss','size','vitality','rejoined','newBits','id'):
                assert a[field]==b[field],(name,field)
            for v in (a,b):
                assert v['bits']==v['gap']and v['newBits']==0 and v['vitality']==v['rejoined']and not v['failures']
                assert v['firstLife']==v['firstBack'] and v['otherLife']==v['otherBack']
                assert v['drift']<.005 and abs(v['energyAfter']-v['balance'])<.01 and abs(v['wardAfter']-v['spirit'])<.01
                assert 0<v['left']<v['initialHold'] and abs(v['left']-v['holdAt'])<.001
            assert abs(a['net']-b['net'])<.02
            assert len(a['later'])==len(b['later'])
            assert all(abs(x['Strength']-y['Strength'])<.001 for x,y in zip(a['later'],b['later']))
            def ledger(r):
                return [(q['action'],q['hp'],q['target']) for q in r['marks'] if any(q['action'].startswith('V4 '+x)for x in ('Blocked','Damage','Released','接续受理'))]
            assert ledger(a)==ledger(b),(ledger(a),ledger(b))
            if render:side_by_side.comparison('stored_'+name.split('-')[1],a['title']+' · 留住缺口','灵屏承力 · 同一存点','obstacles',clips)
    if render:
        findings.export('断阵与灵屏同存','成品 读档 出招号 守招号 存点秒 全部阵位 存前位置码 继续位置码 重生位置码 初始挡力 存前余力 恢复余力 施术者存前 施术者恢复 守者存前 守者恢复 攻方原气血 攻方读回气血 守屏人原气血 守屏人读回气血 受术者原气血 受术者读回气血 受术者偏移 存前拦截 后续拦截 最终损血 净耗 画面错位',rows)
if __name__=='__main__':
    what,*items=sys.argv[1:]
    tags=items or ['foe-'+k+'-1'for k in ('portico','gates','bridge','city')]
    if what=='take':
        p.record.script=script;p.run(tags)
    elif what in ('report','render'):report(tags,what=='render')
