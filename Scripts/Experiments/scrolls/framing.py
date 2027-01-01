"""按原术、成品和场景统一镜位。放大后的构筑和高举的巨相需要较高的上沿。
站位用原登记距离，绝不随镜头变化。"""
import sys
from collections import defaultdict

# 逐镜边缘检查后的全景。每组第一位是正传的共同镜头，离体等分的主术镜头仍可独立。
chapters={
 'sabre':(13.21,.63),'tempter':(13.22,.61),'beasts':(13.37,.71),'tea':(13.24,.68),
 'ossuary':(10.47,1.04),'balance':(11.81,1.28),
 'fang':(10.91,2.79),'tails':(9.87,2.33),'talon':(9.71,2.51),'plume':(10.21,2.61),
 'antler':(9.37,2.49),'hide':(9.83,2.79),'moonfox':(9.91,2.21),'sunbird':(10.33,2.96),'flood':(10.26,2.81),
 'landscape':(10.27,2.23),'garden':(11.66,3.27),'doll':(10.71,2.63),'mandate':(9.37,2.56),
 'pulp':(11.69,4.71),'script':(9.86,2.51),'kitchen':(10.83,2.61),'hostility':(9.73,2.49),'seal':(9.31,2.21),
 'mind':(9.17,2.41),'altar':(9.17,2.26),'forge':(9.17,2.31),'smelt':(9.76,2.51),
 'array':(9.57,2.51),'loom':(9.91,2.71),'hive':(9.41,2.17),'elixir':(9.87,2.34),
 'elements':(10.41,1.83),'evocation':(10.38,1.79),'defence':(10.76,1.92),'summoning':(10.64,1.97),
 'necromancy':(10.91,2.27),'alteration':(10.64,2.26),'telepathy':(13.23,.71),'arcana':(11.07,2.41),
 'vitality':(12.69,.64),'company':(10.33,2.17)}
# 词条可以使主线的最远一段超出原式。只对同屏比较的一组取共同范围。
series={'sabre':(16.71,.77),'tempter':(17.01,.65),'seal':(11.39,1.21),
    'kitchen':(13.48,1.01),'balance':(13.57,.81),'convoy':(8.93,2.16)}
branches={('body',19):(11.66,.77)}
wide={
 ('plume',1):(11.41,.77),('defence',2):(9.74,3.96),
 ('fang',7):(12.94,1.67),('talon',7):(15.97,6.3),('plume',7):(14.79,4.31),('antler',7):(14.13,3.79),
 ('tails',7):(13.65,2.49),('hide',4):(13.55,6.31),('hide',7):(12.57,2.47),
 ('moonfox',7):(12.97,1.26),('sunbird',7):(10.19,2.63),('flood',7):(11.67,1.27),
 ('vow',7):(12.91,3.37),('garden',7):(14.86,5.79),('landscape',1):(14.57,6.49),('landscape',7):(11.69,2.3),
 ('doll',7):(13.79,4.31),('convoy',6):(12.17,5.41),('loom',2):(12.27,4.57),('array',4):(11.91,4.71),
 ('kitchen',7):(12.37,4.31),('mandate',4):(11.93,4.37),('mandate',5):(12.73,4.91),
 ('script',2):(10.77,3.79),('astral',5):(11.1,1.36),('astral',7):(10.31,3.57),('mind',7):(10.91,3.74),
 ('elixir',2):(12.36,5.86),('elixir',3):(10.67,1.37),('elixir',7):(12.23,3.79),('sap',7):(12.79,4.51),
 ('seal',3):(11.34,4.11),('wine',7):(12.81,1.54),('forge',7):(11.63,3.7),
 ('array',1):(11.91,4.61),
 ('sabre',5):(11.66,.63),('sabre',4):(9.57,2.33),('sabre',6):(9.79,2.47),('vitality',8):(11.87,2.69)}
# 外放波在扩势时能走满一圈。镜头按同组最远的一拍留白，脚点和距离仍沿用原来的演武数据。
waves={
 'sabre':(0,9,19),'tempter':(0,),'vow':(2,12),'reverie':(4,12),'rebirth':(5,13),
 'script':(1,12),'forge':(4,13),'seal':(6,13),'beasts':(0,),'tea':(0,4,12),'smelt':(5,12),
 'fang':(4,5),'flood':(1,3,6,12),'moonfox':(4,5,12,13),'sunbird':(4,),
 'evocation':(2,4,17,18),'defence':(5,18),'alteration':(4,17),'telepathy':(0,2),
 'vitality':(0,2,18),'company':(7,18)}
# 金丹起近身首击有余劲，最低境的试招也沿用同一个镜位。
sweeps='sabre ossuary balance forge kitchen wine loom convoy'.split()
large='array loom landscape doll hive garden elixir kitchen smelt wine balance sap antler mandate astral talon fang plume hide tails flood moonfox sunbird'.split()
def view(k,basis,j,n,scale,slot,record,present):
    """同一试验的原始输入位置不变。镜头与起手距离分别落在回执里。"""
    form=slot=='tier' or slot.startswith('form')
    if slot=='tier' or slot=='opening':
        return series.get(k,chapters.get(k,(scale,1.06)))
    # 元婴后横斩的聚势还会放宽实击余锋，不能按起手的手程裁掉这一段。
    if scale==4.69 and form and k in sweeps:
        return (10.61,.91) if basis=='v4.cut_thread' else (8.51,.83)
    # 旁支独立取景，留出高阶肩劲的远端。
    if form and (k,j)in branches:return branches[k,j]
    if k=='tempter' and j==13:return (7.49,.16)
    if k=='talon' and j==13:return (12.84,4.61)
    if k=='sky' and j in (4,13):return (11.95,4.13)
    if j in waves.get(k,()):return (11.67,.63)
    if scale==4.69 and k in sweeps:return (7.02,.49)
    if form:
        if scale==4.69:return (9.72,2.34)
        if k in chapters:return chapters[k]
        if k in ('convoy','balance','tea','elixir','ossuary','wine','rebirth'):return (9.29,2.07)
        return scale,1.06
    if (k,j)in wide:return wide[k,j]
    if record['body']=='ScreenShape' and (present>=11 or k in large):
        return 11.71,4.23
    if record['body']=='PlacedArt' and record['size']>=2.45 and (present>=11 or k in large):
        if present>=11 and record['size']>=3.2:return (17.95,.97)
        return (13.79,1.39)if present>=11 else(10.73,1.38)
    return scale,1.06
def variants(expected,found):
    return abs(float(found.get("camera",found.get("scale",0)))-expected[0])>.017 or abs(float(found.get("rise",1.06))-expected[1])>.014

def changes(keys,modes):
    import audit
    p=audit.p
    source=p.catalog()
    old=p.archive() if 'pre'in modes else source
    read,_=audit.load()
    for k in keys:
        if k in p.arms.melee:continue
        for mode in modes:
            if mode=='opening':
                current=source['volumes'][k]
                base=current['forms'][0]['basis']
                j=len(current['lessons'])
                expected=p.focus(k,'tier',base,j)[1:]
                existing=read.get((mode,k,j,0,'')) or read.get(('ranks',k,current['lessons'].index(base),0,''))
                if not existing or variants(expected,existing[1]):yield mode+'-'+k
                continue
            needs=set()
            for slot,tier,base,j,w in p.seq(k,mode,old if mode=='pre' else source):
                args=(mode,k,j,tier,w)
                value=read.get(args)
                expected=p.focus(k,slot,base,j)[1:]
                if value and not variants(expected,value[1]):continue
                needs.add(j)
            # 桥梁会留下实物，医案会记住伤者。只重开缺的那一格，避免已拍过的成品提前改变下一格。
            if mode in ('ranks','words') and needs:
                for j in sorted(needs.copy()):
                    take=[]
                    for slot,tier,base,n,w in p.seq(k,mode,source):
                        if n!=j:continue
                        got=read.get((mode,k,n,tier,w))
                        if got and not variants(p.focus(k,slot,base,j)[1:],got[1]):continue
                        suffix='w'+str(p.variants(source['originals'][base]).index(w.split(','))) if mode=='words' else 't'+str(tier)
                        take.append(f'{mode}-{k}-{j}-{suffix}')
                    if len(take)==1 or audit.takes.separate_lesson(source['volumes'][k]['lessons'][j],mode):
                        needs.remove(j)
                        yield from take
            if needs:
                step=3 if mode=='ranks'else 7 if mode=='words'else 10
                for i in range(0,len(needs),step):
                    yield '-'.join([mode,k,*map(str,sorted(needs)[i:i+step])])

if __name__=='__main__':
    import audit
    pending=list(changes(audit.takes.archive(sys.argv[2]),sys.argv[3:]or('post','ranks','words')))
    print(len(pending),'组',*pending[:9])
    if sys.argv[1]=='fix':audit.p.run(pending)
