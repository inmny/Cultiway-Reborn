"""盲看同门轮廓前，先找动态范围最接近的几对。只给出复查候选，不用相似度替代画面评价。"""
import json,statistics,itertools,sys
from multiprocessing import get_context
from pathlib import Path
from PIL import Image,ImageChops
import reel,film
edition=reel.p.catalog()
gallery=edition['originals']
titles={f.get('id')or line['joins'][j]['key']:f['title']for line in edition['volumes'].values() for j,f in enumerate(line['forms'])}
def scan(clip):
    id,d,r=clip
    begin=r['start'];end=r['frameNo']-1
    stream=film.streamed(d)
    samples=dict(film.frames(d,begin,end+1,grey=True))if stream else {}
    def read(n):
        im=samples[n]if stream else next(film.frames(d,n,n+1,grey=True))[1]
        return im.crop((14,5,226,130))
    initial=read(begin)
    events=[j for j in r.get('marks',[]) if 'Released' in j['action']]
    release=begin+round(20*events[0]['t'])if events else begin+5
    marks=[i for i in (j['t'] for j in r.get('marks',[]))if i>0]
    close=min(end,max(begin+18,begin+round((max(marks or [1.44])+.16)*20)))
    top=[];panels=[]
    for a,b in [(begin+1,max(release,begin+3)),(release,release+.47*(close-release)),(release+.47*(close-release),close)]:
        panels.append(Image.new('L',initial.size))
        for j in range(6):
            at=min(end,max(begin+1,round(a+(b-a)*j/5)))
            diff=ImageChops.difference(initial,read(at)).point([max(0,min(255,(x-15)*6))for x in range(256)])
            hist=diff.histogram()
            total=sum(n*x for n,x in enumerate(hist))//255
            top.append((total,at))
            panels[-1]=ImageChops.lighter(panels[-1],diff)
    refs=[max(top[j:j+6])[1]for j in (0,6,12)]
    low=[list(pic.resize((32,19),Image.Resampling.BOX).tobytes())for pic in panels]
    return (r['school'],id,d.name,begin,end,r.get('title')or gallery.get(id,{}).get('title')or titles[id],max(top)[0],refs),low
def likeness(a,b):
    total=0.
    for i,j in zip(a,b):
        total+=1-sum(abs(k-l)for k,l in zip(i,j))/(sum(i)+sum(j)+.001)
    return round(total/3,4)
def main():
    allshots=reel.collect()['post']
    work=[(key,d,r) for key,(d,r) in allshots.items()]
    with get_context('fork').Pool(4)as pool:
        measurements=list(pool.imap_unordered(scan,work,chunksize=4))
    measurements.sort()
    clashes=[]
    for school,clips in itertools.groupby(measurements,key=lambda pair:pair[0][0]):
        for (a,row),(b,col) in itertools.combinations(clips,2):
            same=likeness(row,col)
            if same>.52:clashes.append((same,a,b))
    clashes.sort(reverse=True)
    rows=sorted((a for a,b in measurements),key=lambda a:a[-2])
    print(len(rows),'相似候选',len(clashes))
    for s,a,b in clashes[:20]:print(s,a[0],a[5],b[5],a[-2],b[-2])
    print('动态面积最小',[(a[0],a[5],a[-2])for a in rows[:18]])
    (reel.p.out/'traces.json').write_text(json.dumps(dict(rows=rows,pairs=clashes),ensure_ascii=False))
if __name__=='__main__':main()
