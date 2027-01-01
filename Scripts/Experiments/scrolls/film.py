"""同机位取帧与分段读取。将整批流送入短关键帧间隔的无损片，不给游戏线程做逐图压缩。"""
from pathlib import Path
import os,sys,re,subprocess,json

def profile(raw):
    watch='double[] segments=new double[6];long Watch()=>System.Diagnostics.Stopwatch.GetTimestamp();\n'
    left=raw.index('void RecordFrame(string path)')
    src=raw[:left]+watch+raw[left:]
    for i,flag in enumerate([' var oldTarget=camera.targetTexture;', 'camera.Render();','  shot.ReadPixels(','  var bytes=ImageConversion.EncodeToJPG(', '  System.IO.File.WriteAllBytes(path,bytes);', ' }finally{\n  camera.targetTexture=oldTarget;']):
        assert src.count(flag)==1,flag
        timer='long splitTick=Watch();'if i==0 else f'segments[{i-1}]+=(Watch()-splitTick)*1000d/System.Diagnostics.Stopwatch.Frequency;splitTick=Watch();'
        src=src.replace(flag,timer+'\n'+flag)
    return src.replace('return new{dir,failed,count=evidence.Count,frameNo};','return new{dir,failed,count=evidence.Count,frameNo,segments};')

def uses_camera(raw):
    # 统一演武入口按同一顺序写取帧号和施放回执。只取证、单独拍照或另有时基的脚本仍按原约定。
    return ('void Collect('in raw and 'FileOf("proof"'in raw and '".jpg"'in raw
            and 'TextureFormat.RGB24'in raw and 'public static class 'not in raw
            and 'GetTemporary(960,540,'in raw.replace(' ','')
            and re.search(r'captureFramerate\s*=\s*20\s*;',raw) is not None)

def streaming(raw):
    sign=re.search(r'void (RecordFrame|Record)\(string path\)\s*\{',raw)
    if not sign or 'camera.Render();'not in raw or 'TextureFormat.RGB24'not in raw:raise ValueError('未找到取帧相机')
    begin=raw.index('camera.targetTexture=buffer;',sign.end())
    stop=raw.index('RenderTexture.active=buffer;',begin)
    final=raw.index('\n}',raw.index('RenderTexture.ReleaseTemporary(buffer);',stop))
    draw=raw[begin:stop]
    prep=raw[sign.end():raw.index("var oldTarget=",sign.end())]
    if "GetTemporary(960,540,"not in raw[sign.end():begin].replace(" ",""):
        raise ValueError("试场相机尺寸不匹配")
    send=prep+"""
    if(filmEncoder==null)OpenFilm(path);
    if(filmNext-filmSent>=filmDepth)SendOldest();
    int pending=filmNext;int at=pending%filmDepth;
    var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
    var buffer=filmImages[at];
    long stamp=StampFilm();
    try{
        """+draw+"""
        filmStatus[at]=0;
        filmReads[at]=UnityEngine.Rendering.AsyncGPUReadback.RequestIntoNativeArray(
            ref filmPixels[at],buffer,0,TextureFormat.RGBA32,request=>{
                if(pending>=filmSent)System.Threading.Volatile.Write(ref filmStatus[at],request.hasError?-1:1);
            });
        filmNext++;
    }finally{
        camera.targetTexture=oldTarget;RenderTexture.active=oldActive;
        filmPaint+=FilmElapsed(stamp);
    }
    while(filmSent<filmNext&&System.Threading.Volatile.Read(ref filmStatus[filmSent%filmDepth])!=0)SendOldest();"""
    src=raw[:sign.end()]+send+raw[final:]
    first=next(line for line in src.splitlines() if line.strip() and not line.lstrip().startswith(('using ','#','//')))
    i=src.index(first)
    return src[:i]+Path(__file__).with_name('film.inc').read_text()+'\ntry{\n'+src[i:]+'\n}finally{CloseFilm();}\n'

def probe(path):
    return json.loads(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-count_packets',
           '-show_entries','stream=width,height,nb_read_packets,r_frame_rate','-of','json',str(path)]))['streams'][0]

def archive(src,target):
    import shutil,tempfile
    clip=src/'take.mkv';stamp=src/'footage.json'
    if not stamp.exists():
        if clip.exists():raise RuntimeError('未得到收片回执 '+str(src))
        return
    info=json.loads(stamp.read_text())
    assert info['frames']>0 and info['fps']==20
    shape=probe(clip)
    assert (shape['width'],shape['height'],shape['r_frame_rate'],int(shape['nb_read_packets']))==(
        info['width'],info['height'],'20/1',info['frames']), (target,shape,info)
    for leaf,key in [('duel.json','frameNo'),('proof.json','frameNo')]:
        if (src/leaf).is_file():
            out=json.loads((src/leaf).read_text())
            last=out[-1] if isinstance(out,list)else out
            if key in last:assert last[key]==info['frames'],(target,last[key],info)
    readings=src/'pressure.json'
    if readings.is_file():
        assert json.loads(readings.read_text())['tested']['frameNo']==info['frames'],target
    # 同卷同盘只挂一次。开发环境收回时，归档仍有自己的目录项。
    with tempfile.TemporaryDirectory(dir=target)as staging:
        temp=Path(staging)/clip.name
        try:os.link(clip,temp)
        except OSError:shutil.copyfile(clip,temp)
        temp.replace(target/clip.name)
    shutil.copyfile(stamp,target/stamp.name)

def streamed(folder):
    # 同名场景可能从逐图补录成视频，也可能反过来。早一版的残留文件不参与读取。
    clip=folder/'take.mkv'
    frame=folder/'00000.jpg'
    return clip.is_file() and (not frame.is_file() or clip.stat().st_mtime_ns>=frame.stat().st_mtime_ns)

def available(folder,start,end):
    clip=folder/'take.mkv';meta=folder/'footage.json'
    if streamed(folder):
        if not meta.is_file():return False
        data=json.loads(meta.read_text())
        if 'bytes' in data and clip.stat().st_size!=data['bytes']:return False
        return 0<=start<end<=data['frames']
    return start<end and all((folder/f'{n:05d}.jpg').is_file()for n in range(start,end))

def source(folder,first=0):
    clip=folder/'take.mkv'
    if streamed(folder):
        return ['-threads','1','-ss','%.3f'%(first/20),'-i',str(clip)]
    return ['-threads','1','-framerate','20','-start_number',str(first),'-i',str(folder/'%05d.jpg')]

def uncapped(raw):
    line=next(s for s in raw.splitlines()if s.strip()and not s.lstrip().startswith(('using ','#','//')))
    i=raw.index(line)
    return raw[:i]+"""
int paceBefore=UnityEngine.Application.targetFrameRate;
int syncBefore=QualitySettings.vSyncCount;
try{
    QualitySettings.vSyncCount=0;
    UnityEngine.Application.targetFrameRate=-1;
"""+raw[i:]+"""
}finally{UnityEngine.Application.targetFrameRate=paceBefore;QualitySettings.vSyncCount=syncBefore;}
"""

def frames(folder,first,end,step=1,grey=False,size=(240,135)):
    """按实录帧号取样。一镜只开一次解码器，兼容先前验收过的逐图镜头。"""
    from PIL import Image
    assert 0<=first<end and step>=1
    indexes=range(first,end,step)
    mode='L' if grey else 'RGB'
    if not streamed(folder):
        for i in indexes:
            with Image.open(folder/f"{i:05}.jpg") as im:
                im.draft(mode,size)
                pic=im.convert(mode)
                if im.size!=size:pic=pic.resize(size)
            yield i,pic
        return
    select=f'select=not(mod(n\\,{step})),scale={size[0]}:{size[1]}:flags=area'
    cmd=['ffmpeg','-nostdin','-v','error',*source(folder,first),'-filter_threads','1','-vf',select,
         '-fps_mode','passthrough','-frames:v',str(len(indexes)),'-pix_fmt','gray'if grey else'rgb24',
         '-threads','1','-f','rawvideo','pipe:1']
    count=size[0]*size[1]*(1 if grey else 3)
    with subprocess.Popen(cmd,stdout=subprocess.PIPE)as decode:
        try:
            for i in indexes:
                raw=decode.stdout.read(count)
                if len(raw)!=count:raise RuntimeError(f"{folder} 缺少帧 {i}")
                yield i,Image.frombytes(mode,size,raw)
            if decode.wait(timeout=30):raise RuntimeError('取样失败 '+str(folder))
        finally:
            if decode.poll() is None:decode.kill()
