"""从 verify_skill_art 的正式演武帧中提取独立画稿。用法：python3 bake_skill_art.py 采样目录。"""
import json
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageFilter, ImageStat


def pose(frame, tick):
    # 深色投影和孤立火星不应撑大主体包围盒，裁切后保留边缘的暗部。
    r, g, b, alpha = frame.split()
    light = ImageChops.lighter(ImageChops.lighter(r, g), b)
    mask = ImageChops.multiply(light, alpha).point(lambda n: 255 if n > 47 else 0)
    box = mask.getbbox()
    if not box:
        return None
    cropped = mask.crop(box)
    dense = cropped.filter(ImageFilter.BoxBlur(4)).point(lambda n: 255 if n > 40 else 0).getbbox()
    if dense:
        x, y, a, b = dense
        box = (x+box[0], y+box[1], a+box[0], b+box[1])
    x, y, a, b = box
    if min(a-x, b-y) < 2:
        return None
    weight = ImageStat.Stat(mask.crop(box)).sum[0]/255
    # 优先选完整、轮廓清晰的动作中段，避免截边或收尾的爆点。
    score = weight ** .6 * (weight/((a-x)*(b-y))) ** .25
    score /= 1 + abs(tick-7)*.035
    if min(x, y, frame.width-a, frame.height-b) < 2:
        score *= .4
    frame.putalpha(ImageChops.multiply(alpha, light.point(lambda n: min(255, n*6))))
    return score, frame.crop((x-3, y-3, a+3, b+3))


def select(root, row):
    source = Image.open(root / row['key'] / 'layers.png').convert('RGBA')
    w, h = source.width//6, source.height//4
    candidates = []
    for i, tick in enumerate(row['frames']):
        x, y = i%6*w, i//6*h
        frame = source.crop((x, y, x+w, y+h))
        front = source.crop((x, y+2*h, x+w, y+3*h))
        flying = row['extent'] == 'Body'
        if flying and front.getbbox() and pose(front.copy(), tick):
            frame = front
        else:
            frame.alpha_composite(front)
        sample = pose(frame, tick)
        if sample:
            score, cut = sample
            if flying:
                score /= 1 + .16*(tick-8)**2
            candidates.append((score, cut))
    if candidates:
        return max(candidates, key=lambda a: a[0])[1]


def bake(root, dest):
    rows = json.loads((root/'data.json').read_text())
    sheet = Image.new('RGBA', (1024, 64*((len(rows)+15)//16)))
    keys = []
    for row in rows:
        frame = select(root, row)
        if frame is None:
            print('无独立画层', row['key'])
            continue
        width, height = frame.size
        scale = 64/max(width, height)
        frame = frame.resize((max(1, round(width*scale)), max(1, round(height*scale))),
                             Image.Resampling.LANCZOS if scale < 1 else Image.Resampling.NEAREST)
        i = len(keys)
        sheet.paste(frame, (i%16*64+(64-frame.width)//2, i//16*64+(64-frame.height)//2))
        keys.append(row['key'])
    assert len(set(keys)) == len(keys)
    dest.mkdir(parents=True, exist_ok=True)
    sheet.save(dest/'poses.png')
    (dest/'keys.txt').write_text('\n'.join(keys)+'\n')
    print(len(keys), '/', len(rows))


if __name__ == '__main__':
    bake(Path(sys.argv[1]), Path('Content/SkillArt'))
