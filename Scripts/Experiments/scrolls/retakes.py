"""为不同版画稿使用相同试招顺序。村镇、过火、农田与长屏各自重开地图，避免上一个场景的实物留在镜头里。"""
import sys
import appendix as a
import extra_reels as r

tile_changes=[23,25,30,50,58,60,66,73,76,77,91,93,104,110,111,112,113,114,115,117,118,119,120,123,124,145,146,147,150,161,162,163]
tile_changes=sorted(set(tile_changes+[1,3,6,7,8,12,24,48,67,102,122,130,131,133,137,140,141,148,152]))
hand_changes=[3,8,17,45,46]
separate={25,34,49,50,65,76,93,94,95,110,117,124,145,162}
def repeat(kind,code,j):
    yield from (f'{kind}-{code}-{j}-{g}' for g in ('w0','w1')if kind=='words')
    if kind=='ranks':
        for n in [0,1,3,4]:yield f'{kind}-{code}-{j}-t{n}'
    elif kind!='words':yield f'{kind}-{code}-{j}'
def plans(kind,group,request):
    batch=[]
    limit=1 if group!='tile' else {'ranks':3,'words':5}.get(kind,10)
    def release():
        if batch:
            yield '-'.join((kind,group,*batch))
            batch.clear()
    for j in request:
        if (group=='tile' and j in separate) or (group=='hand' and j in (8,17) and kind=='ranks'):
            yield from release()
            yield from repeat(kind,group,j)
        else:
            batch.append(str(j))
            if len(batch)==limit:yield from release()
    yield from release()
def groups(action,kinds):
    for kind in kinds:
        for group,roster in a.banks().items():
            if action=='tweaks':
                shots={'hand':hand_changes,'tile':tile_changes}.get(group,())
            else:
                if group=='rivers' and kind not in ('pre','post'):continue
                shots=range(len(roster))
            yield from plans(kind,group,shots)
if __name__=='__main__':
    args=sys.argv[1:]
    shots=list(groups(args[0],args[1:]))
    print('实机试招',len(shots),'组',*shots[:5])
    a.p.record.script=a.testbed
    if args[0] in ('all','tweaks'):a.p.run(shots)
