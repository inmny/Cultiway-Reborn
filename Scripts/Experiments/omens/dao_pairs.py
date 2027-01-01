"""并排输出同机位实机画面。按施法首帧同步，较早收势的保留末帧。"""
from pathlib import Path
import json,sys
from sky_film import caption,encode
d=Path(__file__).resolve().parents[3]/'artifacts/complete'
out=d/'film'
out.mkdir(exist_ok=True)
read=lambda f:json.loads(f.read_text())
names={r['key']:r['name'] for r in read(d/'restore/catalog.json')}
def row(tag,i):
    r=read(d/tag/'proof.json')[i]
    assert r['ended'] and r['ok']
    return (tag,r['firstFrame'],r['frameNo'],names[r['skill']] if tag!='mix_2' else ['原术','绕身侧袭','天降渐长','高弧分化','贯穿归阵'][i])
def film(key,pairs):
    ops=[];args=[];chapters=[];elapsed=0
    for j,(l,r) in enumerate(pairs):
        n=max(l[2]-l[1],r[2]-r[1])
        chapters.append([round(elapsed,3),l[3],r[3]])
        elapsed+=n/12
        for k,(tag,first,last,title) in enumerate((l,r)):
            ix=2*j+k
            args+=['-threads','1','-framerate','12','-start_number',str(first),'-i',str(d/tag/'%05d.jpg')]
            ops.append(f'[{ix}:v]trim=end_frame={last-first},setpts=PTS-STARTPTS,crop=800:496:80:22,pad=800:552:0:56:color=0x102425,'+caption(title,24,12,28)+f',tpad=stop_mode=clone:stop={n-(last-first)}[s{ix}]')
        ops.append(f'[s{j*2}][s{j*2+1}]hstack=inputs=2[p{j}]')
    ops.append(''.join(f'[p{i}]' for i in range(len(pairs)))+f'concat=n={len(pairs)}:v=1:a=0')
    encode(args+['-filter_complex',';'.join(ops),'-r','24'],out/(key+'.mp4'))
    (out/(key+'.json')).write_text(json.dumps(chapters,ensure_ascii=False))
    print(key,len(chapters),elapsed,flush=True)
for k in sys.argv[1:]:
    if k in ('duel','finale'):
        t=d/k;v=read(t/'duel.json')
        encode(['-framerate',str(v['fps']),'-i',str(t/'%05d.jpg'),'-frames:v',str(v['frameNo'])],out/(k+'.mp4'))
        print(k,v['fallen'],v['elapsed'],len(v['actions']))
    elif k=='arms':
        a=lambda i:row('strike_2',i)
        film(k,[(a(i),a(j))for i,j in [(0,1),(2,5),(3,4),(6,13),(8,9),(10,7),(11,12)]])
    elif k=='body':
        a=lambda i:row('walk_2',i)
        b=lambda i:row('ward_2',i)
        film(k,[(a(0),a(1)),(a(2),a(3)),(a(4),b(2)),(b(0),b(1)),(b(3),b(4)),(b(6),b(5)),(b(7),row('strike_2',13))])
    elif k=='work':
        def a(i):
            r=row('work_2',i)
            return r if i!=10 else (*r[:3],'引水 · 无源')
        film(k,[(a(i),a(j))for i,j in [(0,1),(2,3),(4,5),(4,10),(6,7),(8,9)]])
    elif k=='evolve':
        levels=['炼气','筑基','金丹','元婴','化神']
        def grade(n,i):
            r=row('compare_'+str(n),i)
            return (*r[:3],levels[n]+' · '+r[3])
        film(k,[(grade(i,n),grade(i+1,n))for n in range(3)for i in range(4)]+[(row('mix_2',0),row('mix_2',i)) for i in range(1,5)])
