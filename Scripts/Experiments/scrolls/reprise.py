"""从运行时卷册逐术实录，改前、改后、修为、词条和传承都走同一个入口。"""
from pathlib import Path
import sys,json,os,time,subprocess,shutil
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'schools'))
import shoot,record,arms,fields
from books import books
# 同名的清点与录像工具只在各自目录中导入。
sys.path.insert(0,str(here))
original=record.script
record.out=out=record.root/'artifacts/scrolls'
out.mkdir(exist_ok=True,parents=True)
from functools import lru_cache
@lru_cache(1)
def catalog():return arms.index(out)
@lru_cache(1)
def archived():return (out/'archive'/'catalog'/'all.json').is_file()
@lru_cache(1)
def archive():
    if not archived():raise FileNotFoundError('没有重制前的实机目录。只拍现版请用 post、ranks、words。')
    return arms.index(out/'archive')
def reference():
    # 原稿只能用于取景和分卷顺序。重制前的对照仍须读真正的旧登记与旧片。
    return archive() if archived() else catalog()
book={key:n for n,val in books.items() for key in val.split() if key not in shoot.schools}
def seq(key,kind,m):
    v=m['volumes'][key];a=m['originals']
    wide=book[key] in (11,12)
    central=7 if wide else 2
    if kind=='opening':
        yield('tier',0,v['forms'][0]['basis'],len(v['lessons']),'')
    if kind in ('pre','post','ranks','words'):
        for j,base in enumerate(v['lessons']):
            if kind=='ranks':
                for t in range(10 if wide else 5):
                    if t!=central:yield (base,t,base,j,'')
            elif kind=='words':
                for i,w in enumerate(variants(a[base])):yield(base,central,base,j,','.join(w))
            else:yield(base,central,base,j,'')
    if kind in ('pre','post','heritage'):
        branch=0
        for j,f in enumerate(v['forms']):
            slot='form'+str(branch) if f['extra'] else 'tier'
            if f['extra']:branch+=1
            yield(slot, f['level'] if not f['extra'] else max(central,f['level']),f['basis'],len(v['lessons'])+j,'')
def measure(r):
    if r['range']>0 and r['range']<=3.5:return 4.7
    if r['range']>8 or r['size']>3:return 7.15
    return 5.95
def armor(key,kind,picks,only=None,style=None):
    import steel
    def take(mode):return shoot.take.original(f'b12-{mode}-{key}')
    return steel.stage(sys.modules[__name__],key,kind,picks,take,only,style)
def focus(k,slot,base,j):
    import framing
    frozen=reference()['originals']
    lens=measure(frozen[base])
    if slot=='tier' or slot.startswith('form'):lens=max(lens,7.05)
    if base[3:] in fields.short:lens=4.69
    scale,lift=framing.view(k,base,j,None,lens,slot,frozen[base],book[k])
    if slot==base and high(base) and scale+lift<8.23:
        scale,lift=7.86,1.63
    return lens,scale,lift
def capture(tag):
    kind,k,*rest=tag.split('-')
    picks=[int(x)for x in rest if x.isdigit()]
    separate=next((int(x[1:])for x in rest if x.startswith('t')),None)
    style=next((int(x[1:])for x in rest if x.startswith('w')),None)
    m=archive() if kind=='pre' else catalog()
    if k in arms.melee:return armor(k,kind,picks,separate,style)
    n=book[k]
    fn=shoot.take.script if k in shoot.schools else shoot.take.original
    source=fn(f'b{n}-tier-{k}')
    items=[]
    for slot,tier,base,j,w in seq(k,kind,m):
        if picks and j not in picks:continue
        if separate is not None and tier!=separate:continue
        if style is not None and w!=','.join(variants(m['originals'][base])[style]):continue
        lens,zoom,rise=focus(k,slot,base,j)
        items.append(f"{k}/{slot}/{tier}/{base}/{j}/{lens}/{w}/{zoom}/{rise}")
    if not items:raise ValueError(tag)
    a=source.index(' foreach(var item in new string[]{',source.index('if(capture){lens='))
    b=source.index('  string[] fields=',a)
    source=source[:a]+' foreach(var item in new string[]{'+','.join(map(json.dumps,items))+'}){\n'+source[b:]
    source=source.replace('  var definition=members[basis];','''  basis=fields[3];
  var definition=members[basis];
  int sample=int.Parse(fields[4]);string[] words=fields[6].Length==0?Array.Empty<string>():fields[6].Split(',');
  float scale=float.Parse(fields[5],System.Globalization.CultureInfo.InvariantCulture);
  float framed=float.Parse(fields[7],System.Globalization.CultureInfo.InvariantCulture);
  float upward=float.Parse(fields[8],System.Globalization.CultureInfo.InvariantCulture);
  lookAt=center+Vector2.up*upward;lens=framed;Lock(camera);
  origin=center-Vector2.right*(scale<5?1.21f:3.6f);
  aim=center+Vector2.right*(scale<5?1.06f:2.5f);
''')
    source=source.replace('}else Learn(person,id);','''}else{
    Learn(person,id);
    if(words.Length>0){id=ComposeArt(new{Rules=3,Basis=basis,Affixes=words});Learn(person,id);}
  }''')
    source=source.replace('school,slot,tier,id,basis,','sample,words,scale,school,slot,tier,id,basis,').replace('duration=4.85','duration=slot=="tier"||slot.StartsWith("form")?2.25:1.52')
    if n==4:
        source=source.replace('var e=Human(ground,2,"守关人"+index);','var e=Human(ground,standing,"守关人"+index); e.SetPowerLevel(Cultisyses.Xian.PowerLevels[standing]);')
        source=source.replace('ActorExtend House(int index){','int standing=2;ActorExtend House(int index){')
        source=source.replace('bool forming=basis==','standing=tier;bool forming=basis==')
    source=source.replace('  int start=frameNo,', """  var feet=a.current_position-center;var targetFeet=b.current_position-center;
  var directed=point-center;
  int practiced=person.HasCultisys<Yao>()&&!person.HasCultisys<Xian>()?person.GetCultisys<Yao>().level:person.HasCultisys<Xian>()?person.GetCultisys<Xian>().level:tier;
  int start=frameNo,""")
    source=source.replace('sample,words,scale,school,slot,tier,id,basis,','sample,words,scale,school,slot,tier,id,basis,practiced,setup=new[]{feet.x,feet.y,targetFeet.x,targetFeet.y,directed.x,directed.y},')
    source=source.replace('if(capture){lens=', 'if(capture){lens=')
    source=fields.quiet(k,fields.admission(n,kind,source))
    source=fields.company(k,source)
    from fields import adjust
    return fields.meeting(k,fields.thresholds(adjust(k,source))).replace('sample,words,scale,school,','sample,words,scale,camera=framed,rise=upward,school,').replace('}catch(Exception detail){return new{error=detail.ToString()};}', '}catch(Exception detail){return new{dir,error=detail.ToString()};}')

def variants(row):
    # 先选当前原术能实际改变的起点、发力或路线。没有这些部件才比较准备时间和聚势。
    # 不使用另一个施术者、法宝或灵兽充当出手点，保持三格现场和依托相同。
    opts=set(row['traits'])
    def first(*terms):
        return next(t for t in terms if t in opts)
    body=row.get('body')
    observed=row.get('observed','')
    gesture=row.get('gesture')
    stroke=row.get('stroke')
    role=row.get('role')
    if 'return_sweep' in opts:
        left,right='return_sweep','scale_growth'
    elif 'cross_strokes' in opts:
        left=first('cross_strokes','extend_front')
        right=first('sweep_arc','answer_beats','hold_ground')
    elif 'hold_ground' in opts:
        left=first('return_front','extend_front','answer_beats','scale_store')
        right='hold_ground'
    elif 'return_front' in opts:
        left='return_front'
        right='extend_front' if stroke in ('Channel','Cast','Heavy','LowSweep') else 'answer_beats'
    elif 'extend_front' in opts:
        left='extend_front'
        right=first('answer_beats','scale_store','gather_force_deep')
    elif 'dive_flight' in opts:
        if gesture in ('Press','Falling','Thunder','Seal'):
            left='low_arc'
            right='sky_fall'
        elif gesture in ('Blade','Bolt','Needle','Barrage'):
            left=first('pierce_on_damage','scale_growth','flank_flight')
            right=first('scale_divide','dive_flight')
        elif gesture in ('Lash','Drift','Passage','Vortex','Veil'):
            left='flank_flight'
            right='orbit_release'
        elif stroke in ('Cast','Summon','Channel'):
            left='arc'
            right=first('scale_divide','dive_flight')
        else:left,right='flank_flight','dive_flight'
    elif 'scale_store' in opts:
        left='scale_store'
        right=first('array_release','gather_force_deep')
    elif 'scale_intake' in opts:
        left=first('orbit_release','scale_growth')
        right=first('scale_divide','scale_intake')
    elif 'remote_release' in opts:
        if role=='Support' or 'Healed' in observed:
            left=first('core_release','gate_release')
            right=first('avatar_release','remote_release')
        elif body=='PlacedArt':
            if 'Pulled' in observed:
                left,right='vein_release','array_release'
            elif 'Arrived' in observed:
                left,right='gate_release','remote_release'
            elif 'Damage' in observed:
                left,right='array_release','avatar_release'
            else:left,right='core_release','gate_release'
        elif 'TileChanged' in observed or 'TileContact' in observed:
            left=first('vein_release','array_release')
            right='remote_release'
        elif 'StatusApplied' in observed:
            left=first('vein_release','gate_release')
            right='array_release'
        else:
            left,right='array_release','remote_release'
    else:
        left,right='gather_force','gather_force_deep'
    assert left in opts and right in opts and left!=right,(row['title'],left,right,opts)
    return [sorted(('swift_hand',left)),sorted(('full_breath',right))]

def high(i):
    pair=variants(catalog()['originals'][i])
    return any(t in ('remote_release','sky_fall')for seq in pair for t in seq)

def script(tag):
    if tag.startswith('runoff-'):
        import appendix
        src=appendix.testbed('post-hand-45')
        body=(here/'runoff.inc').read_text().replace('__SIDE__',dict(north='1',south='-1',plain='0')[tag.split('-')[1]])
        return src[:src.index('// 同一支点，')]+'try{\n'+body+'\n}catch(Exception ex){return new{dir,error=ex.ToString()};}'
    if tag.startswith('branch-'):
        import appendix
        src=appendix.testbed('post-hand-45')
        import stage
        src=stage.fresh(src)
        body=(here/'branch.inc').read_text().replace('__MODE__',tag.split('-')[1])
        return src[:src.index('// 同一支点，')]+'try{\n'+body+'\n}catch(Exception ex){return new{error=ex.ToString()};}'
    if tag.startswith('breach-'):
        import appendix
        _,key,mode=tag.split('-')
        src=appendix.testbed('post-hand-45')
        body=(here/'breach.inc').read_text().replace('__SPELL__',key).replace('__PERSIST__',str(mode=='save').lower())
        return src[:src.index('// 同一支点，')]+'try{\n'+body+'\n}catch(Exception ex){return new{error=ex.ToString()};}'
    if tag=='bindings':
        src=original('catalog')
        return src[:src.index('FileOf("all",')]+(here/'bindings.inc').read_text()+src[src.index('}catch(Exception detail)'):]
    if tag=='etching':
        src=original('brushes')
        return src[:src.index('var kind=T("Visuals.PixelFx.InkPattern")')]+(here/'etching.inc').read_text()
    if tag=='brushes':
        return original(tag).replace(' poses[i]=poseCtor.Invoke(values);',"""
 if(i%8!=0){
    var spine=Activator.CreateInstance(T("Visuals.PixelFx.InkPath"),true);
    int n=new[]{0,2,5,14,23,24,5,24}[i%8];
    for(int j=0;j<n;j++){
        float yaw=j*Mathf.PI/12;
        float radius=j%7==0?0:j%5==0?.35f:2.61f;
        var pos=n==24?new Vector3(Mathf.Cos(yaw),Mathf.Sin(yaw),0)*radius:
            new Vector3(.31f*j,Mathf.Sin(j*.67f),.27f+.11f*j);
        Call(spine,"Push",pos);
    }
    values[Array.FindIndex(args,x=>x.Name=="path")]=spine;
 }
 // 同一组输入含未落座、半数、最后一拍与不同净化层数。不能只用空的阵位比较线程结果。
 if(i%3!=0){
    int parts=1+i%5;
    int done=Mathf.Min(parts,1+(int)(parts*q));
    values[Array.FindIndex(args,x=>x.Name=="stroke")]=new Vector2(done,parts);
    values[Array.FindIndex(args,x=>x.Name=="extrusion")]=new Vector2(done,.31f+i%4*.21f);
    values[Array.FindIndex(args,x=>x.Name=="removed")]=i%4;
 }
 values[Array.FindIndex(args,x=>x.Name=="tension")]=i%3;
 poses[i]=poseCtor.Invoke(values);""")
    if tag=='tempo':
        return original('steel').replace((record.here/'steel.script').read_text().strip(),(here/'tempo.inc').read_text())
    if tag=='molt':
        return original(tag).replace('var shown=Dispatch(master,', """var distant=Dispatch(master,"v4.tail_sweep",foe.current_position);
Check(distant==null&&master.Base.data.stamina==51,"远处隔空扫尾或扣力");
Rest(foe,center+Vector2.right*1.83f);
var shown=Dispatch(master,""").replace("subject,impaired,frozen,balance","subject,impaired,outside=distant==null,frozen,balance")
    if tag.startswith("ledger-"):
        import re
        k=tag.split('-')[2]
        if k in shoot.schools:return shoot.script(tag)
        if k in arms.melee:return shoot.take.original(tag)
        src=original(tag)
        if book[k] in (11,12):
            src=src.replace('Initiate(disciple,schoolIndex,4)','Initiate(disciple,schoolIndex,9)')
            src=re.sub(r'var skill=BookAt\((\d+),4\);',r'var skill=BookAt(\1,9);',src)
        # 待创法的居民本应继续留场。通过原版收件队列逐条处理，再拍入册前快照。
        src=src.replace('var before=IndexOf(owner);',"""
for(int entry=0;entry<64&&owner.E.TryGetComponent(out Cultiway.Content.Skills.SkillStudyState queued)&&queued.Pending;entry++)
    Static("Skills.SkillStudy","ProcessCreation");
var before=IndexOf(owner);""")
        return src

    if tag.startswith('scene-') and tag.split('-')[2] in arms.melee:
        return original(tag).replace('other,id,mantra,phase,continuation,paid','other,id,mantra,paid')
    if tag.startswith("scene-") and len(tag.split('-'))>=6:
        import re
        key=tag.split("-")[2];src=original(tag)
        if 'var mantra="v4.' in src:
            src=re.sub(r'var mantra=Initiate\(owner,\d+,\d+\);','',src)
        if tag.split("-")[-1] in fields.short:
            src=src.replace("Join(enemy,16*32+19)","Join(enemy,16*32+15)")
        if key in ('ossuary','brood'):
            src=src.replace('Join(rider,16*32+13);',"""
var companion=Partner(owner);Ready(companion,center+Vector2.up);int offering=companion.getHealth();
Join(rider,16*32+13);
bool far=Static("PracticeShares","Offspring",owner,__GU__)==null;
Check(far,"异界误供");
Join(companion,17*32+12);
Check(Static("PracticeShares","Offspring",owner,__GU__)==companion,"同场未认契");
""".replace("__GU__",str(key=="brood").lower()))
            src=src.replace("var shot=Read(local,", "int cost=-1,pending=offering-companion.getHealth();var shot=Read(local,")
            src=src.replace('x=>phase.Add(x.Kind+" "+x.Target+" "+x.Amount)', 'x=>{if(x.Kind==Cultiway.Core.Skills.Spells.SpellEventKind.Released)cost=offering-companion.getHealth();phase.Add(x.Kind+" "+x.Target+" "+x.Amount);}')
            src=src.replace("other,id,mantra,phase","other,id,far,pending,cost,mantra,phase").replace("Check(paid>0&&marks.lost","Check(pending==0&&cost==2&&paid>0&&marks.lost")

        return src
    if tag=='catalog':
        return original(tag).replace('when=Read(x,"On").ToString(),','when=Read(x,"On").ToString(),condition=Read(x,"Condition").ToString(),').replace('forms.Add(new{id,title,basis,level,extra,','forms.Add(new{id,title,basis,level,extra,body=Read(recipe,"Shape").GetType().Name,')
    if tag.split('-')[0] in ('pre','post','ranks','words','heritage','tier','upper','mix','opening'):
        return capture(tag)
    return original(tag)
record.script=script
import film
def configure_media(mode=None):
    # 单场命令和并行批次走同一条路。只在验证实例里取帧，不影响模组玩家。
    global video
    if mode is None:
        mode='video' if sys.platform=='linux'and shutil.which('ffmpeg')and shutil.which('ffprobe')else 'jpg'
    if mode not in ('jpg','video','verify'):raise ValueError('未知录像方式 '+mode)
    video=mode=='video'
    record.archive_media=film.archive if video else None
configure_media(os.environ.get('CULTIWAY_FILM_MODE'))
def camera_view(tag,src):
    if tag.startswith('test-') and (video or os.environ.get('CULTIWAY_FILM_MODE')=='verify'):
        from film import uncapped
        return uncapped(src)
    if tag.startswith('pressure-') and tag.endswith('-film') and video:
        body,marker,extra=src.partition('\npublic static class LensWatch')
        assert marker
        # 计时、并行核对均不走录像通道。静态观察器留在脚本体以外。
        return film.streaming(body)+marker+extra
    if tag.startswith(('sight-','pressure-','board-','test-')):return src
    if tag.split('-')[0] in ('pre','post','ranks','words','opening','staged'):
        import stage
        src=stage.bank(src)
    src=src.replace('camera.Render();',(here/'take_picture.inc').read_text())
    if video and (film.uses_camera(src) or tag.split('-')[0]in ('lesson','fight','assembly','looking','pre','post','ranks','words','opening','bench')):
        return film.streaming(src)
    return src
def take_one(tag, producer, timeout=600):
    old=record.script
    try:
        record.script=lambda name:camera_view(name,producer(name))
        return record.run(tag,timeout=timeout)
    finally:record.script=old
def run(tags,timeout=600):
    for tag in tags:
        flag=os.environ.get("CULTIWAY_FILM_PAUSE")
        if flag and Path(flag).is_file():
            print("本批已归档，停止接新镜头",flush=True);break
        print(time.strftime('%H:%M:%S'),flush=True)
        try:
            result=take_one(tag,record.script,timeout)
            if isinstance(result,dict) and result.get('failed'):print('CHECK',tag,result['failed'],flush=True)
        except Exception as error:
            print('ERROR',tag,str(error)[:500],flush=True)
            log=out/(tag+'.log')
            if not log.exists() or not log.read_text().strip():raise
            if not json.loads(log.read_text()).get('result'):raise
if __name__=='__main__':
    args=sys.argv[1:]
    if args and args[0].endswith('*'):
        args=[args[0][:-1]+'-'+k for k in (args[1:] or list(book))]
    run(args)
