"""原版每格四像素。屋檐覆盖墙头，基座前沿对齐落脚点，移动部分另绘。"""
from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[3] / "GameResources"
parts = root / "cultiway/buildings/works"
parts.mkdir(parents=True, exist_ok=True)
ink, deep, rock, stone, chalk = "#302635", "#504456", "#766577", "#ada295", "#e6d4ae"
wood, beam, gold, sun = "#733e2c", "#ab6738", "#efa43e", "#ffea96"
blue, ice = "#19879e", "#5bede0"
tiles = ["#580058", "#a700a7", "#de00de", "#ff00ff"]


def canvas(w, h):
    global image, box, line, dot, poly
    image = Image.new("RGBA", (w, h))
    pen = ImageDraw.Draw(image)
    box, line, dot, poly = pen.rectangle, pen.line, pen.point, pen.polygon


def drum(x, y, r, h):
    """八角筒身，y 是前侧墙脚。"""
    for k in range(-r, r + 1):
        dy = max(0, abs(k) - r // 2)
        c = chalk if k < -r // 2 else stone if k < r // 2 else rock
        line((x+k, y-dy, x+k, y-h-dy), ink if abs(k) == r else c)
        dot((x+k, y-dy), ink)
        dot((x+k, y-dy-1), deep)
        dot((x+k, y-dy-h), chalk if k < r//2 else stone)
        if k % 4 == 1 and h >= 7:
            line((x+k, y-dy-5, x+k, y-dy-3), deep)
            dot((x+k, y-dy-4), ice)
            for z in range(10,h-2,7):
                box((x+k-1,y-dy-z-2,x+k,y-dy-z+1),deep)
                line((x+k-1,y-dy-z-1,x+k-1,y-dy-z),sun)
                dot((x+k,y-dy-z+2),chalk)


def roof(x, y, r, h):
    for j in range(h+1):
        width = r*j//h
        for i in range(-width, width+1):
            k = max(0, abs(i)-width//2)//2
            c = 3 if i < -width//2 else 2 if i < width//2 else 1
            dot((x+i, y+j-k), ink if j == h else tiles[max(0,c-(j%4 == 0))])
    line((x, y-2, x, y+1), gold)
    dot((x, y-2), sun)


def spire(x, y, r, h):
    drum(x, y, r-1, h)
    drum(x, y-h+2, r, 4)
    roof(x, y-h-r-1, r+1, r+1)


def hall(x, y, r):
    box((x-r, y-11, x+r, y), wood, ink)
    box((x-r+1, y-7, x+r-3, y-2), beam)
    for i in (-r+1, -2, 2, r-3):
        line((x+i, y-8, x+i, y-1), deep)
    box((x-1, y-5, x+1, y), ink)
    for k in [-5, 4]:
        box((x+k, y-5, x+k+1, y-4), sun)
    for j in range(7):
        a = x-r+2-j//2
        line((a, y-14+j, x+r-2+j//2, y-14+j), tiles[[3,2,1,2,2,1,0][j]])
        if j:
            line((x+r-2-j//2, y-14+j, x+r-2+j//2, y-14+j), wood)
            dot((x+r-2+j//2, y-14+j), tiles[1])
    line((x-2, y, x+2, y), stone)


def save(name, w, h):
    folder = root / "buildings/civ_general" / ("Cultiway."+name)
    folder.mkdir(parents=True, exist_ok=True)
    image.save(folder/"main_0.png")
    canvas(w,h)
    box((0,0,w-1,h-1), deep)
    box((1,0,w-2,h-2), tiles[2])
    dot((w//2,h-1), gold)
    image.save(folder/"mini_0.png")
    canvas(w*4+1,h*4+7)
    for i in range(w*3):
        x, y = 2+i*7%(4*w-4), 9+i*3%(4*h-3)
        box((x-1,y-i%5,x+2,y), rock if i%3 else wood, deep)
        line((x-1,y-i%5,x+1,y-i%5), stone)
    image.save(folder/"ruin_0.png")


canvas(33, 47)
spire(11, 40, 8, 26)
drum(11, 26, 8, 2)
spire(24, 39, 5, 16)
hall(16, 45, 9)
for x in (3,29):
    drum(x,44,3,6)
    box((x-1,36,x+1,38), blue)
    dot((x,36), ice)
save("Conduit",8,4)

canvas(17, 12)
box((1,2,15,11), rock, ink)
for j in range(3,11,2):
    line((2,j,14,j), beam)
for x in (2,14):
    line((x,2,x,10), wood)
    box((x-1,0,x+1,2), gold, deep)
    dot((x,0), sun)
save("Berth",4,2)

tiles = ["#273056", "#385295", "#4687bd", "#8cd9ec"]
canvas(49, 53)
for j in range(19):
    r = min(22, (18-j)*2+1)
    for i in range(-r,r+1):
        t = i+j//3
        dot((24+i,33+j), ink if abs(i)==r else [deep,rock,stone,rock,deep,ink][min(5,(t+23)//8)])
for x in (6,42,24):
    y = 44 if x == 24 else 38
    drum(x,y,4,5)
    poly([(x-2,y),(x+2,y),(x,y+5)],blue)
    line((x-1,y,x,y+3),ice)
for j in range(14):
    r = min(23,13+min(j,13-j)*2)
    line((24-r,24+j,24+r,24+j),[ink, gold, wood][j-11] if j>10 else "#88a745")
spire(23,27,7,16)
spire(9,31,4,9)
spire(39,31,4,9)
hall(24,34,8)
for x in (13, 35):
    drum(x,35,3,4)
image.save(parts/"island.png")
canvas(49, 13)
ImageDraw.Draw(image).ellipse((0,0,48,12),fill="#17112f59")
image.save(parts/"shade.png")
canvas(7, 9)
poly([(3,0),(6,4),(3,8),(0,4)], blue)
poly([(3,1),(5,4),(3,6),(1,4)],ice)
line((3,2,3,4),"#ffffff")
image.save(parts/"light.png")
