"""从 verify_skill_art 导出的正式动作层重建画稿。运行时不读取采样目录。"""
import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageFilter, ImageStat

SIZE = 96
COLUMNS = 16


def held_frame(canvas, weapon, stamp):
    """与 JournalInspection.Arena 共用实测的手腕、刃尖、贴图转角。"""
    x, y = stamp['hand']
    u, v = stamp['tip']
    length = math.hypot(u-x, v-y)
    scale = max(16, length*1.4)/max(weapon.size)
    blade = weapon.resize(tuple(max(1, round(d*scale)) for d in weapon.size), Image.Resampling.NEAREST)
    blade = blade.rotate(math.degrees(math.atan2(y-v, u-x))+stamp['rotation'], expand=True)
    left = round(x+(u-x)*.42-blade.width/2)
    top = round(y+(v-y)*.42-blade.height/2)
    canvas.alpha_composite(blade, (left, top))
    return length


def pose(frame, stamp, flying, reach):
    """在原始像素中找主干。稀疏分支可以细，不能因面积小就把它们删掉。"""
    r, g, b, alpha = frame.split()
    light = ImageChops.lighter(ImageChops.lighter(r, g), b)
    visible = ImageChops.multiply(light, alpha)
    mask = visible.point(lambda n: 255 if n > 32 else 0)
    box = mask.getbbox()
    if not box:
        return None
    area = mask.crop(box)
    dense = area.filter(ImageFilter.BoxBlur(2)).point(lambda n: 255 if n > 21 else 0).getbbox()
    if dense and not reach:
        x, y, a, b = dense
        box = (x+box[0], y+box[1], a+box[0], b+box[1])
    x, y, a, b = box
    if min(a-x, b-y) < 2:
        return None
    weight = mask.crop(box).histogram()[255]
    energy = ImageStat.Stat(visible.crop(box))
    contrast = 1+energy.stddev[0]/40
    peak = 1+energy.extrema[0][1]/110
    score = weight**.41 * contrast * peak
    events = set(stamp['events'].split(', '))
    hit = events.intersection({'Damage', 'Ground', 'Blocked', 'Actor', 'Healed', 'StatusApplied'})
    if flying:
        # 飞行期先看完整轮廓，命中爆点留给作用层。
        if hit:
            score *= .15
        score /= 1+abs(stamp['time']-.42)*1.8
    elif hit or 'Released' in events:
        score *= 1.45
    if reach:
        score *= 1+min(2, reach/28)
    if min(x, y, frame.width-a, frame.height-b) < 2:
        score *= .48
    # 去除离开主体的黑影，保留暗色武器的原始描线。
    if not reach:
        frame.putalpha(ImageChops.multiply(alpha, light.point(lambda n: min(255, n*9))))
    return score, frame.crop((x-2, y-2, a+2, b+2))


def select(root, row):
    folder = root / row['key']
    source = Image.open(folder / 'layers.png').convert('RGBA')
    weapon = Image.open(folder/'held.png').convert('RGBA') if (folder/'held.png').exists() else None
    w, h = source.width//6, source.height//8
    candidates = []
    flying = row['extent'] == 'Body' and row['gesture'] not in {'Thunder', 'Pillar', 'Drift'}
    reach_limit = max((math.dist(t['hand'],t['tip']) for t in row['frames'] if t['hand']), default=0)
    ended = False
    for i, stamp in enumerate(row['frames']):
        if set(stamp['events'].split(', ')).intersection({'Damage','Actor','Ground','Expired','Intercepted'}):
            ended = True
        x, y = i%6*w, i//6*h
        back = source.crop((x, y, x+w, y+h))
        front = source.crop((x, y+4*h, x+w, y+5*h))
        reach = held_frame(back, weapon, stamp) if weapon else 0
        merged = Image.alpha_composite(back, front)
        if weapon and reach_limit > 8:
            # 镜头跟随手与刃尖的中点。远处扬尘不能把近身的持物挤成细点。
            (hx, hy), (tx, ty) = stamp['hand'], stamp['tip']
            cx, cy = (hx+tx)/2, (hy+ty)/2
            side = max(24, reach*1.04)
            merged = merged.crop((round(cx-side),round(cy-side),round(cx+side),round(cy+side)))
        for frame, bias in [(merged, 1), (front, 1.7 if flying else .92)]:
            if reach and frame is front:
                continue
            sample = pose(frame, stamp, flying, reach)
            if sample:
                score, cut = sample
                if ended and flying:
                    score *= .04
                if row['gesture'] == 'Thunder':
                    # 高空落击必须同时看得到上方与地面，避免只剩预警云或接地点。
                    score *= max(.1, cut.height/max(1, cut.width))**1.55
                    if 'Released' in stamp['events'] or 'Damage' in stamp['events']:
                        score *= 3
                    if frame is front:
                        score *= .12
                if weapon:
                    if reach_limit > 8:
                        score *= (.1 + reach/reach_limit)**2
                    if 'Damage' in stamp['events'] or 'Blocked' in stamp['events']:
                        score *= 2
                candidates.append((score*bias, cut, stamp, frame is front))
    return max(candidates, key=lambda item: item[0])


def refine(frame):
    """保留源色。小型原画用整数邻点扩展，色阶不足时按照边缘距离给现有色块分明暗面。"""
    scale = SIZE/max(frame.size)
    # 面积占比很低的线状物在缩小前扩展半径一像素，避免折线断成碎点。
    if scale < .96 and frame.getchannel('A').point(lambda n: 255 if n >= 120 else 0).histogram()[255] < frame.width*frame.height*.12:
        frame = frame.filter(ImageFilter.MaxFilter(3))
    art = frame.resize(tuple(max(1, round(d*scale)) for d in frame.size),
                       Image.Resampling.LANCZOS if scale < 1 else Image.Resampling.NEAREST)
    alpha = art.getchannel('A')
    core = alpha.point(lambda a: 255 if a >= 75 else 0)
    luma = art.convert('L')
    low = sum(1 for n in luma.histogram(core) if n) < 20
    shade = core.filter(ImageFilter.BoxBlur(4 if low else 2)).load()
    pixels = art.load()
    for y in range(art.height):
        for x in range(art.width):
            r, g, b, a = pixels[x, y]
            if a < 28:
                pixels[x, y] = (0, 0, 0, 0)
                continue
            top = shade[max(0,x-2), max(0,y-3)]
            bottom = shade[min(art.width-1,x+2), min(art.height-1,y+3)]
            diff = (bottom-top)/255
            if low:
                # 像素级原色较少时压成有限阶明暗面，保留原明暗分区。
                diff = round(diff*4)/4
            gain = 1.05+diff*(.87 if low else .18)
            glint = max(0,diff)*(105 if low else 20)
            rgb = tuple(max(0,min(255,round(c*gain+glint))) for c in (r,g,b))
            pixels[x, y] = (*rgb, min(255,round(a*1.35)))
    return art


def bake(root, dest):
    rows = json.loads((root/'data.json').read_text())
    sheet = Image.new('RGBA', (SIZE*COLUMNS, SIZE*((len(rows)+COLUMNS-1)//COLUMNS)))
    keys, trace = [], []
    for i,row in enumerate(rows):
        score, frame, stamp, front = select(root,row)
        art = refine(frame)
        sheet.paste(art, (i%COLUMNS*SIZE+(SIZE-art.width)//2, i//COLUMNS*SIZE+(SIZE-art.height)//2))
        keys.append(row['key'])
        trace.append(dict(key=row['key'], score=score, front=front, span=frame.size, **stamp))
    assert len(set(keys)) == len(rows)
    dest.mkdir(parents=True, exist_ok=True)
    sheet.save(dest/'poses.png')
    (dest/'keys.txt').write_text('\n'.join(keys)+'\n')
    (root/'selected.json').write_text(json.dumps(trace,ensure_ascii=False))
    print(len(keys), '/', len(rows))


if __name__ == '__main__':
    bake(Path(sys.argv[1]), Path('Content/SkillArt'))
