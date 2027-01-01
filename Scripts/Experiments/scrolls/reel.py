"""从真实帧出片。入场按同一个零点对齐，完整保留各自的蓄力、受击和退场，尾部不变速。"""
from pathlib import Path
import film
import argparse, collections, csv, itertools, json, os, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from functools import lru_cache
from PIL import ImageFont
import audit
p=audit.p
from books import books,labels
import films
parts=p.out/'edited'
delivery=Path.home()/'Videos/Cultiway-诸天万法-全卷'
books_cn={k:v for n,s in labels.items()for k,v in zip(books[n].split(),s.split())}
names='金行 木行 水行 火行 土行 雷道 风道 冰道 毒道 阴道 阳道 空间 时间 混沌'.split()
books_cn.update(zip(list(p.reference()['volumes'])[:14],names))
books_cn.update(common='通用仙术',loose='卷外独立术',joins='诸法合参',obstacles='格物试法')
stage_of={k:n for n,words in enumerate(audit.takes.schools,1)for k in words.split()}
stage_of.update({k:17 for k in list(p.reference()['volumes'])[:14]+['common']},loose=18)
sections=['刀锋与心念','魂契与骨蛊','煞势与劫数','愿力与山河','因果与人间','笔墨与纸符','丹火与医脉','百炼与千机','山泽与烟火','天机与商路','妖躯六部','血脉神通','魔网与守护','心智与奥术','骑士战阵','兵器与战魂','天地诸法','卷外遗篇','合参斗法']
terms={'gather_force':'聚势','gather_force_deep':'深聚势','flank_flight':'侧袭','scale_store':'蓄护','scale_growth':'渐长','scale_intake':'吞纳',
       'arc':'高弧','low_arc':'低弧','dive_flight':'俯冲','orbit_release':'绕身','orbit_release_deep':'绕身进阶','sky_fall':'天落','scale_divide':'分化'}
for source in ('Locales/basic_spells/skill_v4.csv','Locales/spell_details.csv'):
    with open(p.record.root/source,encoding='utf-8-sig')as fd:
        for row in csv.reader(fd):
            if len(row)>1 and row[0].startswith('Cultiway.SkillV4.Interaction.'):
                terms[row[0].split('.')[-1]]=row[1]
font='/usr/share/fonts/opentype/noto/NotoSansCJK-Medium.ttc'
serif='/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc'
@lru_cache(28)
def face(file,size):
    return ImageFont.truetype(file,size)
def width(content,size,file=font):
    return face(file,size).getlength(content)
def word(w):
    return ' · '.join(terms[x]for x in w)
def level_names(k):
    return films.titles(p.book.get(k,3))
def meta(k,code,mode,phase=None):
    stage=phase or (0 if k in p.shoot.schools else stage_of[k])
    parent=f'{stage:02d}-{sections[stage-1]}' if stage else '00-六脉前录'
    return Path(parent)/k/(code+'-'+mode+'.mp4')
def text(label,x,y,size,color='fff5de',font=font):
    label=label.replace("'",'’').replace(':','：').replace('%','％')
    return f"drawtext=fontfile={font}:text='{label}':fontsize={size}:fontcolor=0x{color}:x={x}:y={y}"
def line(x,y,w,h,color='76c6b0',cond=''):
    return f'drawbox=x={x}:y={y}:w={w}:h={h}:color=0x{color}:t=fill'+(f":enable='{cond}'"if cond else '')
def info(row):
    if row.get('blocked'):return row['blocked']+'  ·  未扣费'
    if row.get('accepted'):return row.get('outcome','')
    release=next((e['t'] for e in row.get('marks',[])if 'Released' in e['action']),None)
    if release is None:return ''
    return f'{release:.2f} 秒离手'
def compose(target,k,kind,title,mode,series,level=None):
    """series = [(源目录，镜头回执，片中原文，辅助题签)]。对照的每帧只读取源文件一次。"""
    count=len(series)
    if count==2:w,h,cols=960,540,2
    elif count==3:w,h,cols=704,396,3
    elif count<=6:w,h,cols=640,360,3 if count>4 else 2
    elif count<=8:w,h,cols=576,324,4
    elif count==9:w,h,cols=640,360,3
    elif count==12:w,h,cols=576,324,4
    else:w,h,cols=512,288,5
    rows=(count+cols-1)//cols
    total=max(r['frameNo']-r['start']for d,r,*_ in series)
    px,py=w*cols,(h+46)*rows
    gap=7 if mode!='duel' else 0
    frame_count=total+gap
    if mode in ('pair','words','ranks','grades') and all('scale'in r or 'camera'in r for d,r,*_ in series):
        frames=set((round(r.get('camera',r.get('scale')),2),round(r.get('rise',1.06),2),round(r.get('pan',0),2))for d,r,*_ in series)
        assert len(frames)==1,(target,frames)
    if mode=='pair' and all('scale'in r for d,r,*_ in series):
        assert len(set(r['scale']for d,r,*_ in series))==1,(target,[(str(d),r['scale'])for d,r,*_ in series])
    chapter=0 if k in p.shoot.schools else stage_of.get(k,19)
    path=delivery/target
    memo=parts/target.with_suffix('.json')
    path.parent.mkdir(exist_ok=True,parents=True)
    memo.parent.mkdir(exist_ok=True,parents=True)
    assert total>0
    shots=[]
    for d,r,cap,annotation in series:
        shots.append(dict(src=d.name,id=r['id'],sample=r.get('sample'),tier=r.get('tier'),scale=r.get('camera',r.get('scale')),rise=r.get('rise',1.06),
            title=r.get('title'),label=cap,aside=annotation,start=r['start'],stop=r['frameNo'],words=r.get('words'),
            released=next((e['t']for e in r.get('marks',[])if 'Released'in e['action']),None),
            blocked=r.get('blocked'),net=r.get('net'),duration=r.get('elapsed'),layout=r.get('setup')or ([r['x'],r['y']]if 'x'in r else None)))
        if r.get('extraEvents'):
            shots[-1]['extraEvents']=r['extraEvents']
    stamp=dict(title=title,kind=kind,section=chapter,school=k,mode=mode,cols=cols,total=frame_count,frames=total,
        size=[px,py+72],file=target.as_posix(),shots=shots,level=level,edition=4)
    if memo.is_file() and path.is_file() and json.loads(memo.read_text())==stamp and all(
        (d/r.get('receipt','proof.json')).stat().st_mtime<path.stat().st_mtime for d,r,*_ in series):
        return 0
    args=['ffmpeg','-nostdin','-hide_banner','-loglevel','error','-y','-filter_complex_threads','1']
    filters=[];tiles=[]
    for idx,(d,r,cap,annotation)in enumerate(series):
        n=r['frameNo']-r['start']
        assert film.available(d,r['start'],r['frameNo']),(d,r['start'],n)
        args+=film.source(d,r['start'])
        fx=[f'trim=end_frame={n}','setpts=PTS-STARTPTS',f'scale={w}:{h}:flags=area:out_range=tv',
            'setsar=1','format=yuv420p',f'pad={w}:{h+46}:0:44:color=0x132d30',line(0,1,w,2,'294749')]
        if frame_count>n:fx.append(f'tpad=stop_mode=clone:stop={frame_count-n}')
        shade='efba78' if mode=='pair' and idx==0 else '7de1bd'
        size=22 if w>=600 else 20
        while size>17 and width(cap,size)>w-69:size-=1
        fx +=[line(16,16,6,16,shade),text(cap,34,10,size,shade)]
        remaining=w-width(cap,size)-77
        if not annotation or width(annotation,15)>remaining:annotation=info(r)
        for point in (17,16,15):
            if annotation and width(annotation,point)<=remaining:
                fx.append(text(annotation,'w-text_w-20',14,point,'cdcfba'))
                break
        if total>n+1:
            at=f'gte(n,{n})'
            fx.append(line(w-122,h+2,108,32,'122124@0.92',at))
            fx.append(text('此处定格',w-105,h+8,17,'e2dfc7')+f":enable='{at}'")
        fx.append(line(w-2,0,2,h+46,'071d20'))
        filters.append(f'[{idx}:v]'+','.join(fx)+f'[p{idx}]')
        tiles.append(f'[p{idx}]')
    for idx in range(count,cols*rows):
        fx=[f'color=c=0x123034:s={w}x{h+46}:r=20',f'trim=end_frame={frame_count}',
            line(38,66,54,4,'be8557'),text('观 招',37,92,24,'f0bc7b',serif),
            text('起势同时开始，保留真实的蓄力与收势。',38,152,21),
            text('短招结束后定格，等长招走完。',38,198,21,'b7d4c6'),
            text('境界门槛、依托和地形仍按游戏规则生效。',38,244,20,'b7d4c6')]
        filters.append(','.join(fx)+f'[p{idx}]');tiles.append(f'[p{idx}]')
    layout='|'.join(f'{w*(i%cols)}_{(h+46)*(i//cols)}'for i in range(len(tiles)))
    tag=books_cn[k] if k in books_cn else k
    suffix=kind+('   /   '+str(level) if level else '')
    page=(f'卷 {chapter:02d}'if chapter else '六脉续录')+f'    /    {tag}    /    {title}'
    legend=suffix+'      预设试招  ·  原速'
    size,small=29,20
    while width(page,size,serif)+width(legend,small)>px-322:
        if size>24:size-=1
        elif small>15:small-=1
        elif '    /    ' in page:page=page.replace('    /    ',' / ')
        else:raise ValueError(('题签太长',page,legend,px))
    head=[f'pad={px}:{py+72}:0:72:color=0x0c2226',line(18,20,6,32,'e9b072'),
        text('诸 天 万 法',39,19,27,'efc689',serif),
        text(page,257,16+(29-size)//2,size,'fff2df',serif),
        text(legend,'w-text_w-30',24+(20-small)//2,small,'add4cb')]
    filters.append(''.join(tiles)+f'xstack=inputs={len(tiles)}:layout={layout}:fill=0x0c2226:shortest=1,'+','.join(head))
    tmp=path.with_suffix('.part.mp4')
    subprocess.run(args+['-filter_complex',';'.join(filters),'-frames:v',str(frame_count),'-c:v','libx264','-preset','fast',
        '-pix_fmt','yuv420p','-crf','18','-threads','3','-movflags','+faststart','-an',str(tmp)],check=True)
    tmp.replace(path)
    memo.write_text(json.dumps(stamp,ensure_ascii=False,indent=1))
    return path.stat().st_size

def collect(out=p.out):
    """只取完整收势。若存在多个版本，始终取最近一次有效录像。"""
    fresh=collections.defaultdict(dict)
    def index(content):
        return set(content['originals']).union(
            f.get('id')or line['joins'][j]['key']for line in content['volumes'].values() for j,f in enumerate(line['forms']))
    registered={'post':index(p.catalog()),'pre':index(p.archive())if p.archived()else set()}
    for d,r in audit.gaps.clips(out):
        if audit.gaps.alternate(d):continue
        mode=d.name.split('-')[0]
        if mode not in ('pre','post','ranks','words','opening'):continue
        if d.name.split('-')[1] in ('hand','supply','tile','rivers') and (not r.get('main') or r.get('version')!=2):continue
        if not audit.gaps.passed(r) and not (mode=='ranks' and r.get('blocked') and not r.get('paid')):continue
        if 'practiced'in r and r.get('practiced')!=r['tier']:continue
        if mode in registered and r['id']not in registered[mode]:continue
        if mode=='opening':key=r['school']
        elif mode=='words':key=(r['basis'],r['tier'],','.join(r.get('words')or[]))
        elif mode=='ranks':key=(r['id']if r.get('school')in p.arms.melee else r['basis'],r['tier'])
        else:key=r['id']
        fresh[mode][key]=(d,r)
    return fresh

def arranges(data,k):
    if k in p.arms.melee:
        import steel
        yield from steel.reels(p,data,k,level_names(k),meta,word)
        return
    cur=p.catalog()
    old=p.archive() if data['pre']else cur
    if stage_of.get(k,0)>=17:
        from appendix import banks
        lessons=[i for code,values in banks().items()if code!='rivers'for course,i in values if course==k]
        def group(m):return dict(lessons=lessons,forms=m['volumes'].get(k,{}).get('forms',[]))
        book=group(cur);bef=group(old)
    else:
        book=cur['volumes'][k];bef=old['volumes'][k]
    lv=level_names(k)
    main=[]
    for i in book['lessons']:
        if i not in data['post']:continue
        label=cur['originals'][i]['title']
        d,r=base=data['post'][i]
        key=i.removeprefix('v4.')
        tier=r['tier']
        if i in data['pre']:
            oldtype=k in p.shoot.schools
            captions=('上轮定稿','本轮复验') if oldtype else ('重制前','本次重制')
            yield meta(k,key,'pair'),k,'两轮同位'if oldtype else '重制前后',label,'pair',[
                (*data['pre'][i],captions[0],''),(*base,captions[1],'')],lv[tier]
        line=[(*base,lv[t],'原术') if tier==t else (*data['ranks'][(i,t)],lv[t],'') if (i,t)in data['ranks'] else None for t in range(len(lv))]
        if all(line):
            yield meta(k,key,'ranks'),k,'原术 · 各境修为',label,'ranks',line,None
        mods=p.variants(cur['originals'][i])
        line=[(*base,'原式','')]
        for w in mods:
            lookup=(i,tier,','.join(w))
            if lookup in data['words']:
                line.append((*data['words'][lookup],word(w),''))
        if len(line)==3:
            yield meta(k,key,'words'),k,'同境词条',label,'words',line,lv[tier]
    for n,(f,g) in enumerate(zip(book['forms'],bef['forms'])):
        if f['id']not in data['post']:continue
        after=data['post'][f['id']];before=data['pre'].get(g['id'])
        rank=lv[after[1]['tier']]
        title=f['title']
        label='旁支' if f['extra'] else '巨相' if f['level']==len(lv)-1 else '进阶'
        def cue(v):
            notes=[word(v.get('traits',[]))]if v.get('traits') else []
            if v.get('parts',1)>1:notes.append(str(v['parts'])+' 位')
            events=v.get('links',[])or[]
            when={'Damage':'实伤','StatusApplied':'状态生效','ResourceDrained':'实耗','Pulled':'牵动','Arrived':'抵达','Healed':'实疗','Gone':'消散','Intercepted':'拦截','Ground':'落地','ResourceRestored':'实收'}
            for q in events:
                event=when.get(q['when'],'后招')
                if q.get('condition')=='Displaced':event='牵至落点'if q['when']=='Pulled'else'击退收脚'
                if q.get('condition')=='Wound':event='伤处脚下'
                notes.append(event+'可接'+cur['originals'][q['next']]['title'])
            return '  /  '.join(notes)
        if before:yield meta(k,'form%02d'%n,'pair'),k,label+' · 重制前后',title,'pair',[(*before,'重制前',cue(g)),(*after,'本次重制',cue(f))],rank
        if f['extra']:continue
        if f['level']==1:
            b=f['basis']; start=data['opening'].get(k)or data['ranks'].get((b,0))
            if start:main.append((*start,lv[0]+'  ·  '+cur['originals'][b]['title'],''))
        main.append((*after,rank+'  ·  '+title,''))
    if len(main)==len(lv):
        yield meta(k,'main','grades'),k,'各境所学','原术至巨相','grades',main,None
def render(job):
    try:return compose(*job)
    except Exception as e:
        print('异常',job[0],str(e)[:200],flush=True)
        return -1
def cli():
    arg=argparse.ArgumentParser()
    arg.add_argument('names')
    arg.add_argument('--pool',type=int,default=3)
    arg.add_argument('--pick',default='')
    arg.add_argument('--list',action='store_true')
    args=arg.parse_args()
    data=collect()
    keys=p.shoot.schools if args.names=='0' else audit.takes.archive(args.names)
    jobs=[job for k in keys for job in arranges(data,k) if not args.pick or any(x in str(job[0])for x in args.pick.split(','))]
    print('选中',len(jobs),'路',args.pool,flush=True)
    if args.list:
        for j in jobs:print(str(j[0]),[p[0].name for p in j[5]])
        return
    sizes=[]
    with ThreadPoolExecutor(max_workers=args.pool) as pool:
        for i,size in enumerate(pool.map(render,jobs)):
            if size<0:print(' 未能出片',jobs[i][0],flush=True)
            sizes.append(size)
            if i%18==17:print(i+1,round(sum(sizes)/1e6,2),'MB',flush=True)
    print(len(sizes),'段',sum(x<0 for x in sizes),'异常',sum(x>0 for x in sizes),'更新',round(sum(sizes)/1e6,2),'MB')
    return int(any(x<0 for x in sizes))
if __name__=='__main__':sys.exit(cli())
