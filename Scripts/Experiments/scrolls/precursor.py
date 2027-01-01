"""六脉的原式已在上一轮定稿。本次重新实授、收取负担、对齐镜位，复验共同框架的后续改变。"""
import collections,sys
import returning,framing
from returning import audit,p
import reels
first=p.script

def enable():
    returning.enable()
    # 与前录共享取材和来箭。范围按同组最远一拍和真实接续留出余地。
    p.fields.short.update('cross_blades back_blade iron_shoulder stone_lift reverse_elbow flame_elbow'.split())
    for k,jj,camera,up in [
        ('sword',[0,16],9.28,2.35),('sword',[12],11.11,.87),('sword',[6],8.37,1.19),('sword',[5,8],7.73,.91),
        ('sword',[7],12.74,6.45),('body',[0,3,5,9,13],8.04,.83),('body',[2,14],10.56,3.47),
        ('body',[7,12],10.91,1.71),('body',[8],15.81,.64),('strings',[0,1,2,4,7],13.63,.59),('strings',[8],11.59,.72),
        ('stones',[0,1,2,3,4,6],10.88,2.13),('stones',[7],13.01,.73),('stones',[5],12.41,3.59),
        ('maw',[0,2],9.49,.96),('maw',[7],14.84,.69),
        ('crimson',[0],9.3,1.39),('crimson',[7],9.85,2.59)
    ]:
        framing.wide.update({(k,j):(camera,up) for j in jj})
    p.record.script=script
def script(tag):
    mode,k,*ids=tag.split('-')
    base=first(tag)
    if mode=='opening':return base
    return reels.prepare(base)

def missing(modes,keys,allshots=False):
    new=p.catalog()
    old=p.archive() if 'pre'in modes else new
    seen,_=audit.load()
    for mode in modes:
        for k in keys:
            one=old if mode=='pre'else new
            roster=one['volumes'][k]['lessons']
            wanted=collections.defaultdict(list)
            for slot,t,base,j,w in p.seq(k,mode,one):
                if j>=len(roster) and mode!='opening':continue
                value=seen.get((mode,k,j,t,w))
                if not allshots and value and not framing.variants(p.focus(k,slot,base,j)[1:],value[1]):continue
                wanted[j].append((t,w))
            if mode=='opening':
                if wanted:yield f'{mode}-{k}'
                continue
            amount={'ranks':2,'words':4}.get(mode,8)
            group=[]
            for j,picks in wanted.items():
                if len(picks)==1 and mode in ('ranks','words'):
                    t,w=picks[0]
                    if mode=='words':n='w'+str(p.variants(new['originals'][roster[j]]).index(w.split(',')))
                    else:n='t'+str(t)
                    yield f'{mode}-{k}-{j}-{n}'
                    continue
                group.append(str(j))
                if len(group)==amount:
                    yield '-'.join([mode,k,*group]);group=[]
            if group:yield '-'.join([mode,k,*group])

if __name__=='__main__':
    enable()
    task,modes,*keys=sys.argv[1:]
    if task=='direct':p.run([modes,*keys])
    else:
        shots=list(missing(modes.split(','),keys or p.shoot.schools,task=='take'))
        print(len(shots),'组',*shots[:13])
        if task in ('take','fix'):p.run(shots)
