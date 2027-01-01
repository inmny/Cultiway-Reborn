"""从洞天战场的共同原点实拍。两界之间存读暂停，镜头按本地时钟接上。"""
import glass,json,sys,reel
p=glass.p
scenes={
    'looking-return_mirror-fireball-direct':'返镜 · 迎着火来',
    'looking-return_mirror-fireball-direct-.55':'火迟半息 · 穿过镜位',
    'looking-cold_mirror-swarm-direct':'返照冰镜 · 四锋落霜',
    'looking-cold_mirror-swarm-twice':'同一剑阵 · 连读两次'}
def script(name):
    src=glass.script(name.replace('looking-','glass-',1))
    src=src.replace('try{\nvar groundFile=', 'int pace=Time.captureFramerate;\ntry{\nvar groundFile=')
    src=src.replace('var seed0=Read(from,"Foot");var seed1=Read(to,"Foot");','''
var initialLeft=(Vector3)Read(from,"Foot");
var initialRight=(Vector3)Read(to,"Foot");
var centre=(Vector2)(initialLeft+initialRight)*.5f;
Vector2 leftMark=(Vector2)initialLeft-centre,rightMark=(Vector2)initialRight-centre;
var clocks=new List<double>();
var footprints=new List<object>();
async Task TakeStation(){
    Call(worlds,"Focus",id);
    Config.paused=true;
    Camera.onPreCull-=Lock;
    var at=((Transform)Call(worlds,"EffectOrigin",id)).position;
    lookAt=(Vector2)at+centre+Vector2.up*.94f;
    lens=Mathf.Max(3.15f,(rightMark-leftMark).magnitude*.54f+1.48f);
    Camera.onPreCull+=Lock;
    Time.captureFramerate=20;Config.setWorldSpeed("x2",false);
    await Frames(4);Lock(camera);
    Check(Convert.ToInt64(Read(worlds,"FocusedInstanceId"))==id,"相机没有回到开局洞天");
}
await TakeStation();
var seed0=initialLeft;var seed1=initialRight;
''')
    src=src.replace('  string checkpoint=await Save();','''  Camera.onPreCull-=Lock;
  Time.captureFramerate=pace;
  string checkpoint=await Save();''')
    src=src.replace('  snapshots.Add(','''  await TakeStation();
  snapshots.Add(''')
    src=src.replace('  if(impact<0 || mode=="direct")continue;',"""
  if(Clock()-began >= frameNo/20d){
     clocks.Add(Clock()-began);
     var aa=(Vector3)Read(from,"Foot");var bb=(Vector3)Read(to,"Foot");
     footprints.Add(new{a=new[]{aa.x,aa.y},b=new[]{bb.x,bb.y}});
     Collect();
  }
  if(impact<0 || mode=="direct")continue;""")
    return src.replace('return record;',"""
Check((delay>0?stopped==0&&record.through>0:stopped>0&&record.loss>0)&&record.retained==0,"反照或收场不符");
Check(frameNo==clocks.Count&&Math.Abs(frameNo/20d-record.age)<.075d,"录像时钟不同步 "+frameNo+" / "+record.age);
var row=new{start=0,frameNo,elapsed=record.age,title=Heading(mirror),id=mirror,basis=mirror,reply=assault,
    camera=lens,rise=.94f,setup=new[]{leftMark.x,leftMark.y,rightMark.x,rightMark.y},tier=2,
    paid,net=record.net,record,clocks,footprints};
FileOf("proof",new[]{row});
return new{dir,frameNo,record.stopped,record.loss,record.through,record.age};
""")+"""
finally{Camera.onPreCull-=Lock;Time.captureFramerate=pace;ReleaseView();}
"""
def render():
    series=[]
    for name,title in scenes.items():
        d=p.out/name
        row=json.loads((d/'proof.json').read_text())[0]
        r=row['record']
        if series:
            first=series[0][1]
            assert all(row[key]==first[key]for key in ('camera','rise','setup','tier'))
        events=[]
        for t,save in enumerate(r['snapshots']):
            assert save['found']and save['frozen']
            events.append([save['age'],f'第{t+1}次读回'])
        hits=0;past=0;wounds=0
        for q in r['steps']:
            if q['releases']>past:events.append([q['age'],'释放 '+str(q['releases']-past)+' 份'])
            if q['stopped']>hits:events.append([q['age'],'截住 '+str(q['stopped']-hits)+' 道'])
            loss=q['loss']+q['through']
            if loss>wounds:events.append([q['age'],('来者' if q['loss'] else '立镜者')+'损血 '+str(loss-wounds)])
            hits=q['stopped'];past=q['releases'];wounds=loss
        row['extraEvents']=events
        label=f"拦下 {hits} · "+('反伤 ' if r['loss'] else '受伤 ')+str(wounds)
        series.append((d,row,title,label))
    a,b=[v[1]['record']for v in series[-2:]]
    assert len(b['snapshots'])==2 and all(a[k]==b[k]for k in ('loss','through','stopped','releases','net','due'))
    return reel.compose(reel.meta('obstacles','reflect','field',19),'obstacles','洞天试招 · 同位实拍','一镜照四锋','field',series,'金丹')
if __name__=='__main__':
    mode,*picks=sys.argv[1:]
    if mode=='render':print(render())
    elif mode=='take':
        p.record.script=script
        p.run(picks or scenes)
    else:raise ValueError(mode)
