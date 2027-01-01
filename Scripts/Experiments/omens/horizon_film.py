"""把三向的同机位实录与交接实录拼接，先核对施法事件，再编码。"""
import json
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

from forms_film import BG, DIRECTIONS, caption, encode

NAMES = ['金乌照影','瘴翅蛾','折空','月蚀','破晓','寒煞','滚石','滚砾','飞岩','岩掌',
         '仙修 · 金乌照影','魂道 · 折空','蛊道 · 瘴翅蛾','雷掌 · 巨相']


def load(folder, direction):
    for r in json.loads((folder/'proof.json').read_text()):
        if r['direction'] != direction:
            continue
        n = r['n']
        tape = json.loads((folder/Path(r.pop('tape')).name/'record.json').read_text())
        assert not tape['error'] and r['ended'] and r['released'] == 1
        events = [(round(e['Time'] - tape['startWorld'],3), e['Marker'])
                  for e in tape['events'] if e['Ability'] == r['skill']
                  and any(m in e['Marker'] for m in ('Released','Damage','Actor','Arrived','Expired','Blocked','StatusApplied'))]
        assert any('Released' in text for _,text in events)
        if n == 7:
            assert any('Arrived' in text for _,text in events)
        else:
            assert r['hits'] > 0
        r['events'] = events
        yield r


def render(folders, tag, out):
    tracks = []
    for d, direction in enumerate(DIRECTIONS):
        path = folders[d]
        # 补录的后两组核实实际常驻流派，按站位拼入各自轨道。
        todo = [(r,path) for r in load(path,d) if r['n'] < 12]
        todo.extend((r,folders[3]) for r in load(folders[3],d))
        assert len(todo) == len(NAMES)
        assert [r['school'] for r,_ in todo[10:13]] == ['仙修','魂道','蛊道']
        notes = []
        cursor = 0
        with TemporaryDirectory(dir=out) as temp:
            for n,(r,source) in enumerate(todo):
                assert r['n'] == n
                r['begin'] = cursor
                for frame in range(r['start'],r['frameNo']):
                    image = source/f'{frame:05}.png'
                    assert image.is_file()
                    (Path(temp)/f'{cursor:05}.png').symlink_to(image.resolve())
                    cursor += 1
                r['end'] = cursor
                notes.append(caption(NAMES[n],24,14,26,'ffdc99')+
                             f":enable='between(n,{r['begin']},{cursor-1})'")
            vf=[f'pad=1280:776:0:56:{BG}',caption(('旧稿' if tag=='old' else '新版')+'    /    '+direction,
                1044,14,26,'b0dfce'),*notes]
            encode(['-framerate','20','-threads','3','-i',temp+'/%05d.png','-vf',','.join(vf)],out/f'{tag}{d}.mp4')
        tracks.extend(r for r,_ in todo)
    (out/f'{tag}.json').write_text(json.dumps(tracks,ensure_ascii=False,indent=2))


def compare(out):
    data = {tag:json.loads((out/f'{tag}.json').read_text()) for tag in ('old','new')}
    for i,(a,b) in enumerate(zip(data['old'],data['new'])):
        for key in ('n','tier','direction','dx','dy','skill','cost','hits','released','begin','end','school'):
            assert a[key] == b[key], (i,key,a[key],b[key])
        assert a['begin'] == data['old'][a['n']]['begin']
    (out/'events.json').write_text(json.dumps(data,ensure_ascii=False,indent=2))
    args,cuts=[],[]
    for n in range(6):
        args += ['-threads','2','-i',str(out/f"{'old' if n<3 else 'new'}{n%3}.mp4")]
        cuts.append(f'[{n}:v]scale=640:388[v{n}]')
    cuts.append('[v0][v1][v2][v3][v4][v5]xstack=inputs=6:layout=0_0|640_0|1280_0|0_388|640_388|1280_388')
    encode(args+['-filter_complex',';'.join(cuts)],out/'compare.mp4')


def wave(folder, out):
    """三向雷掌全景，取真实触点到余劲退出，保留起手。"""
    args, cuts, proof = [], [], []
    for d,direction in enumerate(DIRECTIONS):
        row, = load(folder, d)
        proof.append(row)
        assert row['n'] == 13 and row['frameNo'] - row['start'] == 66
        args += ['-threads','2','-framerate','10','-start_number',str(row['start']),'-i',str(folder/'%05d.png')]
        cuts.append(f'[{d}:v]trim=end_frame=66,crop=720:720:280:0,scale=640:640,pad=640:700:0:60:{BG},'+
                    caption(direction,24,14,26,'b5dfcc')+f'[v{d}]')
    cuts.append(f'[v0][v1][v2]hstack=inputs=3,pad=1920:766:0:0:{BG},'+
                caption('雷掌    /    余劲全景    /    半速',25,718,24)+',fps=20')
    encode(args+['-filter_complex',';'.join(cuts)], out/'wave.mp4')
    (out/'wave.json').write_text(json.dumps(proof,ensure_ascii=False,indent=2))


if __name__ == '__main__':
    destination = Path(sys.argv[2])
    destination.mkdir(exist_ok=True,parents=True)
    if sys.argv[1]=='wave':
        wave(Path(sys.argv[3]),destination)
    elif sys.argv[1]=='compare':
        compare(destination)
    else:
        render(list(map(Path,sys.argv[3:])),sys.argv[1],destination)
