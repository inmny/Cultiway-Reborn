"""从一次真实破阵分出两路。左路保存后不停战，右路读回同一现场。两画面在存档之前共用原帧。"""
from pathlib import Path
import sys
import reprise as p,stage
here=Path(__file__).resolve().parent
original=p.script
cases='bramble_grove well_prison sky_fence fulgur_net ice_cell'.split()
def script(tag):
    key=tag.split('-')[1]
    source=stage.fresh(original('breach-'+key+'-save'))
    scene=source[:source.index('if(persist){\n string checkpoint=await Save();')]
    scene=scene.replace('const bool persist=true;','''lens=8.13f;lookAt=center+Vector2.up*1.46f;
Time.captureFramerate=20;Config.setWorldSpeed("x1",false);
Camera.onPreCull+=Lock;Lock(camera);
foreach(var v in panels)if(v)v.enabled=false;
foreach(var cloud in clouds)if(cloud)cloud.enabled=false;
try{''')
    scene=scene.replace('double started=map.getCurWorldTime();','''double started=map.getCurWorldTime();
int beginFrame=0;
async Task Until(Func<bool> done){
    Config.paused=false;
    for(int tick=0;tick<720&&!done();tick++){
        await Game.NextFrame();
        if(map.getCurWorldTime()-started>=(frameNo-beginFrame)*.05)Collect();
    }
    Config.paused=true;
    Check(done(),"守候时限");
}''').replace('await RunFor(.25f);','await Until(()=>map.getCurWorldTime()-started>=.25);').replace(
    'await Game.WaitUntil(()=>Cell(ring,"Mask")>0||map.getCurWorldTime()-started>1.01,300);',
    'await Until(()=>Cell(ring,"Mask")>0||map.getCurWorldTime()-started>1.13);')
    verify=source[source.rindex(' ring=Flight(basis);'):source.index('var id=ring.Id;')]
    rest=(here/'fracture.inc').read_text()
    return scene+rest.replace('__READBACK__',verify)
def compare(request):
    import side_by_side as compare
    for key in request:
        tag='fracture-'+key
        first,second=[compare.read(tag,i) for i in (0,1)]
        a,b=first[1],second[1]
        assert not a['persist'] and b['persist'] and a['cut']==b['cut']
        table=['mask','placed','leftGuard','first','other','before','opposing','paid','castNo']
        assert all(a[k]==b[k] for k in table),tag
        duo=[]
        for d,r in (first,second):
            assert r['safe']==0 and r['hurt']>0 and r['ended']
            duo.append((d,r,'读回现场'if r['persist']else '原地继续',
                        f"{r['cutAt']:.2f} 秒存档  ·  缺口无伤，另一侧实伤 {r['hurt']}"))
        print(tag,'原地及读回',[(r['hurt'],[(v['HealthLost'],round(v['t'],3))for v in r['later']]) for r in (a,b)])
        title=p.catalog()['originals'][a['basis']]['title']
        compare.comparison('breach_'+key,title+' · 破阵留隙','金丹 · 断边存读','obstacles',duo)
if __name__=='__main__':
    task,*keys=sys.argv[1:]
    if task=='take':
        p.record.script=script
        p.run('fracture-'+k for k in (keys or cases))
    if task=='compose':compare(keys or cases)
