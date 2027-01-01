"""从全片取完整的一次对照。保留原速、相同画幅和所有尾帧，按原记录添加章节与看点。"""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import sys,csv,json,subprocess
import folio_book as shelf
from reel import delivery,parts,width,text,serif,line,font,p

here=Path(__file__).resolve().parent
under=p.out/'selected'
gold,leaf,milk,sky='efb476','8ae2c5','faf2dc','accbc3'
def read(short):
    items={r['key']:r for r in shelf.catalog(True,False)}
    whole=[]
    for s in (here/'selection.txt').read_text().splitlines():
        if s.startswith('#'):
            _,act,group=s.split()
            continue
        who,key,kind,caption=s.split(' ',3)
        if short and who!='A':continue
        if key not in items or kind not in items[key]['clips']:raise ValueError('待成片 '+key+' '+kind)
        r=items[key];movie=r['clips'][kind]
        desc=json.loads((parts/Path(movie['file']).with_suffix('.json')).read_text())
        title=r['title'].split(' · ')[0] if r['group']=='试招'else r['title']
        if r['group']=='全卷':title=r['title'].split(' · ')[0]+' · 各境所学'
        whole.append((key,act,group,title,caption,r,movie,desc))
    if short:
        assert len(whole)==18,'开卷选映数量不符'
    else:
        chapters={q[5]['section']for q in whole}
        assert chapters==set(range(20)),('缺卷',sorted(set(range(20))-chapters))
    return whole

def fit(label,x,y,size,available,color,face=font):
    while width(label,size,face)>available:size-=1
    if size<16:raise ValueError(label)
    return text(label,x,y,size,color,face)
def panel(i,total,item):
    key,act,group,title,caption,r,c,desc=item
    n=c['frames']
    m=c['mode']
    w,h=c['size']
    strips=c['cols']
    rows=(len(c['actors'])+strips-1)//strips
    wide=rows==1
    frame=1920
    def center(q):return str(q)+'-text_w/2'
    if wide:
        assert h-72-46==w//strips*9//16
        cw=1920//strips;ch=cw*9//16
        off=288 if strips==2 else 358
        layers=[f"crop={w}:{h-118}:0:116",f"scale=1920:{ch}:flags=area"]
    else:
        sx=h-72
        frame=min(1920,int((808/sx)*w*.5)*2)
        ch=round(sx*frame/w*.5)*2
        off=134+(808-ch)//2
        layers=[f"crop={w}:{sx}:0:72",f"scale={frame}:{ch}:flags=lanczos"]
    layers.extend(['setsar=1','format=yuv420p',f'pad=1920:1080:(ow-iw)/2:{off}:color=0x0b1a1c'])
    # 画框外留出两行，标清进阶、境界和操作条件。影片中原有的定格标记不裁掉。
    a=32 if wide else 17
    left=63
    labels=[line(0,0,1920,6,'163c38'),line(0,0,round(1920*(i+1)/total),6,leaf),
        text('诸  天  万  法',left,a+10,33,gold,serif),
        line(273,a+11,2,35,'335046'),text(group,301,a+12,30,sky,serif),
        text(f'{i+1:02d}  /  {total}',"w-62-text_w",a+12,30,sky)]
    source=shelf.headings[m]
    if r['section']!=19:source=shelf.schools[r['school']]+'   ·   '+source
    if c['rank']:source+='   /   '+c['rank']
    note='布置试场    ·    实机原速'
    if wide:
        labels.extend([fit(title,61,104,64,1178,milk,serif),fit(source,'w-text_w-62',132,29,625,leaf),
                    line(63,196,1794,2,'2a4946')])
        for j,v in enumerate(c['actors']):
            x=j*cw;mid=x+cw//2
            shade=gold if j==0 and m=='pair'else leaf
            label=v['label']
            labels.extend([fit(label,center(mid),off-57,34,cw-70,shade),
                        line(x,off,cw-2,3,shade)])
            foot=v.get('aside')or ''
            if foot:labels.append(fit(foot,center(mid),off+ch+27,26,cw-64,sky))
            if j:labels.append(line(x-3,off,6,ch,'081416'))
        # 三栏片的空余一行放本场收势时刻，避免把短招定格当成冷却。
        if strips==3:
            for j,v in enumerate(c['actors']):
                ms=v['stop']/20
                labels.append(text(f'实录 {ms:.2f} 秒',center(cw*j+cw//2),off+ch+91,24,'82a69b'))
        mark=924
    else:
        labels.extend([fit(title,62,73,39,1024,milk,serif),fit(source,'w-62-text_w',79,25,693,leaf)])
        mark=950
    labels.extend([line(63,mark,1794,2,'2a4946'),line(63,mark+31,6,33,gold),
        fit(caption,89,mark+28,31,1420,milk,serif),text(note,'w-text_w-62',mark+37,23,'85aa9f')])
    layers.extend(labels)
    return ','.join(layers)
def length(file):
    raw=subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=width,height,nb_frames',
      '-of','csv=p=0',file],text=True)
    return tuple(map(int,raw.strip().split(',')))
def render(args):
    i,total,item,folder=args
    key,act,group,title,caption,r,c,desc=item
    src=delivery/c['file'];target=folder/f'{i:03d}.mp4'
    mark=folder/f'{i:03d}.filter'
    blend=panel(i,total,item)
    if target.is_file()and mark.is_file()and mark.read_text()==blend and target.stat().st_mtime>src.stat().st_mtime:
        return target
    temp=target.with_suffix('.part.mp4')
    subprocess.run(['ffmpeg','-nostdin','-hide_banner','-loglevel','error','-y','-filter_threads','1','-threads','1',
      '-i',src,'-vf',blend,'-threads','3','-an','-c:v','libx264','-crf','16','-g','40','-preset','faster',
      '-pix_fmt','yuv420p','-video_track_timescale','20000',temp],check=True)
    assert length(temp)==(1920,1080,c['frames'])
    mark.write_text(blend);temp.replace(target)
    print(i+1,title,c['frames'])
    return target
def make(short,shoot):
    items=read(short)
    target=delivery/('开卷十八式.mp4' if short else '诸天万法 · 十九卷选映.mp4')
    folder=under/('short'if short else'long')
    folder.mkdir(parents=True,exist_ok=True)
    n=len(items)
    if short:assert n==18
    tape=[';FFMETADATA1','title=诸天万法 · '+target.stem,'comment=脚本预置试场，完整起势、触身与收势。同步播放，短招收势后定格。']
    table=[['起止时刻','卷','门路','术名','片段','看点','原片']]
    jobs=[]
    def clock(n):return '%02d分%02d.%02d秒'%(n//1200,n//20%60,n%20*5)
    start=0
    for i,item in enumerate(items):
        key,act,group,title,caption,r,c,desc=item
        stops=start+c['frames']
        tape.extend(['[CHAPTER]','TIMEBASE=1/20',f'START={start}',f'END={stops}',f'title={i+1:02d}  {title}'])
        table.append([clock(start)+' — '+clock(stops),shelf.cover[r['section']],shelf.schools[r['school']],title,shelf.headings[c['mode']],caption,c['file']])
        jobs.append((i,n,item,folder))
        panel(i,n,item)
        start=stops
    print('完整片段',n,clock(start))
    if not shoot:return
    with ThreadPoolExecutor(max_workers=3)as pool:shots=list(pool.map(render,jobs))
    listing=folder/'order.txt'
    listing.write_text('\n'.join('file '+p.name for p in shots))
    chapters=folder/'chapters.ffmeta'
    chapters.write_text('\n'.join(tape))
    temp=target.with_suffix('.tmp.mp4')
    subprocess.run(['ffmpeg','-nostdin','-hide_banner','-loglevel','error','-y','-f','concat','-safe','0','-i',listing,
                    '-f','ffmetadata','-i',chapters,'-map','0:v','-map_chapters','1','-map_metadata','1','-c','copy',
                    '-movflags','+faststart',temp],check=True)
    assert length(temp)==(1920,1080,start)
    temp.replace(target)
    with target.with_suffix('.csv').open('w',encoding='utf-8-sig',newline='') as fd:csv.writer(fd).writerows(table)
    print(target,target.stat().st_size)
if __name__=='__main__':make(sys.argv[1]=='short','render'in sys.argv)
