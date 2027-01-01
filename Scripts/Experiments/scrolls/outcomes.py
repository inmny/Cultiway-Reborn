"""在实机回执中区别受理与真正出手。先行阵位未必同时放出，不能把晚飞出的原术算成后招。"""
import collections,csv,sys,json
from functools import lru_cache
import reel

@lru_cache(3)
def compositions(version):
    if version=='ground':source=json.loads((reel.p.out/'first-grounds.json').read_text())
    else:source=reel.p.archive() if version=='pre' else reel.p.catalog()
    cards={}
    for key,book in source['volumes'].items():
        for j,row in enumerate(book['forms']):
            if 'id'not in row:
                arm=book['joins'][j]
                cards[arm['key']]=(key,j,arm['link'],arm['first'],1,arm['second'],arm['when'])
            elif row.get('links'):
                assert len(row['links'])==1
                mark=row['links'][0]
                cards[row['id']]=(key,j,row['title'],row['basis'],row['parts'],mark['next'],mark['when'])
    return cards

def events(row,version):
    rec=compositions(version).get(row.get('id'))
    if rec is None and row.get('parent') and not row.get('follow'):
        # 改运劲只换起手；用实拍所本的配方判断哪些离手仍是主阵位。
        rec=compositions(version).get(row['parent'])
    if rec is None and version=='post'and row.get('setupFeet'):
        rec=compositions('ground').get(row.get('id'))
    if rec is None:
        if not row.get('follow'):return None
        nxt=row['follow']
        n=1
    else:
        n,nxt=rec[4:6]
    accepted=sent=hit=cancel=arrival=None
    blocked=''
    for q in row.get('marks',[]):
        tag,_,suffix=q['action'].removeprefix('V4 ').partition(' · ')
        if tag=='接续受理'and suffix==nxt and accepted is None:accepted=q['t']
        if tag=='接续取消'and suffix.startswith(nxt+' · '):
            cancel=q['t'];blocked=suffix.split(' · ')[-1]
        if accepted is None or not suffix.isdigit() or int(suffix)<n:continue
        if tag=='Released'and sent is None:sent=q['t']
        if sent is not None and tag in ('Damage','Healed','StatusApplied','StatusCleared','Intercepted','TileChanged','ResourceRestored','ResourceDrained')and hit is None:hit=(tag,q['t'])
        if sent is not None and arrival is None and q.get('target') and tag in ('Arrived','Grown'):
            arrival=(tag,q['t'])
    return nxt,accepted,sent,hit or arrival,cancel,blocked

def collect(versions,write=False):
    import folio_book as index
    data=reel.collect()
    detail=[]
    for mode in versions:
        counts=collections.Counter()
        checks=[]
        for key,(k,j,name,base,n,child,when) in compositions(mode).items():
            family='持械' if k in reel.p.arms.melee else '法术'
            found=data[mode].get(key)
            if not found:
                counts[family,'缺片']+=1
                checks.append((k,j,name,'缺片'));continue
            folder,row=found
            follow,accept,release,hit,stop,reason=events(row,mode)
            state='已出' if release is not None else '已受理未出' if accept!=None else '未受理'
            counts[family,state]+=1
            if state!='已出':checks.append((k,j,name,reason or state))
            do=index.trigger.get(when,when)
            if mode=='post' and family=='法术':
                do=index.ground(index.volumes[k]['forms'][j]['links'][0])
            detail.append([('初版' if mode=='pre' else '本轮'),index.schools[k],name,index.spell(base),
              n,do,index.spell(child),accept,release,index.actions.get(hit[0],hit[0])if hit else '',hit[1] if hit else '',
              row.get('paid'),row.get('net'),state,reason,folder.name,row['start'],row['frameNo'],key])
        print(mode,dict(counts),checks[:10])
    if write:
        path=reel.delivery/'复验'/'接续时点.csv'
        path.parent.mkdir(parents=True,exist_ok=True)
        with path.open('w',encoding='utf-8-sig',newline='')as f:
            sink=csv.writer(f)
            sink.writerow(['版本','门路','成品','起式','起始阵位数','接招条件','后招','受理时刻（秒）','出手时刻（秒）','最早一项实际作用','发生时刻（秒）','初付','实测净耗','结果','未接原因','试场','首帧','结束帧（不含）','成品编号'])
            sink.writerows(detail)
if __name__=='__main__':collect([a for a in sys.argv[1:] if a in ('post','pre')] or ['pre','post'],'--write'in sys.argv)
