"""十四卷实机同机位。五条单境原片保留各术收势，合片按最迟结束的一列切换。"""
from pathlib import Path
import subprocess
import json
import sys

from sky_film import caption, encode
from verify import dev, script

LINES=['金行','木行','水行','火行','土行','雷道','风道','冰道','毒道','阴道','阳道','空间','时间','混沌']
FIRST=['凝锋剑气','荆种缚心','游鳞水箭','火球','抱山印','噤声雷篆','无相罡风','冰棱','瘴翅蛾','月蚀','金乌照影','折空','流沙缓刻','归元']
NAMES=['庚金剑雨','万木成林','倒悬天河','焚天火海','五岳镇天','九霄雷狱','接天龙卷','千里冰国','万毒瘴海','太阴幽界','大日横空','虚空回廊','岁月长河','混沌初开']
LEVELS=['炼气','筑基','金丹','元婴','化神']
FOLLOW=['悬剑','荆棘成林','旋渊水牢','炎柱','泥沼','雷脉','卷云罡','霜滩','养瘴','寒煞','破晓','封界','溯回','湮灭']
VARIANTS=['原术','绕身侧袭','天降渐长','高弧分化','贯穿归阵','衔尾接雷脉']
ROLES=['一锋初成','变式离手','列阵','实伤接续','道统终式']


def take(out, key):
    v=key=='v'
    start=7 if key.endswith('b') else 0
    stop=6 if v else start+7
    head=f'int tier={2 if v else key[0]},beginAt={start},stopAt={stop};bool record=true,variants={str(v).lower()};'
    text=script('dao_show').replace('int tier=4,beginAt=0,stopAt=14;bool record=false,variants=false;',head)
    return run(out,key,text)


def run(out,key,text):
    source=(out/f'{key}.script').resolve()
    source.write_text(text,encoding='utf8')
    result=dev('default','run',source,'--timeout','420')['result']['Result']
    if 'error' in result:
        raise RuntimeError(result['error'])
    return Path(result['dir'])


def rows(directory):
    result=json.loads((directory/'proof.json').read_text())
    for row in result:
        if 'timeline' in row:
            row['marks']=row.pop('timeline')
            row['length']=row['frameNo']-row['start']
            assert row['ended'] and row['released']>0 and row['cost']>0 and row['length']>=60,row
            continue
        log=json.loads((directory/Path(row.pop('tape')).name/'record.json').read_text())
        assert not log['error'] and row['ended'] and row['released']>0 and row['cost']>0,row
        events=[e for e in log['events'] if e['Ability']==row['skill']]
        row['marks']=[dict(t=round(e['Time']-log['startWorld'],3),action=e['Marker']) for e in events
                      if any(h in e['Marker'] for h in ('Released','Damage','接续','StatusApplied','Split','Blocked','Pulled','Arrived'))]
        row['length']=row['frameNo']-row['start']
        assert row['length']>=60 and row['length']<=240,row
    return result


def store(path, data):
    path.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf8')


def segment(out, key, directory):
    data=rows(directory)
    assert len(data)==(6 if key=='v' else 7)
    filters=[]
    for r in data:
        n=r['shot']
        if key=='v':
            title='雷篆   ·   '+VARIANTS[n]
        else:
            title=LEVELS[r['tier']]+'    /    '+LINES[n]+'   ·   '+(NAMES[n] if r['tier']==4 else FIRST[n])
        filters.append(caption(title,25,23,28,box=True)+f":enable='between(n,{r['start']},{r['frameNo']-1})'")
    encode(['-threads','3','-framerate','20','-i',str(directory/'%05d.png'),
            '-vf',','.join(filters),'-frames:v',str(data[-1]['frameNo'])],out/f'take{key}.mp4')
    store(out/f'take{key}.json',data)


def load(out, key):
    return json.loads((out/(key+'.json')).read_text())


def levels(out):
    films=[]
    for tier in range(5):
        a,b=[f'take{tier}{x}' for x in 'ab']
        top=load(out,a)
        bottom=load(out,b)
        for r in bottom:
            r['start']+=top[-1]['frameNo']
            r['frameNo']+=top[-1]['frameNo']
        films.append(top+bottom)
        assert [r['shot'] for r in top+bottom]==list(range(14))
        encode(['-threads','2','-i',str(out/(a+'.mp4')),'-threads','2','-i',str(out/(b+'.mp4')),
                '-filter_complex','[0:v][1:v]concat=n=2:v=1:a=0'],out/f'level{tier}.mp4')
    store(out/'levels.json',films)
    return films


def simultaneous(out, films):
    # 五路各以第一次出手为零，较短的一列只在全部收势后定格。
    timeline=[max(row[i]['length'] for row in films) for i in range(14)]
    times=[sum(timeline[:i]) for i in range(15)]
    args=[]
    ops=[f'color=c=0x112326:s=640x360:r=20:d={times[-1]/20}[card]']
    notes=['drawbox=x=33:y=42:w=3:h=274:color=0xd0ae71:t=fill',caption('诸 天 万 法    /    天 地 十 四 卷',62,42,21,'dbbb84')]
    for i in range(14):
        for text in [caption(NAMES[i],60,100,54),caption(f'{i+1:02}  {LINES[i]}',439,126,23,'d6b379'),
                     caption(FIRST[i]+'   ·   实伤接'+FOLLOW[i],62,204,25,'cfe2d9'),
                     caption('化神    '+str(films[4][i]['parts'])+' 道起势    /    '+str(films[4][i]['released'])+' 次离手',62,272,22,'a6c8bc')]:
            notes.append(text+f":enable='between(n,{times[i]},{times[i+1]-1})'")
    ops.append('[card]'+','.join(notes)+'[title]')
    for j,rows_ in enumerate(films):
        args+=['-threads','2','-i',str(out/f'level{j}.mp4')]
        ops.append(f'[{j}:v]scale=640:360:flags=lanczos,split=14'+''.join(f'[p{j}_{i}]' for i in range(14)))
        for i,row in enumerate(rows_):
            extra=timeline[i]-row['length']
            f=f"[p{j}_{i}]trim=start_frame={row['start']}:end_frame={row['frameNo']},setpts=PTS-STARTPTS"
            if extra:
                f+=f',tpad=stop_mode=clone:stop={extra},'+caption('已收势',525,303,21,box=True)+f":enable='gte(n,{row['length']})'"
            ops.append(f+'[d{j}_{i}]')
        ops.append(''.join(f'[d{j}_{i}]' for i in range(14))+f'concat=n=14:v=1:a=0[q{j}]')
    ops.append('[title][q0][q1][q2][q3][q4]xstack=inputs=6:layout=0_0|640_0|1280_0|0_360|640_360|1280_360:shortest=1')
    encode(args+['-filter_complex',';'.join(ops)],out/'five.mp4')
    store(out/'chapters.json',[t/20 for t in times])


def variety(out):
    data=load(out,'takev')
    length=max(r['length'] for r in data)
    ops=['[0:v]split=7[full]'+''.join(f'[i{i}]' for i in range(6))]
    for i,row in enumerate(data):
        ops.append(f"[i{i}]trim=start_frame={row['start']}:end_frame={row['frameNo']},setpts=PTS-STARTPTS,"
                   f"tpad=stop_mode=clone:stop={length-row['length']},setpts=2*PTS,fps=20,"
                   f"crop=1280:554:0:84,scale=640:278:flags=lanczos,pad=640:360:0:41:0x112326[s{i}]")
    stack=''.join(f'[s{i}]'for i in range(6))+'xstack=inputs=6:layout=0_0|640_0|1280_0|0_360|640_360|1280_360'
    stack+=',pad=1920:1080:0:180:0x112326,'+caption('金丹    /    一篆六变',36,56,44,'f4d38b')
    stack+=','+caption('半速对照     ·     随后逐招原速',1350,70,28,'c3ded8')
    for i,row in enumerate(data):
        stack+=','+caption(VARIANTS[i],25+640*(i%3),186+360*(i//3),24,'f4d38b')
        stack+=','+caption(f"起阵 {row['parts']}     离手 {row['released']}     实伤 {row['hits']} 次",
                          25+640*(i%3),504+360*(i//3),22)
    stack+=','+caption('同一门噤声雷篆   /   计入分化与后招实际离手次数',36,969,28,'c3ded8')
    ops+=[stack+',setsar=1[grid]','[full]scale=1920:1080:flags=lanczos,setsar=1[detail]','[grid][detail]concat=n=2:v=1:a=0']
    encode(['-threads','3','-i',str(out/'takev.mp4'),'-filter_complex',';'.join(ops)],out/'affixes.mp4')


def duel(out,folder):
    d=load(folder,'duel')
    assert d['fallen'] and {d['left'],d['right']}=={x['actor'] for x in d['actions']}
    d.pop('dir',None);d.pop('video',None)
    encode(['-threads','3','-framerate',str(d.get('fps',20)),'-i',str(folder/'%05d.png'),'-frames:v',str(d['frameNo'])],out/'duel.mp4')
    store(out/'duel.json',d)


if __name__=='__main__':
    out=Path(sys.argv[1])
    out.mkdir(exist_ok=True,parents=True)
    for key in sys.argv[2:]:
        if key=='join':
            simultaneous(out,levels(out))
            variety(out)
        elif key=='duel':
            duel(out,run(out,key,script('dao_duel')))
        else:
            segment(out,key,take(out,key))
