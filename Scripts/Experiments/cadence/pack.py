"""交付目录中的链接都指向相对路径，断网也能看。"""
import json,shutil,subprocess,sys
from pathlib import Path
from render import folder,here,keys,headings,read,films,replay,continuous,overview
from audit import audit
audit()
dir=folder/'gallery'
dir.mkdir(exist_ok=True)
files={}
def add(file,rename=None):
    assert file.is_file() and file.stat().st_size>0,file
    name=rename or file.name
    files[name]=str(file)
    return name
def put(name,d):
    p=dir/name
    p.write_text(json.dumps(d,ensure_ascii=False,indent=1))
    return add(p)
def actual(key):
    r=read(folder/(key+'.log'))['result']['Result']
    assert 'error'not in r,key
    if isinstance(r,dict):r.pop('dir',None)
    return r
motion={
    'body':'先看肩，再看拳。交错换手，追拍连击。横扫切过身前，显化之后拳臂伸得更远。挥空便没有后面的踏地。',
    'sword':'回雪绕身，五剑分翼，七剑衔尾，十四剑归一。剑离阵后护面会露出空隙。看两路剑锋打实后，剑坪才从地面升起。',
    'maw':'外圈先牵人，内圈接住飞剑。留意来剑消失的位置和旋入腹中的流光。没有来招时，第二重吞口不会打开。',
    'stones':'一子一边。黑白子次第落下，局势逐渐收紧。留意尚未封住的出口，弃掉那一侧的棋子也能重新开口。',
    'strings':'看波面经过对手的时刻。追拍缩短间隔，扩势扫到背后，回澜将声浪带回身前。受惊失拍会让后面的弦音中断。',
    'crimson':'血水从足下连成河床，遇火、水或山墙断开。双蛇分汊，回澜逆流。血海流到对方脚下并造成实伤，才会引出血莲。'}
evidence={k:actual(k)for k in ['catalog','steel','knaves','brushes','formations','ranges','board','missed','silence','flood']}
assert not evidence['catalog']['issues'] and not evidence['knaves']['missed']
trail={}
data={k:[]for k in headings}
for k in keys:
    stage,name=overview()[k]
    base=str(stage)+'-'+k
    scene='scene-'+base+('-4-alone-quiet' if k=='strings' else '')
    room=actual(scene)
    assert room['ended'] and room['parked']==0 and room['frozen'] and any(x.startswith('Released')for x in room['phase']),scene
    roster=read(folder/('ledger-'+base)/'recalled.json')
    assert roster['same'] and not any(roster['diff'].values())
    evidence[name]=dict(洞天=room,回城=roster)
    for mode in ('tier','mix'):
        r=read(films.out/(k+'-'+mode+'.json'))
        url=add(films.out/r['video'])
        trail[url]=r
        data[mode].append(dict(title=name+' · '+r['great'],name=name,url=url,hint=motion[k],
            labels=[s['caption']for s in r['clips']],note='点画面或题签放大单格。'+('五境自左向右、从上到下。'if mode=='tier'else '六格均为金丹，首格为原式。')+'  同门固定机位，按世界时间原速回放。'))
for tag in (here/'lineup.txt').read_text().split():
    r=read(replay.dest/(tag+'.cut'))
    url=add(replay.dest/r['video'])
    d=read(replay.dest/r['proof'])
    assert d['fallen']>0 and len(d['sample'])==r['frames']
    trail[url]=d
    title=r['title']
    short=title+(' · 山场' if '-yard-'in tag else ' · 平野' if '棋修' in title else '')
    data['duel'].append(dict(title='化神 · '+title,name=short,url=url,
        hint='开局气血 '+str(d['limit'])+'　／　全程 '+format(r['duration'],'.2f')+' 秒　／　'+('山场' if '-yard-' in tag else '平野')+'　／　双方自行走位与选招',
        note='开场先后　'+'　→　'.join(e['name'] for e in r['events'][:6])))
put('verification.json',evidence)
put('timeline.json',trail)
links=[]
for k,title in headings.items():
    file=add(continuous.output/(title+'.mp4'),k+'.mp4')
    links.append((file,'连播 · '+title))
for k,f in [('原术与战技','catalog'),('进阶与接续','forms')]:
    links.append((add(folder/(k+'.csv'),f+'.csv'),k))
links.extend([('verification.json','实机验证记录'),('timeline.json','逐招记录')])
page=(here/'index.template').read_text().replace('__DATA__',json.dumps(data,ensure_ascii=False)).replace('__LINKS__',''.join(f'<a href="{u}" target="_blank" rel="noopener">{n} ↗</a>'for u,n in links))
subprocess.run(['node','--check','-'],input=page.split('<script>')[1].split('</script>')[0],text=True,check=True)
p=dir/'index.html'
p.write_text(page)
(dir/'upload.json').write_text(json.dumps(dict(file_path=str(p),files=files,label='诸天万法 · 六门新谱',icon='🎞️'),ensure_ascii=False))
if len(sys.argv)>1:
    copy=Path(sys.argv[1]).expanduser()
    copy.mkdir(parents=True,exist_ok=False)
    for name,src in files.items():shutil.copyfile(src,copy/name)
    shutil.copyfile(p,copy/'index.html')
print(len(files),sum(Path(v).stat().st_size for v in files.values())//1048576,'MiB')
