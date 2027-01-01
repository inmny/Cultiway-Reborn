"""只收录开场至一方倒下、双方均有实录出手的完整交锋。"""
from pathlib import Path
import json,subprocess,sys
from replay import dest,read,atlas

def publish(tags):
    names=atlas()
    selected=[]
    files={}
    for tag in tags:
        info=read(dest/(tag+'.cut'))
        facts=read(dest/info['proof'])
        movie=dest/info['video']
        assert facts['fallen'] and facts['frameNo']==info['frames']==len(facts['sample'])
        assert all(n['t']<r['t'] for n,r in zip(facts['sample'],facts['sample'][1:]))
        assert {m['side']for m in info['events']}=={0,1},tag
        assert facts['sample'][0]['t']<.16 and min(facts['sample'][-1][v]for v in ('left','right'))==0
        frames=int(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=nb_frames','-of','csv=p=0',str(movie)]))
        assert frames==facts['frameNo']
        for key in ('video','proof'):files[info[key]]=str(dest/info[key])
        fields=tag.split('-')
        notes=['山谷演武场' if 'yard' in fields else '开阔地','开局生命 '+str(info['health'][0])+' / '+str(info['health'][1])]
        if 'armed' in fields:notes.append('开局移除和平特质')
        if facts['limit']==0:notes.append('满血起手')
        else:notes.append('预设起手气血')
        studied=facts.get("months",0)
        tracks=[]
        if studied:
            assert "earned" in fields and facts["course"][-1]["month"]==studied
            lookup={**names,**facts["titleByKey"]}
            if any(facts["course"][0][k]for k in ("left","right")):
                assert all(facts["course"][0][k]==['v4.fireball']for k in ("left","right"))
                notes.append('入场制作器物用通用火球术作底')
            for col in ("left","right"):
                initial=set(facts["course"][0][col])
                learned=set(facts["course"][-1][col])-initial
                assert len(learned)>=2
                tracks.append(sorted({lookup[key]for key in learned if key in lookup and not lookup[key].startswith(("Cultiway.","v4."))}))
        address="-".join(info['first'])+("-earned" if studied else "")
        assert not any(record['address']==address for record in selected)
        info.update(months=studied,tracks=tracks,address=address)
        info.update(stage=3 if facts['stage']==31 else facts['stage'],key=tag,notes='　·　'.join(notes))
        selected.append(info)
    story=json.dumps(selected,ensure_ascii=False,separators=(',',':')).replace('</','<\\/')
    html=Path(__file__).with_name('fights.template').read_text().replace('__EVENTS__',story)
    from continuous import link
    if list(tags)==Path(__file__).with_name('lineup.txt').read_text().split():
        html=html.replace('<div class="links">','<div class="links">'+link(files,'duels.mp4','自主斗法'))
    subprocess.run(['node','--check','-'],input=html.split('<script>')[1].split('</script>')[0].encode(),check=True)
    (dest/'index.html').write_text(html)
    (dest/'upload.json').write_text(json.dumps(dict(files=files,file_path=str(dest/'index.html'),icon='🎥',label='诸天万法 · 自主斗法实录'),ensure_ascii=False))
    print(len(selected),'场',round(sum(x['duration']for x in selected),2),'秒',sum(x['frames']for x in selected),'帧',sum((dest/v['video']).stat().st_size for v in selected)//1048576,'MiB')
    print('覆盖',sorted({row['stage']for row in selected}))
if __name__=='__main__':publish(sys.argv[1:] or Path(__file__).with_name('lineup.txt').read_text().split())
