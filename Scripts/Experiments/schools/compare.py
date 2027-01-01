"""同一门的旧、新金丹原式从各自词条片中逐帧取左格。短格只在收势后定格。"""
import json,sys,subprocess
from pathlib import Path
from finish import codes,films,read,continuous,folder
before=folder.with_name('schools-original')/'film'

def pair(basis,previous):
    ident=basis[3:]
    filename=ident+'-mix.json'
    old,new=(read(d/filename)for d in [previous,films.out])
    shots=[v['clips'][0]for v in (old,new)]
    assert all(r['basis']==basis==r['id'] and r['tier']==2 and r['ended'] and not r['words'] for r in shots)
    assert new['great']==old['great'] and new['school']==old['school']
    lengths=[s['frameNo']-s['start']for s in shots]
    total=max(lengths)
    dest=films.out/(ident+'-pair.mp4')
    inputs=[previous/old['video'],films.out/new['video']]
    proof=dest.with_suffix('.json')
    if not dest.exists() or not proof.exists() or min(dest.stat().st_mtime,proof.stat().st_mtime)<max(f.stat().st_mtime for f in inputs):
        args=['ffmpeg','-hide_banner','-loglevel','error','-y','-filter_complex_threads','2']
        filters=[]
        for i,(name,n) in enumerate(zip(['重制前','重制后'],lengths)):
            label=films.text(name,540,19,23,'ffe2aa' if i==0 else 'a7f6dc',True)
            args+=['-threads','2','-i',str(inputs[i])]
            filters.append(f'[{i}:v]crop=640:360:0:0,trim=end_frame={n},setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop={total-n},{label}[x{i}]')
        subprocess.run(args+['-filter_complex',';'.join(filters+['[x0][x1]hstack=inputs=2:shortest=1']),'-frames:v',str(total),
            '-c:v','libx264','-threads','3','-preset','veryfast','-crf','15','-movflags','+faststart',str(dest)],check=True)
        proof.write_text(json.dumps(dict(cols=2,key=ident,frames=total,video=dest.name,clips=shots),ensure_ascii=False))
        print(new['school'],new['great'],total,flush=True)
    return dest,total,new['school']+' · '+new['great']

if __name__=='__main__':
    previous=Path(sys.argv[1])if len(sys.argv)>1 else before
    chunks=[pair(basis,previous)for k,j,basis in codes() if (films.out/(basis[3:]+'-mix.json')).is_file()]
    if len(chunks)==65:continuous.join('新旧同观',chunks)
