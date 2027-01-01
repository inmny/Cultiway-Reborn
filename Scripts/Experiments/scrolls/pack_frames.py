"""收好逐帧素材与录制时优先快写的无损视频。只处理试场所产、连续且收片回执齐全的整段。"""
import argparse,concurrent.futures,os,tempfile,json,subprocess,collections
from pathlib import Path
import film

base=Path(__file__).resolve().parents[3]/'artifacts/scrolls'
families=('post','opening','ranks','words','fight','lesson','pre','trials')
def candidates(groups,direct=False):
    for d in sorted(base.iterdir()):
        if d.is_symlink():continue
        kind=d.name.split('-')[0]
        extra='trials'in groups and kind not in families and kind not in ('pressure','sight','bench','test')
        if kind not in groups and not extra:continue
        if direct:
            if not film.streamed(d)or not (d/'footage.json').is_file():continue
            shot=json.loads((d/'footage.json').read_text())
            if shot.get('converted')or 'directBytes'in shot:continue
        else:
            if not (d/'00000.jpg').is_file()or film.streamed(d):continue
            if (d/'take.mkv').exists() or (d/'footage.json').exists():continue
        log=base/(d.name+'.log')
        script=base/(d.name+'.script')
        if script.is_file() and log.is_file():
            if extra and not film.uses_camera(script.read_text()):continue
            try:
                shot=json.loads(log.read_text())['result']
                if not shot['Success'] or not shot['Result'].get('dir'):continue
            except (ValueError,KeyError,TypeError,AttributeError):continue
            yield d

def stamp(f):
    stat=f.stat()
    return stat.st_ino,stat.st_size,stat.st_mtime_ns

def identify(d,direct):
    proof=d/('duel.json'if d.name.startswith('fight-')else'proof.json')
    if not proof.is_file():return
    result=json.loads(proof.read_text())
    if not result:return
    frames=result[-1]['frameNo'] if isinstance(result,list)else result['frameNo']
    if direct:
        files=[d/'take.mkv',d/'footage.json',proof]
        if any(f.is_symlink()for f in files):return
        state={f:stamp(f)for f in files}
        info=json.loads(files[1].read_text())
        if info.get('converted')or 'directBytes'in info or info['fps']!=20 or info['frames']!=frames:return
        if not film.available(d,0,frames):return
        return files[:1],frames,state[files[0]][1],state,info
    files=sorted(d.glob('[0-9][0-9][0-9][0-9][0-9].jpg'))
    if frames>len(files)or frames<=0 or any(f.name!=f'{i:05d}.jpg'or f.is_symlink()for i,f in enumerate(files)):return
    state={f:stamp(f)for f in [*files,proof]}
    if frames<len(files):
        # 早期补拍较短，旧镜末尾可能仍在原目录。只处理新回执覆盖的范围。
        if max(state[f][2]for f in files[frames:])>=min(state[f][2]for f in files[:frames]):return
        files=files[:frames]
    return files,frames,sum(state[f][1]for f in files),state,{}

def encode(d,replace,direct=False):
    info=identify(d,direct)
    if not info:return '略过',0,0,0
    files,n,total,state,record=info
    probe=['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=pix_fmt,color_range,width,height','-of','json']
    src=json.loads(subprocess.check_output([*probe,str(files[0])]))['streams'][0]
    fmt='gbrp' if direct else 'yuvj420p'
    if src.get('pix_fmt')!=fmt or src.get('color_range')!='pc':return '其他格式',0,0,0
    with tempfile.TemporaryDirectory(dir=d)as staging:
        path=Path(staging)/'take.mkv'
        rec=path.with_name('footage.json')
        ff=['ffmpeg','-nostdin','-loglevel','error','-xerror','-threads','1','-filter_threads','1']
        raw=['-map','0:v','-pix_fmt',fmt,'-c:v','rawvideo','-threads','1','-f','hash','-hash','sha256','pipe:1']
        codec=['libx264rgb','-preset','superfast','-crf','0','-pix_fmt','bgr0']if direct else [
               'libx264','-preset','veryfast','-qp','0','-pix_fmt',fmt]
        packed=['-map','0:v','-c:v',*codec,'-threads','2','-color_range','pc','-g','20',str(path)]
        # 原视频要读到结尾，用完整帧数排除比回执更长的旧片。逐图只收回执覆盖的范围。
        limit=[]if direct else ['-frames:v',str(n)]
        digest=subprocess.check_output([*ff,*film.source(d),*limit,*packed,*limit,*raw],text=True).strip()
        size=path.stat().st_size
        actual=film.probe(path)
        if int(actual['nb_read_packets'])!=n or actual['r_frame_rate']!='20/1' or any(
                src[k]!=actual[k] for k in ('width','height')):
            raise RuntimeError('尺寸、帧数或帧率变化 '+str(d))
        same=subprocess.check_output([*ff,'-i',str(path),*raw],text=True).strip()
        if not digest or digest!=same:raise RuntimeError('逐帧解码不符 '+str(d))
        if size>=total:return '原片更小',n,total,total
        if direct:
            if any(record[k]!=src[k] for k in ('width','height')):
                raise RuntimeError('原片与收片回执不符 '+str(d))
            record.update(directBytes=total,bytes=size,pixels=digest)
        else:
            record=dict(width=src['width'],height=src['height'],fps=20,frames=n,
                        pixels=digest,sourceBytes=total,bytes=size,converted=True)
        rec.write_text(json.dumps(record,indent=2))
        if replace:
            unexpected=not direct and ((d/path.name).exists()or (d/rec.name).exists())
            if unexpected or any(stamp(f)!=s for f,s in state.items()):
                raise RuntimeError('核对期间场景发生变动 '+str(d))
            # 只交换归档目录项，原片仍可能和另一个试场路径共用同一份数据。
            backup=[]
            if direct:
                for old in (d/path.name,d/rec.name):
                    saved=path.parent/('old-'+old.name)
                    os.link(old,saved)
                    backup.append((saved,old))
            try:
                path.replace(d/path.name)
                rec.replace(d/rec.name)
                if not film.available(d,0,n):raise RuntimeError('归档回执不符 '+str(d))
            except BaseException:
                for prior,old in backup:prior.replace(old)
                if not direct:
                    # 从逐图归档到此处尚未删除任何原片，撤销本次新写入的条目。
                    if not path.exists():(d/path.name).unlink(missing_ok=True)
                    if not rec.exists():(d/rec.name).unlink(missing_ok=True)
                raise
            if not direct:
                for f in files:f.unlink()
        return '已归档'if replace else'试算',n,total,size

if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('groups',nargs='+',choices=families)
    cli.add_argument('--replace',action='store_true')
    cli.add_argument('--direct',action='store_true',help='只把直出的无损视频压得更紧，逐像素核对原始三色')
    cli.add_argument('--workers',type=int,default=2)
    cli.add_argument('--limit',type=int)
    cli.add_argument('--pause',type=Path,help='发现标记后完成正在处理的场次，剩余可按原命令继续')
    args=cli.parse_args()
    work=list(candidates(args.groups,args.direct))
    if args.limit is not None:work=work[:args.limit]
    print(len(work),'份')
    done=collections.Counter();count=before=after=0
    def keep(d):
        if args.pause and args.pause.exists():return '待续',0,0,0
        return encode(d,args.replace,args.direct)
    with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers)as pool:
        for i,(label,n,x,y)in enumerate(pool.map(keep,work),1):
            done[label]+=1;count+=n;before+=x;after+=y
            if i%20==0 or i==len(work):print(i,dict(done),count,'帧',before,'→',after,'字节',flush=True)
