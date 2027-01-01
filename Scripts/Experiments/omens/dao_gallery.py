"""按实际离手和收势编排三种对照，完整斗法只在画面外补生命和出招记录。"""
from pathlib import Path
import json,sys,csv
from PIL import Image,ImageDraw,ImageFont
from dao_film import LINES,LEVELS,NAMES,FIRST,FOLLOW,VARIANTS
sys.path.insert(0,str(Path(__file__).resolve().parent.parent/'atlas'))
import reel
from reel import Film,label,paper,jade,ivory,gold
root=Path(__file__).resolve().parents[3]
p=root/'artifacts/second'
out=p/'film'
out.mkdir(exist_ok=True,parents=True)
reel.dest=out
def read(f):return json.loads(f.read_text())
def check(k):return read(root/f'artifacts/dao_{k}.log')['result']['Result']
def save(f,d):f.write_text(json.dumps(d,ensure_ascii=False))
catalog=read(p/'catalog.json')
ids={x['key']:x['name'] for x in catalog}
loc=dict(list(csv.reader((root/'Locales/basic_spells/skill_v4.csv').read_text().splitlines()))[1:])
elements='metal wood water fire earth lightning wind ice poison yin yang space time chaos'.split()
captions=[
'双翼齐张，剑锋侧入再俯冲。第一处实伤引出两柄悬剑。',
'木刺先缚心。留住对方，脚下才有荆棘破土。',
'游鱼沿漏斗阵衔尾，潜向落点。水牢留在第一处实伤位置。',
'火球绕身后分队合击。火柱沿命中点连起三次。',
'五印分拍压下，最后留一片陷足泥沼。',
'九篆三三离阵。实伤后雷脉沿地面连发两次。',
'风刃轮转，未耗尽的余势可再回阵。卷云从伤处升起。',
'霜棱分两排俯冲，落点两度结霜。',
'蛾群低掠合围。真正染毒后才会聚瘴。',
'月影轮转，削弱目标后才铺下寒煞。',
'六只金乌合击。至少两只打出实伤，才汇成大日。',
'飞门侧切后合围，第一处实伤钉下界桩。',
'漏壶依次出阵。缓住脚步后记录旧位，走开才受回牵。',
'混元珠旋入一处。至少两颗实伤汇聚，暗心吞去加速。']
def title(i,g):
 return FIRST[i] if g==0 else NAMES[i] if g==4 else loc['Cultiway.Heaven.'+elements[i]+'.'+str(g)]
def get(t):
 data=read(p/t/'data.json')
 for r in data:r['folder']=t
 return data
def sample(r,k):
 tick=min(r['length']-1,k)
 with Image.open(p/r['folder']/('%05d.jpg'%(r['start']+tick))) as img:return img.convert('RGB')
mixes=['v','v4','v2']
def names(n):
 return VARIANTS[:5]+['衔尾接'+FOLLOW[n]]
def board(kind,film,rows,n):
 labels=[title(n,g)for g in range(5)] if kind=='realms' else names(n)
 key=NAMES[n] if kind=='realms' else FIRST[n]
 film.mark(key,index=n)
 sheet=Image.new('RGB',(1656,818),paper)
 label(sheet,('诸天万法   /   '+LINES[n]+'    ·    '+key) if kind=='realms' else '同阶异法   /   金丹    ·    '+key,25,31,26,gold)
 label(sheet,'五境同机位   ·   收势后停帧' if kind=='realms' else '六套编排   ·   同一目标距离',1632,31,18,jade,'rm')
 for j,(r,name) in enumerate(zip(rows,labels)):
  x=10+j%3*548;y=62+j//3*374
  name=(LEVELS[j]+'   /   ' if kind=='realms' else '')+name
  label(sheet,name,x+6,y+16,20,ivory)
  label(sheet,'起阵 %d   ·   离手 %d   ·   实伤 %d 次'%(r['parts'],r['released'],r['hits']),x+6,y+353,16,jade)
 if kind=='realms':
  label(sheet,'卷 %02d    /    %s'%(n+1,LINES[n]),1156,515,20,jade)
  label(sheet,NAMES[n],1156,567,26,gold)
  text=captions[n]
  for j,part in enumerate(text.replace('。','。\n').strip().splitlines()):label(sheet,part,1156,624+36*j,18)
  label(sheet,'接续   /   '+FOLLOW[n],1156,733,18,jade)
 for k in range(max(r['length'] for r in rows)):
  for j,r in enumerate(rows):
   x=10+j%3*548;y=62+j//3*374
   sheet.paste(sample(r,k).resize((540,304),Image.Resampling.LANCZOS),(x,y+33))
  film.add(sheet)
def group():
 rows=[get(str(g)+'a')+get(str(g)+'b') for g in range(5)]
 assert all([q['n']for q in group]==list(range(14))for group in rows)
 for g,group in enumerate(rows):
  for r in group:
   assert r['released'] and r['ended'] and r['cost']>0 and r['hits']>0 and r['tier']==g
   if g>2:assert any('接续受理' in f for f in r['follow'])
 film=Film('realms',1656,818,20)
 for n in range(14):board('realms',film,[rr[n] for rr in rows],n)
 film.close()
 variations()
def variations():
 film=Film('variations',1656,818,20)
 for key in mixes:
  v=get(key)
  assert len(v)==6 and all(r['ended'] and r['released'] for r in v)
  board('variations',film,v,v[0]['n'])
 film.close()
def full():
 film=Film('singles',960,618,20)
 for g in range(5+len(mixes)):
  rows=get(str(g)+'a')+get(str(g)+'b') if g<5 else get(mixes[g-5])
  for r in rows:
   n=r['n']
   name=title(n,g) if g<5 else FIRST[n]+' · '+names(n)[r['shot']]
   film.mark(name,tier=g,index=n,shot=r['shot'])
   page=Image.new('RGB',(960,618),paper)
   label(page,(LEVELS[g] if g<5 else '金丹')+'    /    '+LINES[n]+'    ·    '+name,15,22,20,gold)
   label(page,'起阵 %d   ·   离手 %d   ·   实伤 %d 次'%(r['parts'],r['released'],r['hits']),941,22,16,jade,'rm')
   for k in range(r['length']):
    page.paste(sample(r,k),(0,42))
    film.add(page)
 film.close()
def duel():
 d=read(p/'duel/data.json')
 assert d['fallen'] and {d['left'],d['right']}=={a['actor']for a in d['actions']}
 ids.update({'combat.flight':'御空','v4.wind_step':'引风步'})
 for key,ref in d['titles'].items():
  el,g=ref.split('/')
  ids[key]=title(elements.index(el),int(g))
 spells={a['Id']:a for a in d['actions']}
 event=read(p/'duel/events.json')
 # 事件按首个真实离手时点排序。飞行等没有离手的行动单独显示。
 cues=[]
 for item in event:
  if 'Released' not in item['Phase']:continue
  a=spells[item['Id']]
  cues.append([item['t'],a['actor'],ids.get(a['Definition'],'施术')])
 cues.sort()
 assert all(any(x[1]==pid for x in cues) for pid in (d['left'],d['right']))
 film=Film('duel',960,638,d['fps'])
 film.mark('雷木斗法')
 page=Image.new('RGB',(960,638),paper)
 last={};i=0
 for index,frame in enumerate(d['sample']):
  t=frame['t']
  while i<len(cues) and cues[i][0]<=t:
   last[cues[i][1]]=cues[i];i+=1
  canvas=ImageDraw.Draw(page);canvas.rectangle((0,0,960,638),fill=paper)
  with Image.open(p/'duel'/('%05d.jpg'%index)) as img:page.paste(img,(0,60))
  for j,(who,cn,color) in enumerate([('left','雷修','#c9b3ff'),('right','木修','#9adf9f')]):
   at=16+540*j
   hp=max(0,frame[who]);cap=d['sample'][0][who]
   label(page,cn+'    '+str(hp)+' / '+str(cap),at,19,18,color)
   canvas.rectangle((at,39,at+389,45),fill='#30474e')
   if hp:canvas.rectangle((at,39,at+round(389*min(1,hp/cap)),45),fill=color)
   shown=last.get(d[who])
   if shown and t-shown[0]<1.1:label(page,shown[2],at+387,19,18,ivory,'rm')
  label(page,'%02d : %02d'%(int(t)//60,int(t)%60),480,29,20,gold,'mm')
  label(page,'金丹  /  雷木斗法     ·     预授整卷，交手后自主选招',14,619,16,jade)
  label(page,'世界时间 × 1     /     连续实录',942,619,16,ivory,'rm')
  film.add(page)
 film.close()
 save(out/'fight.json',dict(**{k:d[k] for k in ['left','right','elapsed','tier','frameNo','fallen','actions']},first=d['sample'][0],last=d['sample'][-1],cues=cues,timeline=event))

def site():
 books=read(p/'books.json')
 tests={k:check(k) for k in ['checks','threads','natural','links','custody','restore','worlds']}
 for k in ('checks','restore'):tests[k].pop('dir',None)
 assert len(tests['checks']['plans'])==28 and min(tests['checks']['plans'])>0
 assert all(x['gained']==[1,2,3,4] for x in tests['natural']['won'])
 assert tests['natural']['chained']==0 and tests['natural']['fired']==7
 assert all(x['chained'] and x['ok'] and x['ended'] for x in tests['links'])
 assert len(ids)>=259 and len(set(x['name'] for x in catalog))==len(catalog)
 for b,cn,text in zip(books,LINES,captions):
  b['name']=cn;b['text']=text;b['source']=[ids[v]for v in b['related']];b['effect']=ids[b['finish']]
 combat=read(out/'fight.json')
 films={key:read(out/(key+'.json')) for key in ['realms','variations','duel','singles']}
 shots=[]
 for g in range(5+len(mixes)):
  rows=get(str(g)+'a')+get(str(g)+'b') if g<5 else get(mixes[g-5])
  for r in rows:
   if g<5:
    step=books[r['n']]['steps'][g]
    assert step['id']==r['skill'] and title(r['n'],g)==step['title']
   r.pop('folder');r.pop('weight')
   shots.append(r)
 assert len(shots)==70+6*len(mixes)
 testdata=dict(tests=tests,books=books,shots=shots,catalog=catalog)
 save(out/'evidence.json',testdata)
 import subprocess
 for k,chapters in films.items():
  duration=float(subprocess.check_output(['ffprobe','-v','error','-of','csv=p=0','-show_entries','format=duration',str(out/(k+'.mp4'))]))
  assert abs(duration-chapters[-1]['end'])<.08
  print(k,len(chapters),duration)
 for r,m in zip(films['singles'],shots):r.update(parts=m['parts'],released=m['released'],hits=m['hits'],cost=m['cost'])
 data=dict(films=films,books=books,variants=VARIANTS,ranks=LEVELS,battle=dict(seconds=round(combat['elapsed'],1),actions=len(combat['actions']),last=combat['last']))
 template=Path(__file__).with_name('dao.template').read_text()
 (out/'index.html').write_text(template.replace('__DATA__',json.dumps(data,ensure_ascii=False)))

if __name__=='__main__':
 for name in sys.argv[1:]:globals()[name]()
