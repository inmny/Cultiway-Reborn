"""逐门并排原倍率、双倍试演，镜头取两路全部笔画的并集。背景只用于看清透明画层。"""
from reel import Film,base,dest,label,paper,gold,jade,ivory,Image,ImageDraw
from plates import read,names
import json,sys
def load(key):
 folder=base/key/'0'
 data=json.loads((folder/'rows.json').read_text())
 stats=json.loads((base/key/'stats.json').read_text())
 assert len(stats)==len(data)
 return {(r['id'],r['mult']):(folder,r,m) for r,m in zip(data,stats,strict=True)}
def frames(entry):
 folder,r,m=entry
 assert r['finished'] and r['released'] and m['visible'] and r['id']==m['id']
 with (folder/(r['id']+'-'+str(r['mult'])+'.raw')).open('rb') as f:
  results=[read(f) for q in r['frames']]
 while len(results)>1 and not results[-1].getbbox():results.pop()
 return results
def render():
 history='old' in sys.argv
 new=load('fixed')
 old=load('old' if history else 'resized')
 film=Film('history' if history else 'atlas',1168,552,12)
 for idx,v in enumerate(names):
  key=v['id']
  if not v['scene'] or history and (key,1) not in old:continue
  pair=[old[key,1],new[key,1]] if history else [old.get((key,k),new[key,k]) for k in [1,2]]
  assert pair[0][1]['width']==pair[1][1]['width']
  sequences=[frames(e) for e in pair]
  boxes=[a.getbbox() for seq in sequences for a in seq if a.getbbox()]
  lo,hi=min(b[0]for b in boxes),max(b[2] for b in boxes)
  top,bot=min(b[1] for b in boxes),max(b[3] for b in boxes)
  cx,cy=(lo+hi)/2,(top+bot)/2
  w=min(384,max(114,(hi-lo)*1.12,(bot-top)*1.344))
  h=w/1.2
  x=max(0,min(384-w,cx-w/2))
  y=max(0,min(320-h,cy-h/2))
  box=(round(x),round(y),round(x+w),round(y+h))
  st=[{k:m[k]for k in ['area','visible','released','finished','clip']}for _,r,m in pair]
  film.mark(v['title'],id=key,stats=st,wide=pair[0][0].parent.name=='resized')
  page=Image.new('RGB',(1168,552),paper)
  label(page,'%03d   '%(idx+1)+v['title'],15,21,20,gold)
  label(page,key,1154,22,16,'#96b1b3','rm')
  def paint(a):
   out=Image.new('RGB',(576,480),'#42554d')
   bg=ImageDraw.Draw(out)
   for i in range(0,576,48):
    for j in range(0,480,48):bg.point((i,j),fill='#6b8174')
   layer=a.crop(box).resize(out.size,0)
   out.paste(layer,mask=layer.getchannel('A'))
   return out
  for j,q in enumerate(pair):
   label(page,(['改前   ·   原倍率','改后   ·   原倍率'] if history else ['原倍率','两倍试演'])[j],12+580*j,533,16,ivory if j==0 else jade)
  n=max(map(len,sequences))
  for k in range(max(16,n+2)):
   for j,seq in enumerate(sequences):
    # 末端以外没有笔画，保留空画布，避免已散尽的一侧定格。
    layer=seq[k] if k<len(seq) else Image.new('RGBA',(384,320))
    page.paste(paint(layer),(6+j*580,39))
   film.add(page)
 film.close()
if __name__=='__main__':render()
