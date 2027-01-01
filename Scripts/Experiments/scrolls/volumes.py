"""按实拍视频大小分册。同一门法的所有缩放和改法必须留在一起，同一场开局的几版斗法也不拆。"""
import json,sys
from pathlib import Path
import screening,folio_book
from collections import Counter,defaultdict
unit=1<<20

def groups(bales,limit):
    # 从头按卷排，让末一册也有足够篇目。只在完整卷或斗法场号之间切。
    if not bales:return
    left=sorted(bales)
    size=sum(bales.values())
    def need(keys):
        count=1;amount=0
        for k in keys:
            if amount+bales[k]>limit:
                count+=1
                amount=0
            amount+=bales[k]
        return count
    parts=need(left)
    while left:
        aim=size/parts
        candidates=[];amount=0
        for i,k in enumerate(left):
            amount+=bales[k]
            if amount>limit:break
            if not left[i+1:] and parts==1 or parts>1 and need(left[i+1:])==parts-1:
                candidates.append((abs(aim-amount),i+1,amount))
        if not candidates:raise ValueError(('单卷超过分册大小',left[0],bales[left[0]]))
        _,n,amount=min(candidates)
        yield left[0],left[n-1],amount
        left=left[n:];size-=amount;parts-=1

def lay(source,pocket,store,limit=900):
    rows=screening.catalog(source)['entries']
    lengths=defaultdict(Counter);start=0
    for r in rows:
        size=0
        for c in r['clips'].values():
            clip=pocket/c['file']
            n=clip.stat().st_size
            if not 0<n<512*unit:raise ValueError((clip,n))
            size+=n
        if r['group']=='斗法' and 'places'not in r:lengths['rounds'][r['match']]+=size
        elif 0<r['section']<19:lengths['pages'][r['section']]+=size
        else:start+=size
    if start>limit*unit:raise ValueError(('首册超过上限',start))
    links={'records':{'title':'开卷选映 · 六脉、合参、试招和群战','url':''}}
    result={'links':links};sizes={'records':start}
    for kind in ('pages','rounds'):
        result[kind]=[]
        for first,last,size in groups(lengths[kind],limit*unit):
            key=kind+str(first).zfill(2)
            result[kind].append([last,key])
            if kind=='rounds':
                title=f'自主斗法 · 第 {first} 至 {last} 场'
            else:
                title=f'第 {first} 至 {last} 卷 · '+folio_book.cover[first]
                if last!=first:title+='至'+folio_book.cover[last]
            links[key]=dict(title=title,url='')
            sizes[key]=size
    counts=Counter()
    for row in rows:counts[folio_book.segment(row,result)]+=len(row['clips'])
    prior=json.loads(store.read_text()) if store.exists()else {}
    for key,part in links.items():
        found=prior.get('links',{}).get(key)
        if found and found['title']==part['title']:part['url']=found['url']
        print(key,part['title'],counts[key],round(sizes[key]/unit,1),'MiB')
    store.write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
if __name__=='__main__':lay(*map(Path,sys.argv[1:4]),*map(int,sys.argv[4:]))
