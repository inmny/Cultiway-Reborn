"""用五次独立游戏导出的同机位逐帧录像制作并排对照。"""
import json
from pathlib import Path
import subprocess
import sys

NAMES = ['御剑诀','血河术','御魂诀','弦音术','落子术','画虎术','丹火术','龙吟术']
ROADS = ['剑修','血道','魂道','琴修','棋修','画修','丹修','蛟龙']
TEXT = ['一锋、双剑、七星、游龙、剑雨。','以两滴真血开河，各支遇血而涨。','器中借一念，绕身俯冲，拘魂回扯。','一份余韵，三次拨弦，波过弦歇。','四手收枰，逼入角中，迟敌脚步。','耗一笔点睛，墨虎落地，随主追敌。','三候炼形。落在占料的炉旁也可助火。','蛟首昂起，声浪渐宽，震退当面来敌。']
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
        for term in ['Released','Arrived' if n==5 else 'Damage']:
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


# 同一金丹、同一机位，每列一条完整记录。开头并排慢放，随后逐条原速看细节。
FORMS = [
    ['深聚势 · 一剑','绕身 · 侧袭','天落 · 渐长','七剑 · 衔尾回阵','剑雨 · 实伤引雷','高弧 · 分化'],
    ['御剑诀 · 原术','琴剑 · 合拍分发','血剑 · 实伤回生'],
]


def cuts(directory, mix, out):
    names=FORMS[mix-1]
    frames=97
    rows=json.loads((directory/'proof.json').read_text())
    assert len(rows)==len(names)
    filters=[]
    for i,(row,title) in enumerate(zip(rows,names)):
        assert row['shot']==i and row['level']==2 and row['ended'] and row['weight']>0
        assert row['frameNo']-row['start']==frames and row['start']==i*frames
        raw=json.loads((directory/Path(row.pop('video')).name/'record.json').read_text())
        assert not raw['error']
        events=[e for e in raw['events'] if e['Ability']==row['skill']]
        row['released']=sum('Released' in e['Marker'] for e in events)
        row['hits']=sum('Damage' in e['Marker'] for e in events)
        row['title']=title
        assert row['released']>=row['parts']
        filters.append(caption(title,30,30,30,box=True)+f":enable='between(n,{i*frames},{(i+1)*frames-1})'")
    if mix==2:
        assert [x['aid'] for x in rows]==[None,1,5] and rows[2]['gain']>0
    key='affixes' if mix==1 else 'support'
    (out/f'{key}.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2))
    raw=out/f'{key}-full.mp4'
    encode(['-threads','3','-framerate','20','-i',str(directory/'%05d.png'),
            '-vf',','.join(filters),'-frames:v',str(frames*len(rows))],raw)
    first=f"[0:v]split={len(rows)+1}"+''.join(f'[a{i}]' for i in range(len(rows)))+'[normal]'
    stages=[first]
    for i,row in enumerate(rows):
        stages.append(f'[a{i}]trim=start_frame={i*frames}:end_frame={(i+1)*frames},setpts=2*(PTS-STARTPTS),'
                      f'crop=1280:554:0:84,scale=640:278:flags=lanczos,pad=640:360:0:41:0x10242b[v{i}]')
    stack=''.join(f'[v{i}]' for i in range(len(rows)))+f'xstack=inputs={len(rows)}:layout='
    stack+='|'.join(f'{i%3*640}_{i//3*360}' for i in range(len(rows)))
    topic='一诀六变' if mix==1 else '同修借力'
    if mix==1:
        assert rows[2]['parts']==1 and rows[4]['released']>24 and rows[5]['released']>1
    stack+=',pad=1920:1080:0:(oh-ih)/2:0x10242b,'+caption('金丹    /    '+topic,66,63,41,'f4d38b')
    stack+=','+caption('同机位    ·    半速对照    /    随后逐招原速',1120,72,29,'c3ded8')
    for i,row in enumerate(rows):
        x=28+(i%3)*640
        if mix==1:
            stack+=','+caption(row['title'],x,190+360*(i//3),23,box=True)
        else:
            stack+=','+caption(row['title'],x,263,36,'f1dbab')
            detail=['借手中剑起七锋，次第攻入。','两路共付灵力，沿不同角度分拍出剑。','付第二份灵力，实伤后收回血气。'][i]
            stack+=','+caption(detail,x,791,26,'c3ded8')
        note=f"起阵 {row['parts']}    离手 {row['released']}    实伤 {row['hits']} 次"
        if mix==2:
            note=f"灵力 −{int(row['cost'])}    离手 {row['released']}    生命 +{row['gain']}"
        stack+=','+caption(note,x,(506 if i<3 else 866) if mix==1 else 870,23 if mix==1 else 28,box=True)
    if mix==1:
        stack+=','+caption('离手含分化与后招。剑雨命中后引雷一次。',66,974,28,'c3ded8')
    stages.append(stack+',fps=20,setsar=1[grid]')
    stages.append('[normal]scale=1920:1080:flags=lanczos,setsar=1[detail]')
    stages.append('[grid][detail]concat=n=2:v=1:a=0')
    encode(['-threads','3','-i',str(raw),'-filter_complex',';'.join(stages)],out/f'{key}.mp4')


def encounter(directory,out):
    duel=json.loads((directory/'duel.json').read_text())
    assert duel['fallen'] and len(duel['actions'])>1
    assert {duel['left'],duel['right']}=={e['actor'] for e in duel['actions']}
    assert any(x['Definition']=='v4.blood_river' for x in duel['actions'])
    assert any(x['Definition']=='v4.flying_blade' for x in duel['actions'])
    del duel['dir'],duel['video']
    encode(['-framerate','20','-threads','3','-i',str(directory/'%05d.png'),
            '-frames:v',str(duel['frameNo'])],out/'duel.mp4')
    (out/'duel.json').write_text(json.dumps(duel,ensure_ascii=False,indent=2))


if __name__ == '__main__':
    root=Path(sys.argv[1])
    root.mkdir(exist_ok=True,parents=True)
    if sys.argv[2:3] == ['--extra']:
        from verify import dev, script
        for i, key in enumerate(['sky_arts','sky_arts','sky_duel']):
            code=script(key).replace('movie=false;int mix=0', f'movie=true;int mix={i+1}')
            source=(root/f'take{i}.script').resolve()
            source.write_text(code,encoding='utf8')
            result=dev("default","run",source,"--timeout","400")["result"]["Result"]
            if result.get('error'):
                raise RuntimeError(result['error'])
            if i<2:
                cuts(Path(result['dir']),i+1,root)
            else:
                encounter(Path(result['dir']),root)
    elif sys.argv[2:3] == ['--record']:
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
