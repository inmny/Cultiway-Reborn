"""三个朝向各一轨。灵力屏障使用同场次另录的远机位。合片保留请求、作用和收势。"""
import json
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

from sky_film import caption, encode

TITLES = ['滴血重生','种念','龙吟术','火蛇','冰屏','水帘','赤焰墙','回风障','灵力屏障']
DIRECTIONS = ['正东','东北','南偏西']
BG = '0x101d21'


def casts(folder):
    for row in json.loads((folder/'proof.json').read_text()):
        log = json.loads((folder/Path(row.pop('tape')).name/'record.json').read_text())
        assert not log['error'] and row['ended']
        n = row['n']
        assert row['released'] == int(n >= 2)
        assert row['hits'] == int(n in (2,3))
        row['events'] = [[round(e['Time'] - log['startWorld'], 3), e['Marker']] for e in log['events']
                         if n < 2 or any(t in e['Marker'] for t in ('Released','Damage','Expired','Blocked','StatusApplied'))]
        assert row['events'] and (n >= 2 or row['events'][0][1] == TITLES[n])
        yield row


def track(near, far, out, tag):
    rows = list(casts(near))
    assert len(rows) == 27
    for item in casts(far):
        assert item['n'] == 8
        rows[item['shot']] = item
    for d, direction in enumerate(DIRECTIONS):
        notes = []
        cursor = 0
        with TemporaryDirectory(dir=out) as tmp:
            for n, row in enumerate(rows[d*9:(d+1)*9]):
                assert row['n'] == n and row['shot'] == d*9 + n
                row['begin'] = cursor
                for k in range(row['start'],row['frameNo']):
                    f = (far if n == 8 else near)/f'{k:05}.png'
                    assert f.is_file()
                    (Path(tmp)/f'{cursor:05}.png').symlink_to(f.resolve())
                    cursor += 1
                row['end'] = cursor
                notes.append(caption(TITLES[n] + ('   ·   反馈试演' if n<2 else '   ·   实机施法'),
                                     24,14,26,'f2dbad')+f":enable='between(n,{row['begin']},{cursor-1})'")
            vf = [f'pad=1280:776:0:56:{BG}',caption(('旧稿' if tag=='old' else '新版')+'    /    '+direction,1022,14,26,'b0dfce'),*notes]
            encode(['-framerate','20','-threads','2','-i',tmp+'/%05d.png','-vf',','.join(vf)],out/f'{tag}{d}.mp4')
    return rows


def film(old, oldgate, new, newgate, out):
    out.mkdir(parents=True,exist_ok=True)
    before = track(old,oldgate,out,'old')
    after = track(new,newgate,out,'new')
    for a,b in zip(before,after):
        for key in ('n','shot','dx','dy','tier','skill','cost','released','hits','begin','end'):
            assert a[key] == b[key], (a['skill'],key,a[key],b[key])
    (out/'events.json').write_text(json.dumps(dict(old=before,new=after),ensure_ascii=False,indent=2))
    args, cuts = [], []
    for n in range(6):
        args += ['-threads','2','-i',str(out/f"{'old' if n<3 else 'new'}{n%3}.mp4")]
        cuts.append(f'[{n}:v]scale=640:388[v{n}]')
    cuts.append('[v0][v1][v2][v3][v4][v5]xstack=inputs=6:layout=0_0|640_0|1280_0|0_388|640_388|1280_388')
    encode(args+['-filter_complex',';'.join(cuts)],out/'compare.mp4')


def study(folder, out):
    """近机位只看起势与第一段声浪，四分之一速重复实机帧。"""
    rows=list(casts(folder))
    assert [r['shot'] for r in rows] == [2,11,20]
    args, cuts = [], []
    for d,r in enumerate(rows):
        args += ['-threads','2','-framerate','5','-start_number',str(r['start']),'-i',str(folder/'%05d.png')]
        cuts.append(f'[{d}:v]trim=end_frame=30,crop=720:720:280:0,scale=640:640,pad=640:700:0:60:{BG},'+
                    caption(DIRECTIONS[d],24,14,26,'b5dfcc')+f'[v{d}]')
    cuts.append(f'[v0][v1][v2]hstack=inputs=3,pad=1920:766:0:0:{BG},'+
                caption('龙吟术    /    新版起势    /    四分之一速',25,718,24)+',fps=20')
    encode(args+['-filter_complex',';'.join(cuts)],out/'dragon.mp4')
    (out/'study.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2))


if __name__ == '__main__':
    if len(sys.argv) == 3:
        study(*map(Path, sys.argv[1:]))
    else:
        film(*map(Path, sys.argv[1:]))
