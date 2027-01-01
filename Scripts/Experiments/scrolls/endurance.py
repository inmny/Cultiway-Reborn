"""按各组正片的对手、种子和门路加拍满血场。原本已满血的四组法师拉远距离。入场不加生命特质，后续不指定任何动作。"""
from pathlib import Path
import duels,sys,json
p=duels.p

def names(indices=()):
    for n,line in enumerate((Path(__file__).parent/'battles.txt').read_text().splitlines()):
        if indices and n not in indices:continue
        _,i,a,b,hp,gap,seed,*flags=line.split('-')
        assert int(i)==n and duels.roster[n][1:]==(a,b)
        flags=[x for x in flags if x not in ('stout','retinue')]
        if n==38:flags.append('line')
        if int(hp)==0:
            assert 31<=n<=34
            gap='8.2';flags.append('wide')
        if n in (0,35,38):flags.append('today')
        yield '-'.join(('fight',i,a,b,'0',gap,seed,*flags,'healthy'))

def script(tag):
    assert tag.endswith('-healthy')
    src=duels.script(tag)
    # 抄录实际能量余数，死亡后不再访问已离场的人物。不改变控制、冷却和收支。
    start='var pair=new[]{first,second};'
    meter='sample.Add(new{t=elapsed,left='
    assert start in src and meter in src
    return src.replace(start,"""
 foreach(var unit in new[]{first,second}){
   Check(unit.isAlive()&&unit.getHealth()==unit.getMaxHealth()&&!unit.hasTrait("super_health"),"满血开局不符");
 }
 var pair=new[]{first,second};""").replace(meter,"""sample.Add(new{t=elapsed,
     breathA=aLive?Energy(left,firstArt):-1f,breathB=bLive?Energy(right,secondArt):-1f,left=""")

def report(paths):
    import bouts
    rows=[]
    for name in paths:
        path=p.out/name/'duel.json'
        if not path.is_file():
            print('未录',name);continue
        d=json.loads(path.read_text())
        assert d['limit']==0 and all(q['health']==q['max']for q in d['learned']),name
        school,_=bouts.compress(d,path.parent)
        scores=[]
        for j,actor in enumerate(school):
            energy=[r[('breathA','breathB')[j]]for r in d['sample']]
            last=next(round(h)for h in reversed(energy)if h>=0)
            scores.append(f"{actor['title']} {actor['max']}→{actor['left']} 余力 {last} 本门 {len(actor['nativeCast'])}")
        rows.append((int(name.split('-')[1]),' · '.join(scores),round(d['elapsed'],1),
            '决' if d['fallen'] else '散' if d['departed'] else '时限'))
    for row in rows:print(*row)
    print('总数',len(rows),'已分胜负',sum(row[-1]=='决'for row in rows))
if __name__=='__main__':
    args=sys.argv[1:]
    shots=list(names([int(s)for s in args[1:]]))
    if args[0]=='draft':
        for name in shots:(p.out/('full-'+name.split('-')[1]+'.check')).write_text(p.camera_view(name,script(name)))
    elif args[0]in ('shoot','fix'):
        from chronicles import complete
        p.record.script=script
        p.run(name for name in shots if args[0]=='shoot' or not complete(name))
    elif args[0]=='report':report(shots)
    else:print('\n'.join(shots))
