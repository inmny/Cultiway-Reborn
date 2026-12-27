"""手绘马厩、围栏与草垛。三档紫色留给原版王国换色。"""
from pathlib import Path
from PIL import Image, ImageDraw

output = Path(__file__).resolve().parents[3] / "GameResources/buildings/civ_general/Cultiway.Pasture"
output.mkdir(parents=True,exist_ok=True)
dark, bark, wood, face, light = "#433331","#704734","#a66839","#d3964c","#ffcb78"
shade, base, sun = "#750075","#a700a7","#de00de"
for ruin in [False,True]:
    image = Image.new("RGBA",(41,30))
    art = ImageDraw.Draw(image)
    def box(x,y,r,b,c):
        art.rectangle((x,y,r,b),c)
    def line(x,y,r,b,c):
        art.line((x,y,r,b),c)
    def post(x,y):
        box(x,y,x+1,y+4,bark)
        line(x,y,x+1,y,light)
        line(x,y+1,x,y+3,wood)
    def fence(x,r,y):
        box(x,y+1,r,y+3,bark)
        line(x,y+1,r,y+1,face)
        line(x,y+3,r,y+3,wood)
        for n in range(x,r,5):
            post(n,y)
    box(2,11,38,28,"#b39950")
    box(2,12,38,25,"#d2b462")
    for x in range(5,39):
        y=12+x*7%15
        line(x,y,x+1,y,"#f4d27a" if x%2 else "#967043")
    fence(2,38,8)
    for x in [1,38]:
        line(x,8,x,28,bark)
        line(x+1,8,x+1,28,face)
        for y in range(9,26,5):
            post(x,y)
    box(4,12,25,21,dark)
    for x in (4,14,24):
        box(x,10,x+1,20,wood)
        line(x,13,x,19,face)
        box(x,19,x+1,20,"#aba690")
    for x in (6,16):
        box(x,15,x+7,20,bark)
        for i in range(0,8,2):
            line(x+i,16,x+i,19,wood)
        line(x,20,x+7,15,face)
        line(x,15,x+7,20,face)
        line(x,15,x+7,15,light)
    if not ruin:
        for i in range(10):
            l,r=6-i//2,23+i//2
            line(l,2+i,r,2+i,sun if i%3==0 else base)
            line(l,2+i,l+2,2+i,shade)
            line(r-2,2+i,r,2+i,shade)
            for j in range(l+4,r-2,5):
                art.point((j,2+i),sun)
        box(2,12,27,13,bark)
        line(3,12,26,12,face)
        line(6,1,23,1,light)
        art.polygon([(9,12),(14,6),(19,12)],bark)
        for x in range(11,18,2):
            line(x,13,x,8+abs(x-14),wood)
        line(8,12,14,6,light)
        line(14,6,20,12,face)
        box(13,10,15,12,dark)
        line(29,2,29,15,bark)
        box(30,3,35,6,sun)
        box(32,5,36,7,base)
        box(32,4,33,5,light)
        for x,y in [(27,14),(32,12),(31,17)]:
            box(x,y+1,x+4,y+4,"#b96d25")
            box(x+1,y,x+3,y+3,"#f4ae30")
            line(x+1,y,x+3,y,"#ffe77c")
            line(x+2,y+1,x+2,y+4,bark)
        box(29,22,36,24,bark)
        line(30,22,35,22,"#76cfdf")
        fence(1,14,24)
        fence(23,39,24)
    else:
        for x in range(4,36,4):
            y=10+x%5
            line(x,y,x+3,y+7,dark)
            line(x+1,y,x+4,y+7,"#8b7260")
        fence(1,8,24)
        fence(29,39,24)
    image.save(output / ("ruin_0.png" if ruin else "main_0.png"))
image=Image.new("RGBA",(10,5))
art=ImageDraw.Draw(image)
box(0,0,9,4,bark)
box(1,1,8,3,"#c4a256")
box(0,0,5,2,base)
line(0,0,5,0,sun)
line(0,2,5,2,shade)
image.save(output / "mini_0.png")
