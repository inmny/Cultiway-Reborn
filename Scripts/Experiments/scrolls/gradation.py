"""只比较在场的合相，支线与兵器分别由装配、接法和兵器试场核对。"""
import sys,json
import reprise as p
source=p.script
def script(name):
    base=source('brushes')
    head=base[:base.index('var kind=T("Visuals.PixelFx.InkPattern")')]
    rows=[]
    for k,d in p.catalog()['volumes'].items():
        if k in p.arms.melee:continue
        forms=[{a:t[a] for a in ('id','level','parts','title')} for t in d['forms']if not t['extra']]
        if forms:rows.append(dict(school=k,forms=forms))
    body=(p.here/'gradation.inc').read_text().replace('__RUNS__',json.dumps(rows,ensure_ascii=False).replace('"','""'))
    return head+body
def report(deliver):
    import findings as f
    data=json.loads((p.out/'gradation'/'gestures.json').read_text())
    matches=[(v['family'],v['to'])for v in data if not v['different']]
    print('相邻',len(data),'同位同形',matches,'只剩一位时相同',sum(v['last']==0 for v in data))
    if deliver:
        assert not matches and len(data)==293
        f.export('相邻进阶的形变','门路 阶次 前式 后式 前式阵位 后式阵位 归一尺寸取样次数 构形不同次数 单席取样次数 各余一位仍不同的次数 只留第一位不同 只留中位不同 只留末位不同',[
            [f.schools[v['family']],v['grade'],v['from'],v['to'],v['previous'],v['parts'],12,v['different'],36,v['last'],*v['ends']]for v in data])
if __name__=='__main__':
    if 'take'in sys.argv:
        p.record.script=script;p.run(['gradation'])
    report('publish'in sys.argv)
