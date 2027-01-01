"""为便携影集做等帧数的小码率副本。完整分辨率的原片和实录回执不经此步骤。"""
import argparse,concurrent.futures,subprocess,sys,tempfile
from pathlib import Path
import reel

def probe(path):
    return tuple(map(int,subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0',
        '-of','csv=p=0','-show_entries','stream=width,height,nb_frames',path],text=True).strip().split(',')))
def build(folder,relative,force,q,x):
    old=reel.delivery/relative;dest=folder/relative
    amount=old.stat().st_size
    if not force and dest.is_file() and dest.stat().st_mtime>old.stat().st_mtime:
        return amount,dest.stat().st_size
    dest.parent.mkdir(exist_ok=True,parents=True)
    w,h,n=probe(old)
    family=relative.parts[0][:2]
    duel=old.name.endswith('-duel.mp4')
    width=min(w,x or (1104 if duel else 1472 if family=='00' else 1540))
    quality=q or (24 if duel else 25)
    with tempfile.TemporaryDirectory(dir=dest.parent) as tmp:
        stage=Path(tmp)/'picture.mp4'
        subprocess.run(['ffmpeg','-nostdin','-y','-v','error','-threads','1','-filter_threads','1','-i',old,
            '-vf','scale='+str(width)+':-2:flags=lanczos,setsar=1','-movflags','+faststart','-an',
            '-pix_fmt','yuv420p','-c:v','libx264','-preset','slow','-crf',str(quality),'-threads','2',stage],check=True)
        assert probe(stage)[2]==n,old
        stage.replace(dest)
    return amount,dest.stat().st_size

def main():
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('sections',nargs='+')
    p.add_argument('--quality',type=int)
    p.add_argument('--width',type=int)
    p.add_argument('--workers',type=int,default=3)
    p.add_argument('--force',action='store_true')
    p.add_argument('--pick',default='')
    p.add_argument('--pause',type=Path,help='文件出现后，完成正在转制的片段并停止接片')
    a=p.parse_args()
    chapters={'records':{0,19},'lessons':set(range(1,19)),'all':set(range(20))}
    selected=set()
    for arg in a.sections:
        selected.update(chapters[arg]if arg in chapters else {int(arg)})
    paths=sorted(f.relative_to(reel.delivery) for f in reel.delivery.glob('*-*/**/*.mp4')if not f.name.endswith('.part.mp4')
         and int(f.relative_to(reel.delivery).parts[0][:2])in selected and (not a.pick or a.pick in str(f)))
    if 19 in selected:
        paths.extend(path.relative_to(reel.delivery) for path in (reel.delivery/'复验').glob('*.mp4')
                     if (reel.parts/'复验'/path.with_suffix('.json').name).exists() and (not a.pick or a.pick in path.name))
        paths.extend(x.relative_to(reel.delivery)for name in ['开卷十八式.mp4','诸天万法 · 十九卷选映.mp4']
                     if (x:=reel.delivery/name).exists() and (not a.pick or a.pick in name))
    assert a.folder.resolve()!=reel.delivery.resolve()
    total=kept=0
    print(len(paths),'段')
    def take(r):
        if a.pause and a.pause.exists():return None
        return build(a.folder,r,a.force,a.quality,a.width)
    left=0
    with concurrent.futures.ThreadPoolExecutor(max_workers=a.workers) as pool:
        for i,result in enumerate(pool.map(take,paths),1):
            if result is None:
                left+=1
                continue
            size,amount=result
            total+=size;kept+=amount
            if i%36==0 or i==len(paths):
                print(i,round(total/2**20,1),'→',round(kept/2**20,1),'MiB', round(kept/total,3),paths[i-1],flush=True)
    if left:print('停止接片，余下',left,'段。移除暂停标记后可按原命令继续。')
if __name__=='__main__':main()
