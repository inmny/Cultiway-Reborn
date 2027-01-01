"""按术、修为、成品、词条和收势逐项交叉核对实录。"""
import sys,re,collections
import reprise as p, takes, gaps

def load():
    seen={}
    bad={}
    for folder,row in gaps.clips():
        mode=folder.name.split('-')[0]
        if mode not in ('pre','post','ranks','words','opening') or 'sample' not in row:continue
        key=(mode,row.get('school'),row.get('sample'),row.get('tier'),','.join(row.get('words',[])))
        if (gaps.passed(row) or mode=="ranks" and row.get("blocked") and row.get("paid")==0) and row.get('practiced',row['tier'])==row['tier']:
            seen[key]=(folder,row)
        else:bad[key]=(folder,row)
    return seen,bad

def verify(m,keys,modes=('post','ranks','words'),write=False):
    seen,bad=load()
    retry=collections.defaultdict(set)
    counts=collections.Counter()
    before=p.archive() if 'pre'in modes else None
    for k in keys:
        if k in p.arms.melee:continue
        for mode in modes:
            # 重编后旧成品和现行成品的配方身份不同。只由旧卷核对旧片，按卷内位置与新片成对。
            registry=before if mode=='pre' else m
            for slot,tier,base,j,w in p.seq(k,mode,registry):
                key=(mode,k,j,tier,w)
                exp=base if not slot=='tier' and not slot.startswith('form') else registry['volumes'][k]['forms'][j-len(registry['volumes'][k]['lessons'])]['id']
                if key in seen:
                    folder,row=seen[key]
                    if mode=='words' or row['id']==exp:
                        counts[mode]+=1
                        continue
                row=(bad.get(key)or seen.get(key)or [None,{}])[1]
                issue='未拍摄' if not row else '境界' if row.get('practiced',tier)!=tier else '配方' if row.get('id')!=exp and not w else '施放'
                counts[issue]+=1
                retry[(mode,k)].add(j)
    if not write:print(dict(counts))
    return ['-'.join([mode,k,str(j)]) for (mode,k),group in retry.items() for j in sorted(group)]

def revise():
    # 常驻形态退让、轮廓和地面投影的改动只影响下列术目及已改动的合相。
    folder=p.record.root/'Source/Content/Combat/SkillV4'
    paintings=' '.join(t.read_text() for t in folder.glob('SchoolGestures.*.cs'))
    touched=set('precept mercy_step debt_net'.split())
    for term in re.split(r'\bart\("',paintings)[1:]:
        if any(x in term.split(';')[0]for x in ('Front.Thrust','Seat.Trace','B.FourFlags','B.Bone','B.Banner','B.ShadowTalisman')):
            touched.add(term.split('"')[0])
    m=p.catalog()
    for k in takes.archive('1,2,3,4,5'):
        v=m['volumes'][k]
        n=len(v['lessons'])
        picks=[j for j,i in enumerate(v['lessons']) if i[3:] in touched or m['originals'][i]['body']=='ScreenShape']
        for mode in ('post','words','ranks'):
            indexes=picks.copy()
            if mode=='post':indexes+=list(range(n,n+len(v['forms'])))
            if indexes:yield '-'.join([mode,k,*map(str,indexes)])

if __name__=='__main__':
    how=sys.argv[1]
    if how=='revise':rows=list(revise())
    else:
        rows=verify(p.catalog(),takes.archive(sys.argv[2]),sys.argv[3:]or('post','words','ranks'))
    if how in ('fix','revise'):p.run(rows)
    else:print(len(rows),' '.join(rows[:40]))
