"""同机位实机录像。以出手请求同步，保留分批离手、伤害、后招与退场。"""
import json
import sys
from pathlib import Path

from sky_film import caption, encode

DIRECTIONS = ('正东', '东北', '西南')
FORMS = ('抱山印', '五岳镇天')
BACKGROUND = '0x101e20'


def read_casts(folder):
    rows = json.loads((folder / 'proof.json').read_text())
    assert len(rows) == 6
    for i, row in enumerate(rows):
        assert row['shot'] == i and row['ended']
        assert row['parts'] == row['hits'] == (5 if i % 2 else 1)
        assert row['frameNo'] - row['start'] == (113 if i % 2 else 61)
        assert row['start'] == (rows[i - 1]['frameNo'] if i else 0)
        assert bool(i % 2) == any('mud_pool' in x for x in row['follow'])
        tape = folder / Path(row.pop('tape')).name / 'record.json'
        log = json.loads(tape.read_text())
        assert not log['error']
        row['events'] = [[round(e['Time'] - log['startWorld'], 3), e['Marker']]
                         for e in log['events'] if e['Ability'] == row['skill']
                         and any(word in e['Marker'] for word in ('Released', 'Damage', '接续受理', 'Blocked'))]
    return rows


def source(folder, start=0, speed=20):
    return ['-threads','2','-framerate',str(speed),'-start_number',str(start),'-i',str(folder / '%05d.png')]


def legend(rows, x, y, size):
    notes = []
    for i, row in enumerate(rows):
        name = f'{FORMS[i%2]}    /    {DIRECTIONS[i//2]}'
        notes.append(caption(name,x,y,size,'f2d395') +
                     f":enable='between(n,{row['start']},{row['frameNo']-1})'")
    return ','.join(notes)


def film(before, after, wide, out):
    out.mkdir(parents=True, exist_ok=True)
    old, new = read_casts(before), read_casts(after)
    overview = read_casts(wide)
    for a,b,c in zip(old,new,overview):
        for key in ('tier','dx','dy','skill','parts','cost','start','frameNo','hits','follow'):
            assert a[key] == b[key] == c[key], (key, a[key], b[key])
    (out/'events.json').write_text(json.dumps(dict(before=old,after=new,wide=overview),ensure_ascii=False,indent=2))
    pad = f'pad=iw:ih+64:0:64:{BACKGROUND},'
    encode(source(after)+['-vf',pad+legend(new,30,15,30)+','+
            caption('化神境    ·    实机原速',997,21,22,'abbdad')], out/'full.mp4')
    encode(source(wide)+['-vf',pad+legend(new,30,15,30)+','+
            caption('全阵    ·    实机原速',1010,21,22,'abbdad')], out/'wide.mp4')
    cuts = '[0:v]scale=960:540[left];[1:v]scale=960:540[right];[left][right]hstack,' + pad
    cuts += ','.join([caption('旧稿',38,16,28,'c8c2b2'),caption('新版',998,16,28,'b6e1ce'),
                      legend(new,1600,15,30)])
    encode(source(before)+source(after)+['-filter_complex',cuts],out/'versions.mp4')
    # 取每段同一起点的前三秒，四分之一速保留原帧，无插帧。余势在完整片中。
    args, cells = [], []
    for i, row in enumerate(new):
        args += source(wide, row['start'], 5)
        label = f'{FORMS[i%2]}    ·    {DIRECTIONS[i//2]}'
        cells.append(f'[{i}:v]trim=end_frame=60,scale=640:360,pad=640:406:0:46:{BACKGROUND},' +
                     caption(label,20,10,22,'b9decb' if i%2==0 else 'f3d297')+f'[v{i}]')
    cells.append('[v0][v2][v4][v1][v3][v5]xstack=inputs=6:layout=0_0|640_0|1280_0|0_406|640_406|1280_406,'+
                 f'pad=1920:870:0:0:{BACKGROUND},'+caption('四分之一速    /    同时起势    /    每段前三秒',30,828,23,'ddd7bf')+',fps=20')
    encode(args+['-filter_complex',';'.join(cells),'-frames:v','240'],out/'directions.mp4')


if __name__ == '__main__':
    film(*map(Path, sys.argv[1:]))
