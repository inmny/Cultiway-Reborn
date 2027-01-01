"""预置境界、习得配方和目标。镜头只读取游戏里的正式施放与回执。"""
import json
import shutil
import subprocess
import sys
from pathlib import Path
import verify

root=Path(__file__).resolve().parents[3]
out=root/'artifacts/second'
out.mkdir(parents=True,exist_ok=True)

def take(tag):
    name='dao_duel' if tag=='duel' else 'dao_show'
    body=Path(__file__).with_name(name+'.script').read_text().strip()
    s=verify.script(name)
    assert body in s
    if name=='dao_show':
        mix=tag.startswith('v')
        if mix and tag[1:]:
            body=body.replace('int branch=5;',f'int branch={int(tag[1:])};')
        grade=2 if mix else int(tag[0])
        start=7 if tag.endswith('b') else 0
        stop=6 if mix else start+7
        intro=f'int tier={grade},beginAt={start},stopAt={stop};bool record=true,variants={str(mix).lower()};'
        body=body.replace('int tier=4,beginAt=0,stopAt=14;bool record=false,variants=false;',intro)
        body=body.replace('lens=6.1f;lookAt=center+Vector2.up*.47f;', 'lens=7.1f;lookAt=center+Vector2.up*1.06f;')
    text=s.replace(Path(__file__).with_name(name+'.script').read_text().strip(),'try{\n'+body+'\n}catch(Exception ex){return new{error=ex.ToString(),dir};}')
    # 只调整录制分辨率和帧格式，保留正式导出的事件带。
    text=text.replace('1280,720','960,540').replace('EncodeToPNG(shot)','EncodeToJPG(shot,97)').replace('bytes.Length>24000','bytes.Length>2500').replace('ToString("D5")+".png"','ToString("D5")+".jpg"')
    case=out/(tag+'.script')
    case.write_text(text)
    with (out/(tag+'.log')).open('w') as log:
        subprocess.run([sys.executable,'.agents/skills/develop/scripts/dev.py','run',str(case),'--timeout','360'],cwd=root,stdout=log,check=True)
    result=json.loads((out/(tag+'.log')).read_text())['result']['Result']
    if 'error' in result:raise RuntimeError(result['error'][:450])
    source=Path(result['dir'])
    folder=out/tag
    folder.mkdir(exist_ok=True)
    for f in source.glob('*.jpg'):shutil.copyfile(f,folder/f.name)
    if name=='dao_duel':
        d=json.loads((source/'duel.json').read_text())
        shutil.copyfile(source/'events.json',folder/'events.json')
        d.pop('dir')
        print(tag,d['elapsed'],d['fallen'],len(d['actions']),d['sample'][-1],flush=True)
    else:
        from dao_film import rows
        d=rows(source)
        print(tag,[(r['shot'],r['hits'],r['released'],len(r['follow']))for r in d],flush=True)
    (folder/'data.json').write_text(json.dumps(d,ensure_ascii=False))
if __name__=='__main__':
    for shot in sys.argv[1:]:take(shot)
