"""同一个引风步的三个起手时点。按第一处真实脚点核对发光印记和牵回，不将本就没离位的角色算成失手。"""
import sys,json
import appendix,reel,side_by_side,findings,stage
p=appendix.p
def tags():
    for t in (56,102,146):
        for mode in ('base','w0','w1'):yield f'toecord-{mode}-{t}'
def script(tag):
    _,mode,delay=tag.split('-')
    raw=stage.bank(appendix.testbed('post-hand-35'if mode=='base'else 'words-hand-35-'+mode))
    raw=raw.replace('answerAt=.56;','answerAt='+str(int(delay)/100)+';')
    raw=raw.replace('   float minimum=','''   double moveAt=-1;
   var footprints=new List<object>();
   float peak=0;
   float minimum=''')
    raw=raw.replace('    if(age>=','''
    if(fired&&moveAt<0)moveAt=age;
    peak=Mathf.Max(peak,Vector2.Distance(end,b.current_position));
    if(footprints.Count==0&&Read(cast,"Visuals")is object screen&&Read(screen,"echoes") is IEnumerable echoes){
        foreach(object e in echoes)
        {
            if((Read(e,"Pattern")as Delegate)?.Method.Name!="FootInTime")continue;
            var point=(Vector2)Read(Read(e,"Pose"),"At");
            footprints.Add(new{age,x=point.x-center.x,y=point.y-center.y,actorX=b.current_position.x-center.x});
        }
    }
    if(age>=''')
    raw=raw.replace('evidence.Add(new{sample,','evidence.Add(new{moveAt,footprints,peak,sample,')
    raw=raw.replace('float minimum=key==','float minimum=key=="yesterday"?3.66f:key==')
    begin=raw.index('   if(key=="yesterday"){')
    end=raw.index('   if(key=="leach"&&',begin)
    return raw[:begin]+'''   Check(fired&&footprints.Count==1&&outcome.Contains("Actor"),"未留下真实脚印");
'''+raw[end:]
def report(subset,render):
    takes=[]
    audit=[]
    for tag in subset or tags():
        d,r=side_by_side.read(tag)
        mark=r['footprints'][0]
        t=next(q for q in r['marks'] if ' Actor ·' in q['action']and r['recipient']==q['target'])
        move=r['moveAt'];back=next((q for q in r['marks']if ' Pulled ·'in q['action'] and r['recipient']==q['target']),None)
        final=r['moved']+r['goal'][0]
        print(tag,'步',round(move,2),'印',round(t['t'],2),round(t['point'][0],3),'后到',round(mark['actorX'],3),'印记',round(mark['x'],3),'收势',round(final,3),'回牵',back and back['t'])
        assert abs(mark['x']-t['point'][0])<.001 and abs(mark['y']-t['point'][1])<.001
        assert r['peak']>.1
        if back:assert abs(back['point'][0]-mark['x'])<.22
        audit.append([tag,move,t['t'],t['point'][0],mark['x'],mark['actorX'],r['peak'],back and back['t'],final])
        title=reel.word(r['words']) if r['words']else'原式'
        r['extraEvents']=[[move,'引风步起'],[t['t'],'记下脚点']]
        takes.append((d,r,title+' · '+str(round(move,2))+' 秒起步',f"回牵 {back['amount']:.2f} 格" if back else '未回牵'))
    if render and not subset:
        assert any(x[-2] for x in audit)and not all(x[-2] for x in audit)
        assert len({tuple(r['home']+r['goal'])for d,r,*_ in takes})==1
        findings.export('记住的脚印','试场 踏步秒 首次接触秒 接触横坐标 脚印横坐标 处理时横坐标 最大离位 牵动秒 收势横坐标',audit)
        side_by_side.comparison('old_steps',p.catalog()['originals']['v4.yesterday']['title']+' · 一印三时','金丹 · 纵看引风步时机','obstacles',takes)
if __name__=='__main__':
    mode,*keys=sys.argv[1:]
    if mode=='take':
        p.record.script=script;p.run(keys or tags())
    elif mode in ('report','render'):report(keys,mode=='render')
