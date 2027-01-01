"""一幅原件，两岸三格。核对实地通行、在途拆画与收桥。"""
import sys,turns,side_by_side,findings
p=turns.p
def script(tag):
    src=turns.script('ford-3'+('-south' if tag.endswith('south')else'')).replace('setWorldSpeed("x2"','setWorldSpeed("x1"')
    start=src.index('   var row=new{span,bridgeTiles')
    end=src.index('\n }\n return new{dir,count,failed};',start)
    return src[:start]+(p.here/'crossing.inc').read_text()+'\n  }'+src[end:]
def report(tag,render):
    rows=[]
    captions=['照常过桥','读回过桥','桥上毁画','桥头填岸']
    grid=[]
    for slot,caption in enumerate(captions):
        d,r=side_by_side.read(tag,slot)
        print(slot,r['identity'],r['accepted'],r['seenCells'],r['decks'],r['leftOnPaper'],r['over'],r['vanish'],r['surfaces'])
        rows.append(r)
    first=rows[0]
    log=[]
    for slot,r in enumerate(rows):
        take=r['identity']
        route=r['route']
        for k in 'workId carrier guest holder route beforeId goalId cutAt cut tier id basis paid camera rise span'.split():assert r[k]==first[k],k
        assert r['modeIndex']==slot and len(route)==3 and r['ended'] and r['bodyAlive']
        assert take['source']==r['carrier']and take['author']==take['stampOwner']==r['holder']
        assert take['same']and take['cross']==r['beforeId']and take['decks']==3
        assert abs(take['power']-r['remainder'])<.01 and abs(take['ink']-first['identity']['ink'])<.001
        path=[r['beforeId'],*route,r['goalId']]
        assert r['seenCells'][:len(path)]==path and r['over']>r['sent'] and r['arrived']==r['goalId']
        assert abs((r['frameNo']-r['start'])/20-r['elapsed'])<.093
        r['extraEvents']=[[r['cutAt'],'落笔后存档'],[r['sent'],'去对岸'],[r['over'],'上岸']]
        note='三格可行'
        if slot<2:assert r['decks']==r['leftOnPaper']==3
        else:
            assert r['workChanged']>0 and r['vanish']>=r['over']>r['workChanged']
            assert r['decks']==r['leftOnPaper']==0 and r['dry']==(slot==3)
            assert all(x['left']>0 for x in r['changeLog'] if x['cell']in route)
            assert all(u.startswith('shallow_waters/')for u in r['surfaces'][int(slot==3):])
            r['extraEvents'].extend([[r['workChanged'],'撤画' if slot==2 else '填岸'],[r['vanish'],'收桥']])
            note='人过桥收' if slot==2 else '岸留桥收'
        grid.append((d,r,captions[slot],note+' · '+str(round(r['over'],2))+' 秒上岸'))
        log.append([captions[slot],r['workId'],take['author'],take['stampOwner'],take['source'],take['grade'],take['ink'],
          r['guest'],r['cutAt'],r['sent'],r['workChanged'],r['over'],r['vanish'],str(r['seenCells']),r['decks'],str(r['surfaces']),tag])
    if render:
        findings.export('画桥收放','情形 原件 作者 持印 载体 笔数 供养 行人 存点 起步 干预 上岸 收桥 走过地块 余板 地表 试场',log)
        side_by_side.comparison('bridge_after','画桥 · 人过而后收笔','落桥后存档 · 行人自行寻路','obstacles',grid)
if __name__=='__main__':
    act,*keys=sys.argv[1:]
    for tag in keys or ['passage-east']:
        if act=='take':
            p.record.script=script;p.run([tag])
        else:report(tag,act=='render')
