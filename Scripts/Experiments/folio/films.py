"""按原片时间对齐，出手后的实际帧全部保留，短镜头仅在收势后定格。"""
import argparse,json,subprocess
from pathlib import Path
from books import books,labels
root=Path(__file__).resolve().parents[3]
folder=root/'artifacts/folio'
out=folder/'film'
read=lambda p:json.loads(p.read_text())
levels=['炼气','筑基','金丹','元婴','化神']
def titles(stage):
    if stage==10:return ['启灵','炼血','妖躯','妖丹','化形']
    if stage in (11,12):
        file='magic' if stage==11 else 'knight'
        rows=(root/'Locales'/'cultisys'/(file+'.csv')).read_text().splitlines()
        return [next(x.split(',')[1] for x in rows if x.startswith('cultisys_'+file.capitalize()+'_'+str(i)+','))for i in range(10)]
    return levels

changes=['原术','绕身 · 侧袭','天落 · 渐长','高弧 · 分光','贯穿 · 五阵归返','九阵衔尾 · 连用后招']
font='/usr/share/fonts/opentype/noto/NotoSansCJK-Medium.ttc'
titlefont='/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc'

def text(s,x,y,size=27,ink='fff1d1',box=False,face=font):
    backdrop=':box=1:boxborderw=8:boxcolor=0x112329@0.88' if box else ''
    return f"drawtext=fontfile={face}:text='{s}':fontsize={size}:fontcolor=0x{ink}:x={x}:y={y}{backdrop}"

def overview():
    return {k:(stage,name)for stage,names in labels.items()for k,name in zip(books[stage].split(),names.split(),strict=True)}

def browse(key):
    stage,_=overview()[key]
    latest={}
    for p in sorted(folder.glob(f'b{stage}-*/proof.json'),key=lambda p:p.stat().st_mtime):
        for row in read(p):
            if row['school']!=key or not row['ended']:continue
            if not row.get('accepted') and not any('Released' in f['action'] for f in row['marks']):continue
            row['src']=p.parent.name
            latest[(row['slot'],row['tier'] if row['slot']=='tier' else 0)]=row
    return latest

def compose(key,mode,sequence,name,level,great,legend=None):
    args=['ffmpeg','-hide_banner','-loglevel','error','-y','-filter_complex_threads','3']
    filters=[]
    ranks=titles(level)
    title={'tier':'入门五境' if level>=11 and level!=31 else '五境同观','upper':'高阶五境','mix':'同境异法','basis':'本门原术','forms':'异招合参'}[mode]
    card=legend is not None or mode in ('tier','upper') or mode=='basis' and len(sequence)==8
    cols=2 if len(sequence)==2 else 5 if len(sequence)>16 else 4 if len(sequence)>=10 else 3
    total=max(r['frameNo']-r['start'] for r in sequence)
    assert total>0
    cells=len(sequence)+int(card)
    rows=(cells+cols-1)//cols
    w,h=(640,360) if cols<=3 and rows<=3 else (512,288)
    grid=[]
    if card:
        slab=f'color=c=0x132628:s={w}x{h}:r=20,'+','.join([
            text(name+'  /  '+title,48,62,27,'aad7c7'),
            text(great,46,131,48,face=titlefont),
            text(legend or '同一机位    ·    实机原速',49,239,24,'f5ce8e')])
        filters.append(slab+'[card]');grid.append('[card]')
    for i,row in enumerate(sequence):
        trap=folder/row['src']
        n=row['frameNo']-row['start']
        assert (trap/f"{row['frameNo']-1:05d}.jpg").exists(),trap
        args += ['-thread_queue_size','6','-threads','1','-framerate','20','-start_number',str(row['start']),'-i',str(trap/'%05d.jpg')]
        label=row.get('label',row['title'])
        if mode in ('tier','upper'):label=ranks[row['tier']]+'   '+label
        if mode=='mix' and not row.get('accepted') and not row.get('variation'):label=changes[i] if i!=4 or 'pierce_on_damage' in read(folder/'catalog/all.json')['originals'][row['basis']]['traits'] else '聚势 · 五阵归返'
        row['caption']=label
        if i==0 and not card:label=name+'   '+label
        effects=[f'trim=end_frame={n}','setpts=PTS-STARTPTS',f'scale={w}:{h}:flags=lanczos','setsar=1','format=yuv420p']
        if n<total:effects.append(f'tpad=stop_mode=clone:stop={total-n}')
        effects+=[text(label,23,19,23 if w==640 else 19,box=True)]
        if total-n>=7:
            effects+=[text('收势',w-62,h-37,17,'c1ded6',box=True)+f":enable='gte(n,{n})'"]
        filters.append(f'[{i}:v]'+','.join(effects)+f'[c{i}]');grid.append(f'[c{i}]')
    layout='|'.join(f'{w*(i%cols)}_{h*(i//cols)}' for i in range(cells))
    filters.append(''.join(grid)+f'xstack=inputs={cells}:layout={layout}:fill=0x132628:shortest=1')
    out.mkdir(parents=True,exist_ok=True)
    stem=out/(key+'-'+mode)
    subprocess.run(args+['-filter_complex',';'.join(filters),'-frames:v',str(total),'-c:v','libx264','-preset','veryfast','-threads','4',
                         '-crf','17','-pix_fmt','yuv420p','-movflags','+faststart',str(stem)+'.mp4'],check=True)
    proof=dict(cols=cols,school=name,key=key,stage=level,mode=mode,great=great,frames=total,video=stem.name+'.mp4',clips=sequence)
    (Path(str(stem)+'.json')).write_text(json.dumps(proof,ensure_ascii=False,separators=(',',':')))
    print(key,mode,len(sequence),total,flush=True)

def publish(keys,modes,rebuild):
    from arms import index,melee
    data=index(folder) if any(k=='12' or k in melee for k in keys) else read(folder/'catalog/all.json')
    schools=overview()
    for k in keys:
        if k.isdigit():yield from publish(books[int(k)].split(),modes,rebuild);continue
        stage,name=schools[k]
        current=browse(k)
        v=data['volumes'][k]
        great=next(r['title'] for r in v['forms'] if r['level']==len(v['keys'])-1 and not r['extra'])
        series={'tier':[('tier',i)for i in range(5)],'mix':[('mix'+str(i),0)for i in range(6)],
                'basis':[(x,0)for x in v['lessons']], 'forms':[('form'+str(i),0)for i in range(sum(r['extra']for r in v['forms']))]}
        if stage in (11,12):series['upper']=[('tier',i)for i in range(5,10)]
        for mode in modes:
            if mode not in series:continue
            if not rebuild and (out/(k+'-'+mode+'.json')).exists():continue
            if not series[mode]:continue
            missing=[slot for slot in series[mode] if slot not in current]
            if missing:
                print('待录',k,mode,missing,flush=True);continue
            sequence=[current[q] for q in series[mode]]
            if len(sequence)<2:continue
            compose(k,mode,sequence,name,stage,great)
            yield k,mode

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('keys',nargs='+')
    parser.add_argument('--modes',default='tier,upper,mix,forms,basis')
    parser.add_argument('--rebuild',action='store_true')
    spec=parser.parse_args()
    list(publish(spec.keys,spec.modes.split(','),spec.rebuild))
