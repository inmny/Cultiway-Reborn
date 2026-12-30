"""用五次独立游戏导出的同机位逐帧录像制作并排对照。"""
import json
from pathlib import Path
import subprocess
import sys

NAMES = ['御剑诀','血河术','御魂诀','弦音术','落子术','画虎术','丹火术','龙吟术']
ROADS = ['剑修','血道','魂道','琴修','棋修','画修','丹修','蛟龙']
TEXT = ['引佩剑与剑器分列，掠至敌前并锋。','以两滴真血开河，实伤添涨下一重浪。','请出一念，幽门摄魄，持器人须定神。','一份余韵，三次拨弦，波过弦歇。','四手收枰，逼入角中，迟敌脚步。','耗一笔点睛，墨虎落地，随主追敌。','三候炼形。落在占料的炉旁也可助火。','蛟首昂起，声浪渐宽，震退当面来敌。']
LEVELS = [['炼气','筑基','金丹','元婴','化神'],['启灵','炼血','妖躯','妖丹','化形']]
FONT = '/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc'


def encode(args, out):
    subprocess.run(['ffmpeg','-loglevel','error','-y','-filter_complex_threads','3',*args,
                    '-c:v','libx264','-threads','4','-preset','veryfast','-crf','16','-pix_fmt','yuv420p',
                    '-movflags','+faststart',str(out)], check=True)


def caption(text, x, y, size, color='fff1d1', box=False):
    edge=':box=1:boxborderw=8:boxcolor=0x122327@0.86' if box else ''
    return f"drawtext=fontfile={FONT}:text='{text}':fontsize={size}:fontcolor=0x{color}:x={x}:y={y}{edge}"


def load(directory, level):
    rows = json.loads((directory/'proof.json').read_text())
    if len(rows)!=8:
        raise ValueError('录像不完整')
    for n, item in enumerate(rows):
        if 'error' in item:
            raise ValueError(item['error'])
        assert item['n']==n and item['level']==level and item['ended'] and item['weight']>0
        assert item['frameNo']-item['start']==97
        tape = directory/Path(item['video']).name
        log = json.loads((tape/'record.json').read_text())
        assert log['title']==item['skill'] and not log['error']
        markers=[e for e in log['events'] if e['Ability']==item['skill'] and 'Pulse' not in e['Marker']]
        for term in ['Released','Damage','Expired']:
            assert any(term in e['Marker'] for e in markers), (n,level,term)
        assert item['paid']-item['before']=={1:-2,2:-1,3:-1,5:1}.get(n,0)
        item['events']=[dict(time=round(e['Time']-log['startWorld'],3),action=e['Marker'],strength=e['Strength'])
                        for e in markers if 'Scale' not in e['Marker']]
        del item['video']
    return rows


def single(directory, level, out):
    rows=load(directory,level)
    notes=[]
    for n in range(8):
        name=LEVELS[n==7][level]
        note=caption(f'{name}   ·   {NAMES[n]}',30,28,30,box=True)
        notes.append(note+f":enable='between(n,{n*97},{n*97+96})'")
    encode(['-framerate','20','-threads','3','-i',str(directory/'%05d.png'),
            '-vf',','.join(notes),'-frames:v','776'],out/f'level{level}.mp4')
    (out/f'level{level}.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2))


def compare(out):
    args=[]
    for i in range(5):
        args+=['-threads','2','-i',str(out/f'level{i}.mp4')]
    parts=['color=c=0x10242b:s=640x360:r=20:d=38.8[title]']
    cards=['drawbox=x=34:y=39:w=3:h=274:color=0xc79b5b:t=fill',
           caption('诸 天 万 法     /     五 境 同 观',63,49,22,'d9ba81'),
           caption('实机试演   ·   预置境界与依托   ·   同机位',63,284,20,'a3beb7')]
    for n in range(8):
        for text in [caption(f'{NAMES[n]}',61,105,60),caption(f'0{n+1}     {ROADS[n]}',413,133,24,'e7b87a'),
                     caption(TEXT[n],64,217,24,'e0eee9')]:
            cards.append(text+f":enable='between(n,{n*97},{n*97+96})'")
    parts+=['[title]'+','.join(cards)+'[notes]']
    parts+=[f'[{i}:v]scale=640:360:flags=lanczos[stage{i}]' for i in range(5)]
    parts+=['[notes][stage0][stage1][stage2][stage3][stage4]xstack=inputs=6:layout=0_0|640_0|1280_0|0_360|640_360|1280_360:shortest=1']
    encode(args+['-filter_complex',';'.join(parts)],out/'five.mp4')


if __name__ == '__main__':
    root=Path(sys.argv[1])
    root.mkdir(exist_ok=True,parents=True)
    if sys.argv[2:3] == ['--record']:
        from verify import dev, script
        # 分次录制，失败时可单独指定需要补拍的境界。每次收尾前导出视频与实际事件。
        for stage in (list(map(int, sys.argv[3:])) or range(5)):
            if stage not in range(5):
                raise ValueError("境界序号应当为 0 到 4")
            code=script("sky_arts").replace("level=2,firstArt", f"level={stage},firstArt").replace(
                "movie=false","movie=true")
            source=(root/f"level{stage}.script").resolve()
            source.write_text(code, encoding="utf8")
            result=dev("default","run",source,"--timeout","400")["result"]["Result"]
            single(Path(result["dir"]),stage,root)
        if all((root/f"level{i}.mp4").exists() for i in range(5)):
            compare(root)
    elif len(sys.argv)==2:
        compare(root)
    else:
        single(Path(sys.argv[3]),int(sys.argv[2]),root)
