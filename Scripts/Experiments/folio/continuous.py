"""把同尺寸的独立实录原样串接。按真实帧号写入章节，检查帧数及完整解码。"""
from pathlib import Path
import json, subprocess
from tempfile import TemporaryDirectory
from films import folder,read,overview,out
from replay import dest
from gallery import names

output=folder/'continuous'

def series():
    ranks=[]
    variants=[]
    encounters=[]
    for key,(stage,name) in overview().items():
        lead=names[stage]+' · '+name
        for mode in ('tier','upper','mix'):
            if mode=='upper' and stage not in (11,12):continue
            row=read(out/(key+'-'+mode+'.json'))
            sub=' · '+('前五阶' if mode=='tier' else '后五阶') if stage in (11,12) and mode!='mix' else ''
            line=(out/row['video'],row['frames'],lead+sub)
            (variants if mode=='mix' else ranks).append(line)
    for tag in Path(__file__).with_name('lineup.txt').read_text().split():
        take=read(dest/(tag+'.cut'))
        lead='自悟' if '-earned-' in tag else '演武'
        encounters.append((dest/take['video'],take['frames'],lead+' · '+take['left']+' 对 '+take['right']+' · '+take['level']))
    return [('各境同观',ranks),('同境六变',variants),('自主斗法',encounters)]

def link(files,key,title):
    movie=output/(title+'.mp4')
    record=output/(title+'.json')
    if not movie.exists() or not record.exists():return ''
    duration=round(float(read(record)['streams'][0]['duration']))
    files[key]=str(movie)
    return f'<a target="_blank" rel="noopener" href="{key}">连播 · {title} {duration//60}:{duration%60:02d} ↗</a>'

def join(title,clips):
    manifest=['ffconcat version 1.0']
    meta=[';FFMETADATA1','title=诸天万法 · '+title]
    end=0
    for path,n,chapter in clips:
        start=end
        end+=n
        manifest.append("file '"+str(path.resolve()).replace("'","'\\''")+"'")
        meta.extend(['[CHAPTER]','TIMEBASE=1/20','START='+str(start),'END='+str(end),'title='+chapter])
    target=output/(title+'.mp4')
    with TemporaryDirectory() as tmp:
        feed=Path(tmp)/'list.txt'
        marks=Path(tmp)/'index.txt'
        feed.write_text('\n'.join(manifest)+'\n')
        marks.write_text('\n'.join(meta)+'\n')
        subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-y','-f','concat','-safe','0','-i',str(feed),
                        '-f','ffmetadata','-i',str(marks),'-map','0:v:0','-map_metadata','1','-map_chapters','1',
                        '-c:v','copy','-movflags','+faststart',str(target)],check=True)
    test=json.loads(subprocess.check_output(['ffprobe','-loglevel','error','-select_streams','v:0','-show_entries',
        'stream=nb_frames,r_frame_rate,duration:chapter=start_time,end_time:chapter_tags=title','-of','json',str(target)]))
    frames=test['streams'][0]
    assert frames['r_frame_rate']=='20/1' and int(frames['nb_frames'])==end
    assert abs(float(frames['duration'])-end/20)<.01
    count=0
    for block,(_,length,label)in zip(test['chapters'],clips,strict=True):
        assert block['tags']['title']==label and abs(float(block['start_time'])-count/20)<.001
        count+=length
        assert abs(float(block['end_time'])-count/20)<.001
    print(title,len(clips),'章',end,'帧',end/20,'秒',flush=True)
    (output/(title+'.json')).write_text(json.dumps(test,ensure_ascii=False,indent=2))
    subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-xerror','-threads','6','-i',str(target),
                    '-map','0:v:0','-f','null','-'],check=True)
    print(title,'解码通过',flush=True)

if __name__=='__main__':
    output.mkdir(exist_ok=True)
    for title,clips in series():join(title,clips)
