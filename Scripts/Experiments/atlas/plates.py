from pathlib import Path
import json,sys,concurrent.futures
from PIL import Image,ImageDraw,ImageFont
base=Path('artifacts/atlas')
font=ImageFont.truetype('/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc',13)
names=json.loads((base/'manifest.json').read_text())
w,h=384,320
def read(f):
 def layer():
  return Image.frombytes('RGBA',(w,h),f.read(w*h*4),'raw','RGBA',0,-1)
 return Image.alpha_composite(layer(),layer())
def sample(r):
 with (root/(r['id']+'-'+str(r['mult'])+'.raw')).open('rb') as f:
  best=None;area=0;peak=0;clip=0;visible=0
  for i,frame in enumerate(r['frames']):
   a=read(f);alpha=a.getchannel('A')
   v=sum(alpha.histogram()[35:])
   if not v:continue
   visible+=1
   box=alpha.getbbox()
   if 0 in box[:2] or box[2]==w or box[3]==h:clip+=1
   score=v*(1.18 if 'Travelled' in frame['events'] else 1)
   if score>peak:best=a;peak=score;area=v;pick=i
  out=Image.new('RGB',(173,119),'#415447')
  if best:
   x,y,X,Y=best.getbbox()
   s=max(72,X-x,(Y-y)*1.46)*1.09
   cx,cy=(x+X)/2,(y+Y)/2
   a=best.crop((cx-s/2,cy-s*.343,cx+s/2,cy+s*.343)).resize(out.size,0)
   out.paste(a,mask=a.getchannel('A'))
  r.update(visible=visible,area=area,clip=clip,pick=pick if best else -1)
  del r['frames']
  return out,r
if __name__=='__main__':
 root=base/sys.argv[1]/'0'
 rs=json.loads((root/'rows.json').read_text())
 out=[]
 with concurrent.futures.ProcessPoolExecutor(6,mp_context=__import__("multiprocessing").get_context("fork")) as pool:
  for j,(a,r) in enumerate(pool.map(sample,rs,chunksize=4)):
   out.append(r)
   if j%2==0:continue
   k=j//2
   if k%48==0:sheet=Image.new('RGB',(6*175,8*140),'#162023')
   x=k%6*175;y=k//6%8*140
   sheet.paste(a,(x,y))
   ImageDraw.Draw(sheet).text((x,y+118),str(r['i'])+' '+names[r['i']]['title']+' '+str(r['area']),font=font)
   if k%48==47 or j==len(rs)-1:sheet.save(root.parent/('p%d.png'%(k//48)))
 (root.parent/'stats.json').write_text(json.dumps(out,ensure_ascii=False))
 print('ended',sum(r['finished'] for r in out),'missing',[(r['id'],r['mult'])for r in out if not r['released'] or not r['area']])
