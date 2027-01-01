"""卷册实机原帧。首帧按施法时刻对齐，只在先收势的镜头末尾停帧。"""
from pathlib import Path
import json,sys
from sky_film import caption,encode

adverse='--adverse' in sys.argv
rites='--rites' in sys.argv
d=Path(__file__).resolve().parents[3]/('artifacts/fifth' if adverse else 'artifacts/fourth' if rites else 'artifacts/third')
out=d/'film';out.mkdir(exist_ok=True)
read=lambda f:json.loads(f.read_text())
school=['剑修','刀修','体修','神识','幻术','国运','星辰']
grades=['炼气','筑基','金丹','元婴','化神']
turns=['原术','侧袭 · 绕身蓄势','天落 · 渐长','高弧 · 分化','贯穿 · 五阵归返','九阵衔尾 · 双重接续']
notes=['数锋实伤，再引葬剑坪','刀罡扫过，沿断口分流','出拳耗力，实伤引巨灵','禁声得手，掌中开眼','入幻方能留下镜湖','境内发印，四面封疆','星轨牵引，星火收束']
if rites:
    school=['血道','魂道','尸道','蛊道']
    notes=['实伤汇血，莲瓣逐浪开合','禁声得手，一念开一门','数矛同伤，瘴气逐面围城','蛊毒入体，群翼盘旋噬灵']
if adverse:
    school=['煞道','吞天道','天魔道','劫运道']
    notes=['七锋错拍，破甲引杀阵','九星内卷，实伤开渊','乱神入梦，借面唤形','厄印落定，灾针轮转']
books=read(d/'check/books.json') if any(k=='tier' or k.startswith('g') for k in sys.argv[1:]) else []
def segment(n,mix):
    tags=['v'+str(n)]*6 if mix else ['g'+str(i)for i in range(5)]
    rows=[read(d/key/'proof.json')[i if mix else n]for i,key in enumerate(tags)]
    frames=max(r['frameNo']-r['start']for r in rows)
    files=[];ops=[]
    for j,(key,r)in enumerate(zip(tags,rows)):
        assert r['ended'] and r['released'] and r['n']==n
        length=r['frameNo']-r['start']
        files+=['-threads','1','-framerate','14','-start_number',str(r['start']),'-i',str(d/key/'%05d.jpg')]
        title=turns[j] if mix else grades[j]+'   ·   '+books[n]['steps'][j]['title']
        if mix and not (rites or adverse) and j==4 and n==1:title='渐长 · 五阵归返'
        if mix:title=school[n]+'   /   '+title
        label=caption(title,17,8,22)
        ops.append(f'[{j}:v]trim=end_frame={length},setpts=PTS-STARTPTS,scale=640:360,pad=640:400:0:40:color=0x112527,{label},tpad=stop_mode=clone:stop={frames-length}[s{j}]')
    if not mix:
        label=caption('诸天万法    /    第五卷' if adverse else '诸天万法    /    第四卷' if rites else '诸天万法    /    第三卷',42,53,23,'96bfaa')+','+caption(school[n]+'   ·   '+books[n]['steps'][4]['title'],42,127,42)+','+caption(notes[n],42,216,28,'e7c488')+','+caption('同机位    0.7 倍速    先收势的一侧停在末帧',42,320,19,'95b4ac')
        ops.append(f'color=c=0x0b1a1b:s=640x400:r=14,trim=end_frame={frames},{label}[s5]')
    ops.append(''.join(f'[s{i}]'for i in range(6))+'xstack=inputs=6:layout=0_0|640_0|1280_0|0_400|640_400|1280_400:shortest=1')
    target=d/(('mix' if mix else 'tier')+str(n)+'.mp4')
    encode(files+['-filter_complex',';'.join(ops),'-r','28'],target)
    print(target.name,frames,flush=True)
    return target,frames
def compose(tag):
    t=0;chapters=[];seq=[]
    for n,label in enumerate(school):
        clip,frames=segment(n,tag=='mix')
        chapters.append([round(t,3),label]);t+=frames/14
        seq.append("file '"+clip.name+"'")
    (d/'order.txt').write_text('\n'.join(seq))
    import subprocess
    subprocess.run(['ffmpeg','-y','-loglevel','error','-f','concat','-safe','0','-i',str(d/'order.txt'),'-c','copy','-movflags','+faststart',str(out/(tag+'.mp4'))],check=True)
    (out/(tag+'.json')).write_text(json.dumps(chapters,ensure_ascii=False))
def single(tag):
    rows=read(d/tag/'proof.json')
    parts=[];chapters=[]
    for i,r in enumerate(rows):
        a,b=r['start'],r['frameNo']
        chapters.append([a/20,school[i]])
        title=grades[int(tag[1])]+'    '+school[i]+' · '+books[i]['steps'][int(tag[1])]['title']
        parts.append(caption(title,20,12,24)+f":enable='between(n,{a},{b-1})'")
    encode(['-framerate','20','-i',str(d/tag/'%05d.jpg'),'-frames:v',str(rows[-1]['frameNo']),'-vf','pad=960:590:0:50:color=0x102222,'+','.join(parts)],out/(tag+'.mp4'))
    (out/(tag+'.json')).write_text(json.dumps(chapters,ensure_ascii=False))
for tag in (k for k in sys.argv[1:] if not k.startswith('--')):
    if tag in ('duel','plain','long','veil'):
        duel=read(d/tag/'duel.json')
        encode(['-framerate',str(duel['fps']),'-i',str(d/tag/'%05d.jpg'),'-frames:v',str(duel['frameNo'])],out/(tag+'.mp4'))
    elif tag.startswith('g'):single(tag)
    else:compose(tag)
