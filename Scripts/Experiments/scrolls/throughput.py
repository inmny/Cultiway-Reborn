"""同一台机器、同一组 54 个真施法镜头，比较逐图、直出、大批与并行。游戏都已经启动。"""
import json,sys
from pathlib import Path
import crew

schools=('wood','ice','earth')
trials=(('stills','逐图',9,'jpg',1),('stream','异步直出',9,'video',1),
        ('joined','合批直出',18,'video',1),('parallel','合批并行',18,'video',3))

def scriptnames(step):
    import editions as e
    for k in schools:
        codes=[c for _,i,f in e.forms([k])for c in e.notes(k,i,f)]
        assert len(codes)==18
        for i in range(0,len(codes),step):yield e.tag(k,codes[i:i+step])

def fixed(name):
    """给每格相同的创建环境和观测窗口，不干预模拟内部随机过程。收势太慢时继续录、报告超时。"""
    import editions as e
    _,k,*tokens=name.split('-')
    times=json.loads((e.p.out/'turn-windows.json').read_text())
    budgets=[str(times[k][key])for key in tokens]
    src=e.script(name)
    order=list(times[k])
    levels=','.join(str(e.take(k,c)[1]) for c in order)
    indices=','.join(str(order.index(c))for c in tokens)
    setup="""
 int frameSlot=0;
 var minimumFrames=new int[]{__BUDGET__};
 var actorsAt=new int[]{__IDS__};
 var levelsInOrder=new int[]{__LEVELS__};
 int castIndex=Math.Max(0,Array.IndexOf(elements,"__SCHOOL__"));
 var roster=new List<(ActorExtend user,ActorExtend peer)>();
 // 同一份名册。大批和小批里的第十个人也在相同的游戏编号上，从同一份体质入场。
 for(int pos=0;pos<levelsInOrder.Length;pos++){
   Randy.resetSeed(98419+pos);
   var lead=Adept(castIndex,levelsInOrder[pos]);var guest=Adept(1,2);
   Stay(lead.Base,center+new Vector2(-40,pos-8));
   Stay(guest.Base,center+new Vector2(40,pos-8));
   lead.Base.makeWait(999);guest.Base.makeWait(999);
   roster.Add((lead,guest));
 }
""".replace('__BUDGET__',','.join(budgets)).replace('__IDS__',indices).replace('__LEVELS__',levels).replace('__SCHOOL__',k)
    src=src.replace(' foreach(var line in new string[]{',setup+' foreach(var line in new string[]{',1)
    src=src.replace('  var p=Adept(Math.Max(0,index),tier);var a=p.Base;\n  var peer=Adept(1,2);var b=peer.Base;',"""
  int seedForShot=98419+actorsAt[frameSlot];
  var pair=roster[actorsAt[frameSlot]];
  int expectedFrames=minimumFrames[frameSlot++];
  var p=pair.user;var a=p.Base;
  var peer=pair.peer;var b=peer.Base;""")
    src=src.replace('  bool ok=ActiveAbilityService.TryUse(p,h,order,',"""  Randy.resetSeed(seedForShot+6249);
  bool ok=ActiveAbilityService.TryUse(p,h,order,""")
    src=src.replace('map.getCurWorldTime()-began<minimum||','frameNo-start<expectedFrames||map.getCurWorldTime()-began<minimum||')
    src=src.replace('evidence.Add(new{parent,','evidence.Add(new{expectedFrames,seedForShot,parent,')
    assert src.count('expectedFrames')==3 and src.count('seedForShot')==3
    src=src.replace("  var p=pair.user;var a=p.Base;","""  var p=pair.user;var a=p.Base;
  int bystanders=roster.SelectMany(x=>new[]{x.user,x.peer}).Count(x=>x!=p && x!=pair.peer &&
        x.Base.isAlive() && (x.Base.current_position-center).sqrMagnitude<18*18);
  Check(bystanders==0,"候场人误入试场 "+bystanders);""")
    return src


def prepare():
    """先把整组人留在同一份演武存档。仅固定随机数不能保证灵根与精通数值重合。"""
    import reprise as p,editions as e
    if not (p.out/'turn-windows.json').exists():windows()
    times=json.loads((p.out/'turn-windows.json').read_text())
    tiers={tuple(e.take(k,c)[1]for c in times[k])for k in schools}
    assert len(tiers)==1
    src=fixed(next(scriptnames(18)))
    src=src[:src.index(' foreach(var line in new string[]{')]+"""
 string fieldPath=System.IO.Path.Combine(outRoot,"scroll-players");
 Check(!System.IO.Directory.Exists(fieldPath),"已有名册，换新试场前请先确认装入的名册");
 await Frames(5);
 var checkpoint=await Save();
 System.IO.File.WriteAllText(System.IO.Path.Combine(checkpoint,"roster.json"),
   Newtonsoft.Json.JsonConvert.SerializeObject(new{x=field.x,y=field.y,
    hands=roster.Select(v=>v.user.Base.id).ToArray(),marks=roster.Select(v=>v.peer.Base.id).ToArray(),
    clock=map.getCurWorldTime(),levelsInOrder}));
 System.IO.Directory.Move(checkpoint,fieldPath);
 return new{fieldPath,people=roster.Count*2};
}catch(Exception ex){return new{error=ex.ToString()};}
finally{Config.paused=true;Time.captureFramerate=rate;ReleaseView();}
"""
    p.configure_media('jpg')
    info=p.take_one('bench-roster',lambda _:src)
    print('对照用人物',info['people'],'开局',info['fieldPath'])
    assert info['people']==2*len(next(iter(tiers)))

def seated(name):
    src=fixed(name)
    assert src.count('scroll-board-0')==1
    src=src.replace('scroll-board-0','scroll-players')
    # 试场专用的候场静坐状态不在正式游戏里。新进程也要在读回名册之前登记，严查没有跳过的状态。
    registration=src[src.index('var stats=new BaseStats();stats.addTag("frozen_ai");'):src.index('void Stay(Actor unit,Vector2 at)')]
    src=src.replace(registration,'').replace('await Load(boardPath);',registration+'await Load(boardPath);')
    src=src.replace(' for(int pos=0;pos<levelsInOrder.Length;pos++){',"""
 var numbered=inputs["hands"].ToObject<long[]>();
 var guests=inputs["marks"].ToObject<long[]>();
 Check(levelsInOrder.SequenceEqual(inputs["levelsInOrder"].ToObject<int[]>()),"修为顺序变动");
 for(int pos=0;pos<levelsInOrder.Length;pos++){""")
    src=src.replace('var lead=Adept(castIndex,levelsInOrder[pos]);var guest=Adept(1,2);',"""
   var lead=map.units.get(numbered[pos]).GetExtend();
   var guest=map.units.get(guests[pos]).GetExtend();
   Check(lead.GetCultisys<Xian>().level==levelsInOrder[pos]&&guest.GetCultisys<Xian>().level==2,"人和修为不符");
   foreach(var person in new[]{lead,guest}){
     Focus(person);person.SetPowerLevel(Cultisyses.Xian.PowerLevels[person.GetCultisys<Xian>().level]);
     person.GetCultisys<Xian>().wakan=5000;
   }""")
    src=src.replace('  Randy.resetSeed(seedForShot+6249);','''  object Measured(ActorExtend actor){
    return new {defense=((float[])Read(actor,"s_armor")).ToArray(),power=actor.GetPowerLevel(),
      level=actor.GetCultisys<Xian>().level,root=actor.HasElementRoot(),
      mastery=WorldboxGame.BaseStats.MasterStats.Select(piece=>actor.Base.stats[piece]).ToArray()};
  }
  int[] IceOnField(){
    var patches=new List<int>();
    for(int y=-10;y<=10;y++)for(int x=-16;x<=16;x++){
      var surface=GroundAt(x,y);
      if(surface!=null&&surface.isFrozen())patches.Add(surface.tile_id);
    }
    return patches.ToArray();
  }
  var iceBefore=IceOnField();
  var give=Measured(p);var guard=Measured(peer);
  Randy.resetSeed(seedForShot+6249);''')
    src=src.replace('evidence.Add(new{expectedFrames','evidence.Add(new{iceBefore,iceAfter=IceOnField(),give,guard,expectedFrames')
    assert 'var lead=Adept'not in src and 'give,guard,expectedFrames'in src
    return src

def windows():
    import reprise as p
    if not (p.out/'throughput.json').exists():
        raise ValueError('请先在这份开局上运行 throughput.py all，采集各镜头的观测时长')
    table={k:{}for k in schools}
    for trial in json.loads((p.out/'throughput.json').read_text()).values():
        for job in trial['jobs']:
            _,school,*tokens=job['scene'].split('-')
            rows=json.loads((p.out/job['tag']/'proof.json').read_text())
            assert len(rows)==len(tokens)
            for t,r in zip(tokens,rows):
                table[school][t]=max(table[school].get(t,0),r['frameNo']-r['start']+18)
    (p.out/'turn-windows.json').write_text(json.dumps(table))
    print('预先确定的等量工作',sum(sum(d.values())for d in table.values()),'帧')

def capture(scope,instances,locked=False,frozen=False):
    import reprise as p
    assert len(instances)==3 and len(set(instances))==3
    raw=p.out/('seated.json'if frozen else'equal.json'if locked else'throughput.json')
    if locked and scope=='all':windows()
    data={}if scope=='all'else json.loads(raw.read_text())if raw.is_file()else {}
    for key,label,step,mode,n in trials:
        if scope not in ('all',key):continue
        group='seated' if frozen else 'equal' if locked else 'clock'
        inputs=[(f'bench-{group}-{key}-{j}','seated-'+t if frozen else 'fixed-'+t if locked else t)for j,t in enumerate(scriptnames(step))]
        print(label,len(inputs),flush=True)
        result,seconds=crew.run(inputs,instances[:n],mode)
        assert len(result)==len(inputs) and not any(x['failed']for x in result)
        assert set(x['lane']for x in result)==set(instances[:n])
        for run in result:
            path=p.out/run['tag']
            rec=json.loads((p.out/(run['tag']+'.log')).read_text())['result']['Result']
            sources=(path,Path(rec['dir']))
            media='take.mkv'if mode=='video'else'*.jpg'
            files=[f.stat()for d in sources for f in d.glob(media)]
            expanded={(f.st_dev,f.st_ino):f.st_size for f in files}
            run['files']=len(expanded)
            run['bytes']=sum(expanded.values())
            run['source']=sum(f.stat().st_size for f in path.glob(media))
            if mode=='video':
                run['film']=json.loads((path/'footage.json').read_text())
                assert run['film']['frames']==run['frames']>0
        data[key]=dict(launches=instances[:n],cost=seconds,jobs=result)
        raw.write_text(json.dumps(data,ensure_ascii=False,indent=1))
    if len(data)==len(trials):report(locked,frozen)


def compare(a,b,label):
    """同一人物、脚点、时钟与帧数下，把触点变化、伤损数值和地表批次分开对照。"""
    def contacts(item):
        return [(m['action'],m['target'],m['point'],m['t']) if 'Damage'in m['action'] else m
                for m in item['marks'] if 'TileBatch'not in m['action']]
    def loss(item):
        return [m['hp'] for m in item['marks'] if 'Damage'in m['action']]
    def floor(item):
        return [m for m in item['marks'] if 'TileBatch'in m['action']]
    exact=contacts(a)==contacts(b)
    changes=[abs(x-y) for x,y in zip(loss(a),loss(b))]
    left,right=floor(a),floor(b)
    ice=[]
    if 'iceBefore'in a and 'iceBefore'in b:
        for field in ('iceBefore','iceAfter'):
            first,second=set(a[field]),set(b[field])
            ice.extend([len(first),len(second),len(first^second)])
    return [label,b['title'],b['tier'],'、'.join(b['words']),len(contacts(b)),int(exact),len(loss(b)),
            sum(v>0 for v in changes)if exact else '',max(changes,default=0)if exact else '',
            len(left),len(right),int(left==right),a['finalTile'],b['finalTile'],a['loss'],b['loss'],*ice]


def surface():
    """同一进程，重复读取固定人物与场地。相同的模拟步照常推进，省去拍照、显存读回和写盘。"""
    import reprise as p
    p.configure_media('jpg')
    scene=next(s for s in scriptnames(18) if s.startswith('lesson-ice-'))
    src=seated(scene)
    shot=' RecordFrame(System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".jpg"));'
    assert src.count(shot)==1
    src=src.replace(shot,' frameNo++;')
    for j in range(2):
        tag='bench-no-camera-'+str(j)
        result=p.take_one(tag,lambda _:src)
        assert result['count']==18 and not result['failed']
    surface_report()

def surface_report():
    import reprise as p
    def series(j):
        return json.loads((p.out/('bench-no-camera-'+str(j))/'proof.json').read_text())
    first,second=series(0),series(1)
    assert len(first)==len(second)==18
    summary=[]
    for a,b in zip(first,second):
        assert all(a[k]==b[k]for k in ('give','guard','health','life','home','goal','caster','recipient','id','tier','words','seedForShot','expectedFrames'))
        assert a['frameNo']-a['start']==b['frameNo']-b['start']==a['expectedFrames']
        summary.append(compare(a,b,'不取帧'))
    export_points('不取帧复演',summary,True)
    print('同档不取帧','总扣血不同',sum(v[14]!=v[15]for v in summary),'收势冰面不同',sum(v[-1]>0 for v in summary))

def export_points(prefix,details,frozen):
    import findings
    field=' 逐图起手冰格 本次起手冰格 起手不同冰格 逐图收势冰格 本次收势冰格 收势不同冰格'if frozen else ''
    cols='方式 术名 修为 词条 非地块回执 回执过程相符 伤害次数 扣血值变化次数 单次差值上限 逐图地块批次 本次地块批次 地块批回执相符 原终点地类 本次终点地类 逐图总扣血 本次总扣血'+field
    if prefix=='不取帧复演':cols=cols.replace('逐图','首次').replace('本次','再试')
    findings.export(prefix+'逐格触点',cols,details)

def report(locked=False,frozen=False):
    import film,findings,gaps,reprise as p
    data=json.loads((p.out/('seated.json'if frozen else'equal.json'if locked else'throughput.json')).read_text())
    prefix='同档录像'if frozen else'同帧录像'if locked else'同批录像'
    base=None;out=[];differences=[];targets=[];details=[]
    for k,label,step,mode,n in trials:
        row=data[k];runs=row['jobs']
        evidence=[]
        for r in runs:
            d=p.out/r['tag']
            shots=json.loads((d/'proof.json').read_text())
            assert len(shots)==step
            frame=0
            for shot in shots:
                assert shot['start']==frame and shot['frameNo']>frame and gaps.passed(shot)
                assert shot.get('releasedControl',True)
                evidence.append(shot)
                frame=shot['frameNo']
            assert frame==r['frames']and film.available(d,0,frame),(d,frame)
        if not base:base=evidence
        assert len(evidence)==len(base)==54
        changes=0
        def activity(scene,event):
            return sum(event in mark['action']for mark in scene['marks'])
        for a,b in zip(base,evidence):
            for f in ('school','id','words','practiced','tier','choice','camera','rise','home','goal','paid','net'):
                assert a[f]==b[f],(label,b['title'],f,a[f],b[f])
            def events(shot):
                return [(v['action'],v['t'])for v in shot['marks']if 'Released'in v['action']]
            at=a['frameNo']-a['start'];bt=b['frameNo']-b['start']
            if locked:
                assert at==bt==a['expectedFrames']==b['expectedFrames'],(label,a['title'],at,bt)
                for field in ('caster','recipient','health','life','seedForShot'):
                    assert a[field]==b[field],(label,b['title'],field,a[field],b[field])
                if frozen:
                    assert (a['give'],a['guard'])==(b['give'],b['guard']),(label,b['title'],'精通或抗性不符')
                dealt=sum(q['hp']for q in b['marks']if q['target']==b['recipient'])
                assert dealt==b['loss'],(label,b['title'],'有其他伤害或治疗',dealt,b['loss'])
                details.append(compare(a,b,label))
            if at!=bt or a['loss']!=b['loss']or events(a)!=events(b)or a['health']!=b['health']or a['life']!=b['life']:
                changes+=1
                differences.append([label,b['title'],b['tier'],'、'.join(b['words']),at,bt,a['loss'],b['loss'],
                    len(events(a)),len(events(b)),events(a)==events(b),a['life'],b['life'],a['health'],b['health']])
        for school in schools:
            spells=[r for r in evidence if r['school']==school]
            charges=sum(r['net'] for r in spells)
            releases=sum(len(events(r)) for r in spells)
            hits=sum(r['loss']for r in spells)
            targets.append([label,findings.schools[school],len(spells),
                        sum(r['frameNo']-r['start']for r in spells),charges,releases,hits,
                        sum(activity(r,'Actor')for r in spells),sum(activity(r,'Damage')for r in spells),
                        sum((x['life'],x['health'])!=(r['life'],r['health'])for x,r in zip(base,evidence)if r['school']==school)])
        count=sum(r['frames']for r in runs)
        seconds=row['cost']
        feed=lambda field:sum(r.get('film',{}).get(field,0)for r in runs)
        out.append([label,n,step,len(runs),len(evidence),count,round(seconds,2),round(count/seconds,2),
                    round(data['stills']['cost']/seconds,2),sum(r['files']for r in runs),
                    round(sum(r['source']for r in runs)/1048576,2),round(sum(r['bytes']for r in runs)/1048576,2),
                    feed('filmWait') if mode=='video' else '',round(feed('filmBackPressure'),2) if mode=='video' else '',changes])
        print(out[-1])
    findings.export(prefix+'计时','方式 同时录制的游戏 单批镜头 批数 镜头数 实录帧数 整批秒数 每秒帧数 相对逐图倍数 不重复的媒体文件 原片兆字节 连同归档兆字节 等待显存次数 等待写入与显存毫秒 气血或时点有变化',out)
    findings.export(prefix+'按门路复核','方式 门路 镜头数 总帧数 净耗 释放次数 对手损血 人物接触 伤害回执 初始气血不同',targets)
    findings.export(prefix+'回执差异','方式 术名 修为 词条 逐图帧数 本次帧数 逐图扣血 本次扣血 逐图释放 本次释放 释放时点相符 原主角气血 主角气血 原对手气血 对手气血',differences)
    if locked:
        export_points(prefix,details,frozen)
        for _,name,*rest in trials:
            selected=[r for r in details if r[0]==name]
            print(name,'触点或时序有差异',sum(not r[5] for r in selected),'地块回执有差异',sum(not r[11] for r in selected))
    print('合批并行相对合批单路',round(data['joined']['cost']/data['parallel']['cost'],3))
if __name__=='__main__':
    scope,*names=sys.argv[1:]
    frozen='--seated'in names
    if frozen:names.remove('--seated')
    locked=frozen or '--fixed'in names
    if '--fixed'in names:names.remove('--fixed')
    if scope=='report':report(locked,frozen)
    elif scope=='prepare':prepare()
    elif scope=='surface':surface()
    elif scope=='surface-report':surface_report()
    else:
        assert scope in {'all',*(v[0]for v in trials)}
        capture(scope,names or ['default','ink2','ink3'],locked,frozen)
