"""将受术者放在同一圈的不同边上。只看正式触点。已有位移的七杀斩另记离位，不强行拉回。"""
import sys,json
import reprise as p,stage,side_by_side,findings
groups={'seal':'mandate-13','flags':'mandate-3','petals':'mirage-12','steel':'hostility-7','bone':'ossuary-7'}
def script(tag):
    which=tag.split('-')[1]
    src=stage.bank(p.capture('post-'+groups[which]))
    src=src.replace('lookAt=center+Vector2.up*upward;lens=framed;', 'framed=8.8f;upward=.95f;lookAt=center+Vector2.up*upward;lens=framed;')
    mark='  if(!ok&&spell==null'
    assert src.count(mark)==1
    src=src.replace(mark,(p.here/'borders.inc').read_text()+mark)
    return src.replace('var row=new{sample,words,','var row=new{walls,half,fraction,assigned,aimPoints,checks,traces,last=scouts.Select((unit,n)=>Vector2.Distance(unit.current_position,places[n])).ToArray(),sample,words,')
def shots(key):
    path,r=side_by_side.read('border-'+key)
    n=r['walls']
    landed=[sum(m['action'].startswith('V4 Actor ·')and m['target']==unit for m in r['marks'])for unit in r['assigned']]
    print(key,r['title'],r['half'],r['fraction'],n,'面',landed,'触身','格',[round(v,2)for v in r['last']],r['checks'],'点')
    assert r['checks']==9*sum(j*j for j in range(1,n+1))
    if key!='steel':assert landed==[n,0,1,n-1]
    return path,r,landed
def export(keys,render):
    data=[];frames=[]
    for key in keys or groups:
        d,r,hits=shots(key)
        frames.append((d,r,r['title'],'接触 '+' / '.join(map(str,hits))))
        data.append([r['title'],r['walls'],round(r['half'],3),r['fraction'],*hits,*map(lambda n:round(n,2),r['last']),r['checks'],d.name])
    if render and not keys:
        assert len({(round(t['camera'],2),round(t['rise'],2),tuple(t['setup']))for _,t,*_ in frames})==1
        side_by_side.comparison('turn_edges','阵中试步 · 逐面收拢','金丹 · 阵心、首边、次边与末边','obstacles',frames)
        findings.export('逐面缩阵','术名 边数 外圈半径 截面相对位置 阵中接触数 首边接触数 次边接触数 末边接触数 阵中位移 首边位移 次边位移 末边位移 截面采样量 试场',data)
if __name__=='__main__':
    act,*items=sys.argv[1:]
    if act=='take':
        p.record.script=script;p.run('border-'+k for k in items or groups)
    elif act in ('report','render'):export(items,act=='render')
