"""同一成品按本人的修为再用，另在本境改运劲。术名、卷次和许可来自实际定本。"""
import sys, json, collections, itertools
from pathlib import Path
from functools import lru_cache
import reprise as p
import reel, steel, returning, appendix, stage, gaps
base=p.script
returning.enable()
bank=appendix.banks()['rivers']
rivers={s for s,n in bank}
def tune():return (p.here/'tuning.inc').read_text()
def verse():
    src=base('catalog')
    checks='''
var trials=new List<object>();
foreach(string path in paths.Keys){
 var line=paths[path];
 var keys=(string[])Read(line,"Keys");
 void TryHand(string id,object draft, int grade,bool side) {
   var options=Retune(draft).Select(o=>Describe(o.draft,o.key,o.trace)).ToArray();
   trials.Add(new{path,grade,side,main=Describe(draft,id,id),options});
 }
 for(int rank=1;rank<keys.Length;rank++)
   TryHand(keys[rank],Call(line,"DesignAt",rank),rank,false);
 foreach(object item in (IEnumerable)Read(line,"Branches"))
   TryHand((string)Read(item,"Key"),Read(item,"Draft"),(int)Read(item,"Level"),true);
}
FileOf("trial",trials);
return new{dir,count=trials.Count};
'''
    return src[:src.index('// 每个原术单列')]+tune()+checks+src[src.index('}catch(Exception detail)'):]
def forms(keys=()):
    for k,v in p.catalog()['volumes'].items():
        if not keys or k in keys:
            for i,f in enumerate(v['forms']):yield k,i,f
def tag(k,notes):return '-'.join(['lesson', k,*notes])
def pivot(k,f):
    if k in p.arms.melee:return 9
    ref=7 if len(reel.level_names(k))==10 else 2
    return max(f['level'],ref) if f['extra'] else f['level']
@lru_cache(1)
def options():
    trial=p.out/'versetest'/'trial.json'
    return {v['main']['key']:v for v in json.loads(trial.read_text())}

@lru_cache(None)
def choices(parent):
    # 前两份留作节奏和常用打法的对照。有另一条真实去路时，再多拍一格。
    row=options().get(parent)
    if not row:return (0,1)
    previous=row['main']['traits']+[term for x in row['options'][:2]for term in x['traits']]
    seen=set(previous)|{'swift_hand','full_breath','gather_force','gather_force_deep'}
    for j,x in enumerate(row['options'][2:],2):
        if set(x['traits'])-seen:return (0,1,j)
    return (0,1)

def notes(k,i,f):
    if k not in p.arms.melee:
        for t in range(f['level'],len(reel.level_names(k))):
            if t!=pivot(k,f):yield str(i)+'t'+str(t)
    for u in choices(key(k,i)):yield f'{i}w{u}'
def key(k,i):
    v=p.catalog()['volumes'][k]
    return v['joins'][i]['key'] if k in p.arms.melee else v['forms'][i]['id']
def take(k,code):
    index=code.index('t')if 't'in code else code.index('w')
    i=int(code[:index]);f=p.catalog()['volumes'][k]['forms'][i]
    assert code in notes(k,i,f),(k,i,code)
    if 't'in code:return i,int(code[index+1:]),-1
    return i,pivot(k,f),int(code[index+1:])
def trials():
    archive=options().values()
    entries={f['id']:f['title'] for k,i,f in forms()if k not in p.arms.melee}
    assert len(archive)==len(entries)==508
    valid={};problems=[]
    for x in archive:
        a=x['main'];alts=x['options']
        if len(alts)<2:problems.append([x['path'],entries[a['key']],a['traits'],len(alts)]);continue
        assert all(r['stages']==a['stages']and r['parts']==a['parts']for r in alts),x
        valid[a['key']]={j:alts[j] for j in choices(a['key'])}
    print('同境改法',collections.Counter(t for edits in valid.values()for item in edits.values()for t in item['traits']))
    print('可试',len(valid),'组','另换打法',sum(len(ts)>2 for ts in valid.values()),'组','保留原阵或后招的画稿',
          sum(t['trace']is not None for ts in valid.values()for t in ts.values()),'格','待查',len(problems),problems[:12])
    return valid
def changed(queue=()):
    """凡换阵或聚形会随运劲改变的定本都按原机位重录。"""
    byschool=collections.defaultdict(list)
    for k,i,f in forms():
        if k not in p.arms.melee and (not f['extra'] or f['parts']>1) and set(f['traits'])&{'swift_hand','full_breath'}:
            assert k not in rivers
            byschool[k].append(str(i+len(p.catalog()['volumes'][k]['lessons'])))
    for name in queue:
        stage,k,*numbers=name.split('-')
        assert stage=='post'
        byschool[k]+=numbers
    work=[]
    for k,rows in byschool.items():
        items=sorted(set(rows),key=int)
        for j in range(0,len(items),5):work.append('-'.join(['post',k,*items[j:j+5]]))
    p.run(work)

def armed(k,entries):
    v=p.catalog()['volumes'][k]
    native=list(steel.rows(p,k,'post',[]))[len(v['lessons']):]
    sheet=[]
    for i,t,c in entries:
        sample,rank,level,first,d,follow,words,slot=native[i]
        assert c>=0 and t==rank
        change=armwords(k,i,c)
        sheet.append((sample,t,level,first,dict(trigger=v['joins'][i]['when'],choice=c),follow,','.join(change),slot))
    def link(mode):return p.shoot.take.original(f'b12-{mode}-{k}')
    src=steel.stage(p,k,'lesson',[],link,custom=sheet)
    return src.replace('else id=Weave(owner,design);','''else{
         string next=ComposeArt(new{Rules=3,Basis=follow,Affixes=words});
         Learn(owner,next);
         var change=Newtonsoft.Json.Linq.JObject.Parse(design);
         var eventType=T("Vigor").GetMethod("Weave",F).GetParameters()[3].ParameterType;
         id=(string)Static("Vigor","Weave",owner,basis,next,Enum.Parse(eventType,(string)change["trigger"]));
         Check(id!=null&&id!=key,"变招未传下 "+title+" "+changes);
         follow=next;
      }''').replace('sample,firstLevel,words,practiced=realRank',
        'parent=key,formIndex=int.Parse(slot.Substring(4)),choice=(int)Newtonsoft.Json.Linq.JObject.Parse(design)["choice"],sample,firstLevel,words,practiced=realRank')
def armwords(k,i,c):
    follow=p.catalog()['volumes'][k]['joins'][i]['second']
    return p.variants(p.catalog()['originals'][follow])[c]
def expand(src,header,byindex,entries,col):
    a=src.index(header)+len(header)
    b=src.index('}){',a)
    lines=json.loads('['+src[a:b]+']')
    originals={byindex(row.split('/')):row.split('/') for row in lines}
    chosen=[]
    for i,t,c in entries:
        fields=originals[i].copy()
        fields.extend([fields[col],str(c),str(i)])
        fields[col]=str(t)
        chosen.append('/'.join(fields))
    return src[:a]+','.join(map(json.dumps,chosen))+src[b:]
def scene(k,entries):
    v=p.catalog()['volumes'][k]
    indices=sorted(set(i for i,t,c in entries))
    if k in p.arms.melee:return armed(k,entries)
    if k in rivers:
        n=bank.index((k,1))
        src=appendix.testbed('post-rivers-'+'-'.join(str(n+i)for i in indices))
        src=expand(src,'foreach(var line in new string[]{',lambda a:int(a[0])-n,entries,3)
        mark,field,actor,token,cast="var h=ResolveMove(p,id);",5,"p","string slot=true?","cast"
        src=src.replace('id=Initiate(p,index,tier);','id=Initiate(p,index,grade);')
    else:
        n=len(v['lessons'])
        src=p.capture('post-'+k+'-'+'-'.join(str(n+i) for i in indices))
        src=expand(src,'foreach(var item in new string[]{',lambda a:int(a[4])-n,entries,2)
        mark,field,actor,token,cast="var handle=ResolveMove(person,id);",9,"person",'string id=slot=="tier"?',"spell"
        src=src.replace('BookAt(i,tier)','BookAt(i,grade)').replace('Initiate(person,i,tier);','Initiate(person,i,grade);')
        if p.book[k]in (11,12):
            root={11:'Magic',12:'Knight'}[p.book[k]]
            a=src.index('int practiced=');b=src.index(';',a)
            src=src[:a]+f'int practiced=person.GetCultisys<{root}>().level'+src[b:]
    assert src.count(mark)==src.count(token)==1,k
    body='''
  string parent=id;
  var basePlan=Static(V4+"SpellV4Creations","DesignOf",id);
  Check(basePlan!=null&&parent==(string)Call(basePlan,"Identity"),"未学到原成品 "+id);
  if(choice>=0){
    var option=Retune(basePlan).ElementAt(choice);
    var learnt=Static(V4+"HeavenScrolls","Pass",__USER__,option.draft,option.key);
    Check((string)learnt==option.key,"改方未成 "+parent+" "+choice);
    id=option.key;
  }
  var edition=Static(V4+"SpellV4Creations","DesignOf",id);
  words=(string[])Read(edition,"Affixes");
  string figure=(string)Static(V4+"HeavenScrolls","FigureFor",id,a);
  var score=Static(V4+"SpellV4Catalog","RecipeFor",id);
  var detail=new{preparation=Read(score,"Preparation"),parts=Read(score,"Count"),force=Read(score,"Potency")};
  '''.replace('__USER__',actor)
    src=src.replace(token,f'int grade=int.Parse(fields[{field}]),choice=int.Parse(fields[{field+1}]),formIndex=int.Parse(fields[{field+2}]);\n  '+token)
    src=src.replace(mark,body+mark)
    src=src.replace('sample,words,scale,','parent,formIndex,choice,figure,detail,sample,words,scale,')
    src=src.replace('setup=new[]{feet.',f'crest=Read({cast},"crest")!=null,emphasis=Read({cast},"Emphasis")!=null,setup=new[]{{feet.')
    if k in rivers:src=src.replace('main=true,version=2,','main=true,version=2,crest=Read(cast,"crest")!=null,emphasis=Read(cast,"Emphasis")!=null,')
    assert src.count('crest=Read(')==1, k
    return src.replace('const string V4="Combat.SkillV4.";','const string V4="Combat.SkillV4.";\n'+tune(),1)
def script(name):
    if name=='versetest':return verse()
    kind,k,*slots=name.split('-')
    assert kind=='lesson'
    return stage.bank(scene(k,[take(k,c)for c in slots]))

def issued():
    """同一个试场可补拍其中一格。收齐后按实际身份和原机位验片。"""
    current={}
    for path in sorted(p.out.glob('lesson-*/proof.json'),key=lambda f:f.stat().st_mtime):
        for row in json.loads(path.read_text()):
            k=row['school'];i=row['formIndex'];c=row['choice']
            code=str(i)+('t'+str(row['tier'])if c<0 else 'w'+str(c))
            current[k,code]=(path.parent,row)
    return current
def problems(k,code,clips,data,possible):
    import continuity as same
    i,t,c=take(k,code)
    tag=key(k,i)
    if (k,code)not in clips:yield '未录';return
    d,r=clips[k,code]
    import film
    if not film.available(d,r['start'],r['frameNo']):yield '缺帧'
    if r['tier']!=t or r.get('practiced')!=t or r['choice']!=c:yield '层次'
    if r['parent']!=tag or c<0 and r['id']!=tag or c>=0 and r['id']==tag:yield '身份'
    if not r.get('main',True):yield '非主世界'
    if not gaps.passed(r) or not r.get('releasedControl',True):yield '未收势'
    if abs((r['frameNo']-r['start'])/20-r['elapsed'])>.07:yield '时间'
    if tag not in data['post']:yield '主片待补'
    else:
        base=data['post'][tag][1]
        if same.viewpoint(base)!=same.viewpoint(r):yield '取景'
        if same.feet(base)!=same.feet(r):yield '站位'
        if r['basis']!=base['basis']:yield '所本原术'
    if k in p.arms.melee:
        if r['words']!=armwords(k,i,c):yield '词条'
        if not steel.continued(r):yield '未接出'
    else:
        f=p.catalog()['volumes'][k]['forms'][i]
        if c>=0:
            if tag not in possible:yield '改法不足';return
            target=possible[tag][c]
            if target['key']!=r['id'] or target['traits']!=r['words']:yield '改法'
            if target['trace']is not None and r['figure']!=target['trace']:yield '传形'
        if r.get('figure')not in (tag,r['id']):yield '串形'
        if r.get('figure')==tag and not r.get('emphasis'if f['extra']else 'crest'):yield '失去画稿'
        if r['detail']['parts']!=f['parts']:yield '阵位'
def inspect(keys=()):
    clips=issued();d=reel.collect()
    variant=trials()if (p.out/'versetest'/'trial.json').exists()else {}
    missing=collections.defaultdict(list);why=collections.Counter();n=0
    samples={}
    for k,i,f in forms(keys):
        for code in notes(k,i,f):
            n+=1
            reasons=list(problems(k,code,clips,d,variant))
            if reasons:
                missing[k].append(code)
                for x in reasons:
                    why[x]+=1;samples.setdefault(x,tag(k,[code]))
    print('可交',n-sum(map(len,missing.values())),'/',n,'缺项',dict(why),samples)
    return missing
def groups(inv,split=False):
    for k,items in inv.items():
        step=1 if split else 6 if k in p.arms.melee or k in ('script','landscape','mandate','array','healer') else 9
        if not split and p.video:step*=2
        for offset in range(0,len(items),step):
            yield tag(k,items[offset:offset+step])
def jobs(data,keys=(),copies=None):
    clips=issued()if copies is None else copies
    for k,i,f in forms(keys):
        if key(k,i)not in data['post']:continue
        base=data['post'][key(k,i)];title=f['title'];lv=reel.level_names(k)
        armed=k in p.arms.melee
        code='form'+str(i)if armed else 'form%02d'%i
        level=pivot(k,f)
        if not armed and f['level']<len(lv)-1:
            col=[]
            for t in range(f['level'],len(lv)):
                roll=base if t==level else clips.get((k,str(i)+'t'+str(t)))
                if not roll:break
                col.append((*roll,lv[t],reel.info(roll[1])))
            if len(col)==len(lv)-f['level']:
                yield reel.meta(k,code,'ranks'),k,'同一成品 · 各境',title,'ranks',col,None
        col=[(*base,'原定接法' if armed else '原谱',steel.label(base[1]) if armed else reel.word(f['traits']))]
        slots=choices(key(k,i))
        for u in slots:
            roll=clips.get((k,str(i)+'w'+str(u)))
            if not roll:break
            d,r=roll
            label=reel.word(r['words'])
            if armed:
                label='后招 · '+label
                cue=steel.label(r)
            else:
                shape='沿用合相' if r['figure']==r['parent'] and r['crest']else '沿用旁支'if r['figure']==r['parent'] and r['emphasis']else '改谱'
                cue=' · '.join(s for s in (shape,reel.info(r))if s)
            col.append((d,r,label,cue))
        if len(col)==1+len(slots):
            yield reel.meta(k,code,'words'),k,'接法 · 同阶词条'if armed else '同境改谱',title,'words',col,lv[level]
def publish(keys,workers):
    from concurrent.futures import ThreadPoolExecutor
    assert not inspect(keys)
    work=list(jobs(reel.collect(),keys))
    print('成品',len(work),collections.Counter(j[4] for j in work))
    if not keys:assert len(work)==953
    with ThreadPoolExecutor(max_workers=workers)as pool:
        sizes=[]
        for i,b in enumerate(pool.map(reel.render,work)):
            sizes.append(b)
            if i%22==21:print('已处理',i+1,round(sum(sizes)/1e6,2),'MB',flush=True)
    print('出片',len(sizes),'更新',sum(b>0 for b in sizes),'问题',sum(b<0 for b in sizes))
    assert min(sizes)>=0
if __name__=='__main__':
    mode,*names=sys.argv[1:]
    if mode=='changed':changed(names)
    elif mode=='publish':publish(names,3)
    elif mode=='trials':trials()
    else:
        p.record.script=script
        if mode=='direct':p.run(names)
        elif mode=='prepare':p.run(['versetest']);trials()
        elif mode in ('list','take','fix','base','extras'):
            missing=inspect(names)
            if mode in ('base','extras'):
                for k,row in missing.items():
                    missing[k]=[q for q in row if (take(k,q)[2]>=2)==(mode=='extras')]
            sequence=list(groups(missing,mode=='fix'))
            print('批数',len(sequence),sequence[:3])
            if mode!='list':p.run(sequence)
        else:raise ValueError(mode)
