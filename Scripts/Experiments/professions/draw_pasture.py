"""逐像素绘制马厩、草场和木围栏。每格四像素，正门对齐建筑的原点。"""
from pathlib import Path
from PIL import Image, ImageDraw

output = Path(__file__).resolve().parents[3] / "GameResources/buildings/civ_general/Cultiway.Pasture"
output.mkdir(parents=True, exist_ok=True)

# 正面朝下，光线来自左上。换色使用原版城市的四档色标。
ink, shade, bark, timber, sun, tip = "#392831", "#593737", "#82503a", "#ab7142", "#d79a56", "#f9d27d"
tile = ["#580058", "#a700a7", "#de00de", "#ff00ff"]
wall, cream, limestone = "#bf8155", "#ffe3a4", "#97918a"


def draw(ruin=False):
    image = Image.new("RGBA", (41, 40))
    pen = ImageDraw.Draw(image)
    box, line, dot, poly = pen.rectangle, pen.line, pen.point, pen.polygon

    floor = Image.new("RGBA", image.size)
    under = ImageDraw.Draw(floor)

    def rail(x, end, y):
        box((x, y+1, end, y+3), shade)
        line((x, y+1, end, y+1), sun)
        line((x, y+3, end, y+3), timber)
        line((x, y+4, end, y+4), (57, 47, 34, 120))
        for k in range(x, end, 5):
            post(k, y)

    def post(x, y):
        box((x, y, x+1, y+4), bark)
        line((x, y+1, x, y+3), sun)
        dot((x+1, y+4), shade)
        line((x, y, x+1, y), tip)

    # 道路向门内分叉。裸土之间露出实际草皮，保留季节变化。
    under.polygon([(17, 39), (18, 35), (16, 30), (11, 22), (11, 18), (17, 16),
                   (25, 18), (32, 22), (23, 26), (22, 35), (24, 39)], "#a68b4e")
    under.polygon([(18, 39), (19, 33), (15, 25), (12, 21), (12, 17), (24, 17),
                   (28, 22), (21, 26), (22, 39)], "#cca460")
    for x, y in [(5, 24), (9, 29), (23, 32), (28, 29), (31, 33), (34, 24),
                 (8, 33), (15, 29), (25, 24), (14, 21), (19, 37), (21, 28)]:
        under.line((x, y, x+1, y), "#ddb868")
        under.point((x, y+1), "#9d813e")
        under.point((x+3, y-1), "#f8d87c")
    for x, y in [(5, 35), (13, 33), (28, 33), (30, 25), (35, 32), (4, 26), (11, 24)]:
        under.line((x-1, y-1, x, y), "#537d34")
        under.line((x, y, x+1, y-2), "#acc449")
    # 厩房、门斗和槽沿各自投影，阴影留在地面层。
    under.polygon([(3, 16), (36, 15), (39, 21), (31, 22), (28, 20), (22, 20),
                   (19, 23), (11, 23), (6, 20)], (53, 36, 27, 113))
    under.rectangle((2, 20, 3, 36), (61, 46, 17, 93))
    under.rectangle((37, 20, 38, 36), (61, 46, 17, 85))
    if not ruin:
        ground = output.parents[2] / "cultiway/buildings/pasture"
        ground.mkdir(parents=True, exist_ok=True)
        floor.save(ground / "ground.png")
    box((2, 16, 39, 18), shade)
    for x in [0, 39]:
        box((x, 15, x+1, 37), bark)
        line((x, 16, x, 37), sun)
        for y in (14, 20, 26, 31):
            post(x, y)
    if ruin:
        for x in [3, 6, 10, 15, 24, 30]:
            box((x, 16, x+3, 19), "#66554c")
            line((x, 16, x+2, 16), limestone)
            line((x, 12, x+4, 18), shade, 2)
            line((x, 12, x+4, 17), timber)
        rail(0, 10, 35)
        rail(29, 40, 35)
        line((10, 36, 14, 39), timber, 2)
        return image

    # 厩房沿北边布置。两侧厩门退入檐下，中间山墙比两边向前挑出一格。
    box((3, 7, 28, 18), shade)
    box((4, 11, 26, 17), wall)
    for x in (4, 21):
        box((x, 12, x+5, 17), ink)
        line((x, 15, x+5, 15), tip)
        box((x, 16, x+5, 17), timber)
        line((x, 17, x+4, 15), bark)
        dot((x+2, 14), "#775247")
    for x in (3, 10, 19, 27):
        box((x, 11, x+1, 18), bark)
        line((x, 12, x, 17), sun)
        dot((x, 18), limestone)
    # 瓦行错缝，近坡明、远坡暗。屋脊和檐口各自投下暗边。
    for y in range(1, 12):
        dx = (y-1)//2
        left, right = 6-dx, 24+dx
        line((left, y, right, y), tile[1 if y % 3 == 2 else 2])
        for x in range(left+3+(y//3)%2, right-1, 4):
            dot((x, y), tile[1])
            if y % 3 == 0:
                dot((x-1, y), tile[3])
        line((left, y, left+1, y), tile[3])
        line((right-1, y, right, y), tile[0])
    # 屋面两道滴水边和中缝，前檐压住墙板。
    line((7, 2, 23, 2), tile[1])
    for x in (8, 19, 23):
        dot((x, 1), tip)
    line((6, 0, 24, 0), bark)
    line((6, 1, 24, 1), sun)
    line((1, 11, 29, 11), ink)
    line((2, 10, 28, 10), tile[1])
    # 朝前的开间：厚立柱、暗门洞、阁楼通风窗与两条斜撑。
    box((10, 11, 20, 19), shade)
    box((12, 13, 18, 19), ink)
    box((13, 15, 17, 19), "#241e26")
    for x in (10, 19):
        box((x, 12, x+1, 18), timber)
        line((x, 13, x, 18), tip)
        line((x, 19, x+1, 19), limestone)
    line((12, 19, 17, 19), "#85543a")
    line((13, 18, 17, 18), shade)
    line((13, 14, 13, 17), "#4e332e")
    line((11, 17, 14, 13), timber)
    line((16, 13, 19, 16), bark)
    for x in (4, 21):
        line((x, 17, x+4, 15), tip)
        line((x+1, 15, x+4, 17), sun)
    line((11, 13, 19, 13), bark)
    line((11, 12, 19, 12), sun)
    poly([(9, 12), (15, 5), (21, 12)], cream)
    for x in (11, 15, 19):
        line((x, 11, x, 6+abs(15-x)), timber)
    box((14, 8, 16, 10), ink)
    dot((15, 9), "#ffe278")
    for direction in [-1, 1]:
        line((15, 5, 15+7*direction, 12), shade, 3)
        line((15, 4, 15+7*direction, 11), tip if direction<0 else sun, 2)
        line((15, 3, 15+7*direction, 10), tile[0])
    # 右侧干草顶棚、捆扎草垛和有内沿的水槽，与正屋不同高度。
    rail(29, 39, 13)
    box((30, 11, 37, 19), bark)
    for x, y in [(30, 12), (34, 12), (32, 15)]:
        box((x, y, x+3, y+3), "#ba722d")
        box((x, y, x+2, y+2), "#e9ad38")
        line((x, y, x+3, y), "#ffe695")
        line((x+1, y, x+1, y+3), "#91552a")
    for y in range(6, 12):
        line((30-(y-6)//2, y, 36+(y-6)//2, y), "#b56b2c" if y%2 else "#e4a139")
        for x in (31, 34, 36):
            dot((x, y), tip)
    line((29, 12, 38, 12), shade)
    line((29, 11, 38, 11), sun)
    line((29, 11, 29, 19), bark)
    line((38, 11, 38, 19), bark)
    box((29, 17, 37, 20), shade)
    line((30, 18, 36, 18), "#58a8b3")
    line((30, 18, 32, 18), "#a4eddf")
    line((29, 19, 37, 19), sun)
    # 前栏只到胸口高，门柱和铰链留在开口两边。
    rail(0, 15, 35)
    rail(24, 40, 35)
    for x in [14, 24]:
        post(x, 35)
        dot((x, 37), shade)
    return image


draw().save(output / "main_0.png")
draw(True).save(output / "ruin_0.png")
mini = Image.new("RGBA", (10, 5))
pen = ImageDraw.Draw(mini)
pen.rectangle((0, 0, 9, 4), outline=bark)
pen.rectangle((0, 0, 6, 1), tile[2])
pen.line((1, 0, 5, 0), tile[3])
pen.line((1, 2, 6, 2), shade)
pen.line((4, 4, 5, 4), sun)
pen.rectangle((7, 0, 8, 1), tip)
mini.save(output / "mini_0.png")
