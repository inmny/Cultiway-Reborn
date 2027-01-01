"""读取正式成品和原始事件，检查镜头每一帧，统一生成题签、对照和未剪辑的完整斗法。"""
import sys
from take import folder,here
import films,replay,continuous
from films import overview,read
films.folder=replay.folder=folder
films.out=folder/'film'
replay.dest=folder/'fights'
continuous.output=folder/'continuous'
for p in (films.out,replay.dest,continuous.output):p.mkdir(exist_ok=True)
keys='body sword maw stones strings crimson'.split()
headings={'tier':'五境同观','mix':'金丹异招','duel':'自主斗法'}
words=dict(cross_strokes='交错',answer_beats='追拍',sweep_arc='横扫',gather_force='聚势',flank_flight='侧袭',
           orbit_release_deep='绕身',pierce_on_damage='贯穿',scale_growth='渐长',intercept_before_release='护阵',
           extend_front='扩势',return_front='回澜',hold_ground='久驻',scale_store='蓄护')
def clips(k,mode):
    group,name=overview()[k]
    volume=read(folder/'catalog/all.json')['volumes'][k]
    source=f'b{group}-{mode}-{k}'
    path=folder/source
    shots=read(path/'proof.json')
    tier=mode=='tier'
    ids=volume['keys'] if tier else [volume['keys'][0]]+[e['key'] for e in volume['variations']]
    for i,(s,ident)in enumerate(zip(shots,ids,strict=True)):
        assert s['ended'] and s['id']==ident and s['tier']==(i if tier else 2) and s['school']==k
        assert any('Released' in f['action'] for f in s['marks']),s['title']
        assert all((path/f"{j:05d}.jpg").exists()for j in range(s['start'],s['frameNo']))
        s['src']=source
        if not tier:
            traits='原式' if i==0 else ' · '.join(words[t]for t in volume['variations'][i-1]['words'])
            if k=='sword' and i>=3:traits+=[' · 衔尾',' · 合围',' · 回斗'][i-3]
            s['label']=s['title']+'   '+traits
            s['variation']=True
    title=next(r['title']for r in volume['forms']if r['level']==4 and not r['extra'])
    films.compose(k,mode,shots,name,group,title)

def join():
    for mode in ('tier','mix'):
        parts=[]
        for k in keys:
            row=read(films.out/(k+'-'+mode+'.json'))
            parts.append((films.out/row['video'],row['frames'],row['school']+' · '+row['great']))
        continuous.join(headings[mode],parts)
    films_list=[]
    for tag in (here/'lineup.txt').read_text().split():
        part=read(replay.dest/(tag+'.cut'))
        films_list.append((replay.dest/part['video'],part['frames'],part['title']))
    continuous.join(headings['duel'],films_list)
if __name__=='__main__':
    for arg in sys.argv[1:]:
        if arg=='join':join()
        elif arg=='duel':replay.render((here/'lineup.txt').read_text().split())
        elif arg.startswith('duel-'):replay.render([arg])
        else:
            for k in (keys if arg=='all' else [arg.split('-')[0]]):
                for mode in ([arg.split('-')[1]]if '-'in arg else ['tier','mix']):clips(k,mode)
