"""十阶兵器、两份合法编排、三条传承以及真正收招。"""
import sys
import collections
import reel,steel
p=reel.p
def inventory(keys,modes):
    shots=reel.collect()
    reason=collections.Counter()
    for k in keys:
        for mode in modes:
            group=collections.defaultdict(set)
            for j,t,slot,why in steel.verify(p,shots,k,mode):
                reason[(k,mode,why)]+=1
                group[j].add(t if mode=='ranks'else slot)
            batch=[]
            step={'ranks':2,'words':6}.get(mode,14)
            for j,targets in sorted(group.items()):
                if mode in('ranks','words') and len(targets)==1:
                    t=next(iter(targets))
                    key='t'+str(t)if mode=='ranks'else 'w'+t[3:]
                    yield f'{mode}-{k}-{j}-{key}'
                else:batch.append(str(j))
            for i in range(0,len(batch),step):
                yield '-'.join((mode,k,*batch[i:i+step]))
    if reason:print('有待处理',dict(reason))
    else:print('已齐',' '.join(keys),' '.join(modes))
def outcomes(keys):
    shots=reel.collect()
    for k in keys:
        data=steel.native(shots,p,k)
        for r in [r for d,r in data['post'].values()]:
            if not r.get("follow"):continue
            print(k,r['title'],r['basis'].split('.')[-1],r['follow'],r.get('loss'),r.get('guard'),r.get('contacts'),r.get('reports'),list(dict.fromkeys(m['action'] for m in r['marks'] if any(j in m['action']for j in ('接续','Released','Damage','Arrived'))))[:5])
if __name__=='__main__':
    how=sys.argv[1]
    keys=p.arms.melee if sys.argv[2]=='all'else sys.argv[2].split(',')
    if how=='result':outcomes(keys)
    else:
        args=list(inventory(keys,sys.argv[3:]or('post','words','ranks')))
        if args:
            print(len(args),'组',*args[:6])
            if how=='fix':p.run(args)
