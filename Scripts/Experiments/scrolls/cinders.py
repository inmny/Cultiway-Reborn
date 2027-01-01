"""大范围落火逐格成立，余火画面共用有限的落点。试场包括机关自行还击。"""
import json,sys,shutil,collections
import film,editions,reel,appendix,side_by_side,findings,stage
p=editions.p
scenes={'orb':'post-hand-6','pause':'post-hand-34','thread':'post-doll-0','flag':'post-array-0',
        'dome':'lesson-array-3w1','flight':'lesson-evocation-2w0'}
def seal():
    records=reel.collect()['post']
    notes=editions.issued()
    for label,code in scenes.items():
        a,k,j=code.split('-')
        if a=='lesson':
            d,r=notes[k,j]
        else:
            stamp=p.catalog()['volumes'][k]['lessons'][0]if k!='hand'else appendix.banks()[k][int(j)][1]
            d,r=records[stamp]
        out=p.out/('ashes-'+label)
        if out.exists():continue
        out.mkdir()
        if film.streamed(d):
            film.archive(d,out)
        else:
            for n in range(r['start'],r['frameNo']):
                name=f'{n:05d}.jpg'
                shutil.copy2(d/name,out/name)
        (out/'proof.json').write_text(json.dumps([{**r,'snapshot':d.name}],ensure_ascii=False))
        (out/'original.script').write_bytes((p.out/(d.name+'.script')).read_bytes())
        print(label,d.name,r['title'],r['start'],r['frameNo'])
def script(tag):
    code=scenes[tag.split('-')[1]]
    src=editions.script(code)if code.startswith('lesson-') else stage.bank(appendix.testbed(code)if '-hand-'in code else p.capture(code))
    body="""
var noteCounts=new List<object>();
var activeCasts=new Dictionary<long,Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
void CountGround(){
  foreach(Cultiway.Content.Visuals.PixelFx.PixelWorldCast localCast in Flying()){
    activeCasts[localCast.Id]=localCast;
    var ink=Read(localCast,"Visuals");if(ink==null)continue;
    if(Read(ink,"echoes")is not IEnumerable atlas)continue;
    var picture=atlas.Cast<object>().Where(o=>Read(o,"GroundRank") is float rank&&rank>=0).ToList();
    foreach(var family in picture.GroupBy(o=>((Delegate)Read(o,"Pattern")).Method.Name)){
       var coords=family.Select(o=>(Vector2)Read(Read(o,"Pose"),"At")).ToArray();
       float least=float.MaxValue;
       for(int l=0;l<coords.Length;++l)for(int r=0;r<l;++r)least=Mathf.Min(least,(coords[l]-coords[r]).sqrMagnitude);
       noteCounts.Add(new{frameNo,localCast.Id,localCast.Definition,which=family.Key,least,
            cells=coords.Select(u=>new[]{u.x,u.y}).ToArray()});
    }
  }
}
"""
    src=src.replace('void Collect(){',body+'\nvoid Collect(){\n CountGround();')
    insert="""FileOf("footfall",new{noteCounts,traces=activeCasts.Values.Select(wave=>new{wave.Id,wave.Definition,
       ignitions=wave.Facts.Where(v=>v.Phase.Contains(" Ignited ·")).Select(v=>new[]{v.Point.x,v.Point.y}).ToArray(),
       hit=wave.Facts.Sum(v=>v.HealthLost)}).ToArray()});"""
    return src.replace('FileOf("proof",',insert+'\n   FileOf("proof",')
def report(keys=(),render=False):
    rows=[]
    frames=[]
    for key in keys or scenes:
        root,r=side_by_side.read('char-'+key)
        old,b=side_by_side.read('ashes-'+key)
        data=json.loads((root/'footfall.json').read_text())
        by={c['Id']:c for c in data['traces']}
        total=sum(len(c['ignitions']) for c in by.values())
        marks=data['noteCounts']
        largest=max((len(m['cells']) for m in marks),default=0)
        sources=sorted({m['Definition'] for m in marks})
        print(key,total,largest,sources,r.get('crest'),b['loss'],r['loss'])
        assert largest<=8
        for m in marks:
            assert m['least']>=3.79
            if m['which']=='ScorchedKernel' and by[m['Id']]['ignitions']:
                assert all(v in by[m['Id']]['ignitions'] for v in m['cells'])
        assert r['ended']and all(r[field]==b[field] for field in ('tier','basis','camera','rise','paid','id'))
        def visits(q):return collections.Counter(e['action'].split(' ·')[0]for e in q['marks'])
        assert visits(r)==visits(b)and b['loss']==r['loss'],key
        if key=='dome':assert r['crest'] and r['figure']==r['parent']
        if key in ('orb','pause'):assert total>8 and largest
        rows.append([r['title'],r['basis'],key,total,largest,len(marks),','.join(sources),b['paid'],r['paid'],b['loss'],r['loss']])
        if key in ('orb','thread','dome'):
            name='周天大阵' if key=='dome' else r['title']
            frames.extend([(old,b,name+' · 本轮初稿','逐格显现'),(root,r,name+' · 调整后',f'{total} 格起火 · 余势至多 {largest} 处')])
    if render and not keys:
        findings.export('火痕与余烬','术名 所本 试场 实际点燃 单招同一笔余势峰值 取样拍数 余火来源 早期实付 现在实付 早期损血 现在损血',rows)
    if render:
        for i,k in enumerate(x for x in (keys or scenes)if x in ('orb','thread','dome')):
            side_by_side.comparison('sparks_'+k,frames[2*i][2].split(' ·')[0]+' · 余烬落何处','本轮两次录制 · 原速','obstacles',frames[2*i:2*i+2])
if __name__=='__main__':
    act,*items=sys.argv[1:]
    if act=='take':
        p.record.script=script
        p.run('char-'+q for q in items or scenes)
    elif act=='seal':seal()
    else:report(items,act=='render')
