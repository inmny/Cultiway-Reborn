"""相同镜头按真实出手顺序并排。只裁切画框、加标题和编排时间。"""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from subprocess import Popen,PIPE
import json,sys
base=Path('artifacts/atlas')
dest=base/'film'
dest.mkdir(exist_ok=True)
regular='/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc'
fonts={n:ImageFont.truetype(regular,n) for n in (14,16,18,20,24,26)}
paper='#101c21'
jade='#8cdbc1'
gold='#f1c682'
ivory='#f2f2df'
def label(a,text,x,y,size=18,c=ivory,anchor='lm'):
 ImageDraw.Draw(a).text((x,y),text,font=fonts[size],anchor=anchor,fill=c)
class Film:
 def __init__(self,key,w,h,hz):
  self.file=dest/(key+'.mp4')
  self.n=0;self.hz=hz;self.chapters=[]
  self.proc=Popen(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{w}x{h}','-r',str(hz),'-i','-','-an','-c:v','libx264','-crf','15','-preset','veryfast','-pix_fmt','yuv420p','-threads','5','-g','12','-movflags','+faststart',str(self.file)],stdin=PIPE)
 def add(self,img):
  self.proc.stdin.write(img.tobytes());self.n+=1
 def mark(self,title,**extra):
  self.chapters.append(dict(title=title,start=self.n/self.hz,**extra))
 def close(self):
  self.proc.stdin.close();assert self.proc.wait()==0
  for i,c in enumerate(self.chapters):c['end']=self.chapters[i+1]['start'] if i+1<len(self.chapters) else self.n/self.hz
  self.file.with_suffix('.json').write_text(json.dumps(self.chapters,ensure_ascii=False))
def files(*folders):
 out={}
 for f in folders:
  for row in json.loads((base/f/'proof.json').read_text()):
   assert row['ended'] and row['released']>0
   out[row['shot']]=(row,[base/f/('%05d.jpg'%i) for i in range(row['start'],row['frameNo'])])
 return out
def tile(f):
 with Image.open(f) as a:return a.crop((103,0,665,432)).resize((468,360),0)
def angles():
 ds=[files('o0','o0b','o0c'),files('o1'),files('o2'),files('n0'),files('n1'),files('n2')]
 for i,k in enumerate(['lash','lash1','lash2']):ds[3+i][13]=files(k)[13]
 for j,k in enumerate(['g0','g1','g2','z0','z1','z2']):
  for i,pair in files(k).items():ds[j][14+i]=pair
 titles='岩突 铁槌 砂铰 引风步 落子术 画虎术 荆棘成林 裂隙 旋渊水牢 游鳞水箭 溯回 霜滩 追星矢 水鞭 渡门 唤灵'.split()
 film=Film('angles',1436,882,15)
 for n in [6,9,0,8,4,5,14,15,10,7,2,3,1,11,12,13]:
  sets=[f[n] for f in ds]
  assert len({len(q) for _,q in sets})==1
  title=titles[n]
  film.mark(title,id=sets[0][0]['skill'])
  page=Image.new('RGB',(1436,882),paper)
  label(page,title,20,28,26,gold)
  label(page,'金丹  /  同镜头与目标间距      ·      各列依次向右、右上、左下      ·      世界时间 × 0.75',1414,28,18,jade,'rm')
  for j,col in enumerate(['改前   ↗','改前   ↗','改前   ↙','改后   →','改后   ↗','改后   ↙']):
   x=8+(j%3)*476;y=73+j//3*398
   label(page,('改前   →' if j==0 else col),x+8,y,18,ivory if j<3 else jade)
   label(page,'离手 %d    命中伤害事件 %d'%(sets[j][0]['released'],sets[j][0]['hits']),x+458,y,16,'#abc0bd','rm')
  for k in range(len(sets[0][1])):
   for j,(_,q) in enumerate(sets):page.paste(tile(q[k]),(8+(j%3)*476,90+j//3*398))
   film.add(page)
 film.close()
def variants():
 data=files('mix','mix2')
 titles=['炼气','筑基','金丹','元婴','化神','深聚势','侧袭 + 深绕身','成长 + 天降','弧线 + 分化','俯冲','追星矢 · 追踪移位目标']
 film=Film('variety',1436,864,15)
 for title,ids in [('游鳞水箭   /   五境原术与聚势',[0,1,2,3,4,5]),('同境变化   /   金丹',[2,6,7,8,9,10])]:
  film.mark(title)
  page=Image.new('RGB',(1436,864),paper)
  label(page,title,18,27,24,gold)
  label(page,'预置境界与所学  ·  原术不强制随境界放大  ·  先收势的格子停在末帧  ·  世界时间 × 0.75',1415,27,16,jade,'rm')
  for j,i in enumerate(ids):
   row,q=data[i];x=8+j%3*476;y=68+j//3*398
   label(page,titles[i],x+8,y,18)
   label(page,'耗灵 %d   离手 %d'%(row['cost'],row['released']),x+458,y,16,jade,'rm')
  for k in range(max(len(data[i][1]) for i in ids)):
   for j,i in enumerate(ids):
    q=data[i][1];page.paste(tile(q[min(k,len(q)-1)]),(8+j%3*476,86+j//3*398))
   film.add(page)
 film.mark('渡门  /  入门、通行与关门')
 record=files('pass')[0]
 assert record[0]['entered'] and record[0]['closest']<.8
 page=Image.new('RGB',(1436,864),paper)
 label(page,'渡门   /   脚本将施术者带到入口，游戏结算通行和关门',20,25,24,gold)
 for q in record[1]:
  page.paste(Image.open(q).resize((1436,808),0),(0,52));film.add(page)
 film.mark('十六人同场')
 page=Image.new('RGB',(1436,864),paper)
 label(page,'十六人同场   /   水箭、荆棘、水牢、湮灭',20,25,24,gold)
 for q in sorted((base/'rush').glob('*.jpg')):
  page.paste(Image.open(q).resize((1436,808),0),(0,52));film.add(page)
 film.close()
def field():
 film=Film('field',1280,456,12)
 for name,cn,action in zip('cleanse_miasma nurture first_aid bewilder break_cast stoke'.split(),'净秽术 催生术 救护术 迷心雾 截咒术 助炉术'.split(),'净去污秽 灵植生长 解毒 敌方受惑 敌方蓄势被截 炉次推进'.split()):
  files=[sorted((base/f).glob(name+'-*.jpg')) for f in ['f0','f1']]
  film.mark(cn,id='v4.'+name)
  page=Image.new('RGB',(1280,456),paper)
  label(page,'改前   /   '+cn,16,26,20)
  label(page,'改后   /   '+action,656,26,20,jade)
  for k in range(min(map(len,files))):
   for j,q in enumerate(files):
    page.paste(Image.open(q[k]).crop((174,83,594,349)).resize((632,400),0),(4+j*640,49))
   film.add(page)
 film.close()
if __name__=='__main__':
 for fn in [angles,variants,field]:fn()
