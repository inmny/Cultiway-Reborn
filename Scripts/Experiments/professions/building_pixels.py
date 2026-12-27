"""原生建筑像素格。每个字母占一像素，句点保留下层，a～d 随王国换色。"""
from pathlib import Path

from PIL import Image, ImageColor

ROOT = Path(__file__).resolve().parents[3] / "GameResources"
CITIES = ROOT / "buildings/civ_general"

# 屋瓦 a～d 是王国换色位。深檐和水晶使用固定色，防止暗色旗帜吞掉结构。
INK = {}
for keys, shades in [
    ("#K", "241c2a 38293a"),
    ("ABCD", "522e28 884531 b96838 e39a50"),
    ("ijhkL", "62402e 915e3b b7814c d6a365 f1cf86"),
    ("12345", "3c3b49 656067 93877e bdb3a0 efe2c5"),
    ("gGYI", "9d5421 ed9726 ffda64 fff4bb"),
    ("xXtslp", "43374b 695566 9c7f77 cca887 edd197 fff1c5"),
    ("rRTV", "7c3030 b74527 e76c39 f7a358"),
    ("Uuvw", "182241 2c4071 3866af 69aeec"),
    ("abcd", "580058 a700a7 de00de ff00ff"),
    ("nmefF", "223530 395c32 668726 9ec92e d5e758"),
    ("oOqQW", "12435a 107486 0dbec9 40f4e0 d6ffff"),
]:
    INK.update(zip(keys, (ImageColor.getrgb("#" + v) for v in shades.split()), strict=True))


class Art:
    def __init__(self, w, h):
        self.image = Image.new("RGBA", (w, h))

    def put(self, left, top, rows, *, mirror=False, opacity=255):
        lines = rows.strip().split()
        width = max(map(len, lines))
        for j, row in enumerate(lines):
            for i, ch in enumerate(row):
                if ch == ".":
                    continue
                x = left + (width - 1 - i if mirror else i)
                y = top + j
                assert 0 <= x < self.image.width and 0 <= y < self.image.height, (x, y, row)
                self.image.putpixel((x, y), (*INK[ch], opacity))

    def save(self, path):
        path.parent.mkdir(parents=True, exist_ok=True)
        self.image.save(path)
