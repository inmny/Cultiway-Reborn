"""一记原版抛起，随后只观察高度、离手、实际拨动和落地。低抛也保留被打断的完整过程。"""
import json,sys
import appendix,reel,side_by_side,findings
p=appendix.p
def script(tag):
    _,height,mode=tag.split('-')
    template='post-tile-116' if mode=='base'else 'words-tile-116-'+mode
    raw=appendix.testbed(template+('-low'if height=='low'else''))
    raw=raw.replace('var casterStart=caster.current_position;', '''var casterStart=caster.current_position;
        var heightLog=new List<object>();
        float prior=target.position_height;
        float impetus=target.velocity.z;
        double touchdown=-1;
        float maximum=prior;''')
    stamp='double age = World.world.getCurWorldTime() - started;'
    assert raw.count(stamp)==1
    raw=raw.replace(stamp,stamp+'''
            maximum=Mathf.Max(maximum,target.position_height);
            if(touchdown<0&&(!target.under_forces||target.position_height<=0))touchdown=age;
            heightLog.Add(new{age,h=target.position_height,air=target.under_forces,
               dx=target.current_position.x-targetStart.x,dy=target.current_position.y-targetStart.y});
''')
    raw=raw.replace("releasedControl=!HoldsMovement(caster),","releasedControl=!HoldsMovement(caster),prior,impetus,maximum,heightLog,touchdown,")
    expected='if(!cast.Finished||!marks.Any(x=>x.action.Contains("Released")))failed.Add(sample.id+" 未离手或收招");'
    assert expected in raw
    return raw.replace(expected,'''if(!cast.Finished||!marks.Any(x=>x.action.Contains("Released")||x.action.Contains("Interrupted")))failed.Add(sample.id+" 无结算");''')
def shots():
    for height in ('high','low'):
        for mode in ('base','w0','w1'):yield 'airtime-'+height+'-'+mode
def render(write):
    clips=[];traces=[];success=[]
    for tag in shots():
        path=p.out/tag
        r=json.loads((path/'proof.json').read_text())[0]
        assert r['ended']and r['releasedControl'] and r['basis']=='v4.nudge_feather'
        assert abs((r['frameNo']-r['start'])/20-r['elapsed'])<.074
        def event(kind):return next((e['t']for e in r['marks']if e['action'].startswith('V4 '+kind+' ·')),None)
        issue,touch,cancel=map(event,('Released','Arrived','Interrupted'))
        title=('高抛'if 'high'in tag else '低抛')+' · '+(reel.word(r['words'])if r['words']else'原式')
        at=r['touchdown']
        row=r['heightLog']
        shift=max((u['dx']**2+u['dy']**2)**.5 for u in row)
        result='拨动' if touch is not None else '离手前中断' if issue is None else '离手后未拨动'
        print(title,result,round(at,3),round(r['maximum'],2),issue,touch,cancel,round(shift,3))
        if issue is None:assert cancel is not None
        if touch is not None:assert touch<=at+.061 and shift>.01
        success.append(touch is not None)
        traces.append([title,r['prior'],r['impetus'],round(r['maximum'],3),issue,touch,cancel,round(at,3),round(shift,3),r['paid'],tag])
        r['extraEvents']=[[at,'受术者落地']]
        clips.append((path,r,title,result+f" · {at:.2f} 秒落地"))
    if not write:return
    assert all(success[:4])and not all(success[4:])
    assert len({(r['prior'],r['tier'],r['camera'],tuple(r['home']),tuple(r['goal']))for _,r,*_ in clips})==1
    for z in range(3):assert clips[z][1]['id']==clips[z+3][1]['id']
    findings.export('拨翎离手与落地','施放 初高 初始上抛力 最高处 离手秒 拨动秒 中断秒 落地秒 平面移动格 实付 试场',traces)
    side_by_side.comparison('airtime','拨翎 · 等不等得到那阵风','金丹 · 同一脚点换抛高','obstacles',clips)

if __name__=='__main__':
    cmd,*args=sys.argv[1:]
    if cmd=='take':
        p.record.script=script;p.run(args or shots())
    elif cmd in ('report','render'):render(cmd=='render')
