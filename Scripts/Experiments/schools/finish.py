"""每个原术分别检查五境和两组成品。变体题签只取编译所用的词条。同一条金丹原片作为两组的共同参照。"""
import csv,sys,json
from copy import deepcopy
from shoot import folder,here,schools
import films,replay,continuous
from films import overview,read,root
films.folder=replay.folder=folder
films.out=folder/'film'
replay.dest=folder/'fights'
continuous.output=folder/'continuous'
for p in (films.out,replay.dest,continuous.output):p.mkdir(exist_ok=True)
lookup=dict(swift_hand='抢先',full_breath='蓄息',cross_strokes='交错',answer_beats='追拍',sweep_arc='横扫',
            gather_force='聚势',scale_store='蓄护',scale_growth='渐长',scale_intake='纳灵',flank_flight='侧袭',
            extend_front='扩势',return_front='回澜',hold_ground='久驻',pierce_on_damage='贯穿')
catalog=read(folder/'catalog/all.json')
def codes():
    for k in schools:
        for j,basis in enumerate(catalog['volumes'][k]['lessons']):
            yield k,j,basis
def collect():
    latest={}
    for f in sorted(folder.glob('take-*/proof.json'),key=lambda p:p.stat().st_mtime):
        r=read(f)
        for s in r:
            s['src']=f.parent.name
            latest.setdefault(s['basis'],{})[s['sample']]=s
    return latest
def series(basis,book):
    desc=catalog['originals'][basis]
    shots=[book.get(i)for i in range(7)]
    if not all(shots):return '缺少 '+str([i for i,x in enumerate(shots) if not x])
    for i,s in enumerate(shots):
        if not s['ended'] or not any('Released'in e['action']for e in s['marks']):return '未完成 '+str(i)
        assert s['tier']==(i if i<5 else 2) and s['basis']==basis
        assert (s['id']==basis)==(i<5)
        assert bool(s['words'])==(i>=5)
        assert all(w in desc['traits'] for w in s['words'])
    assert shots[5]['id']!=shots[6]['id']
    return shots
def render(only=None):
    captured=collect()
    for k,j,basis in codes():
        if only and k not in only and basis[3:]not in only:continue
        group,name=overview()[k]
        book=captured.get(basis,{})
        rows=series(basis,book)
        if isinstance(rows,str):
            if book:print(basis,rows,flush=True)
            continue
        great=catalog['originals'][basis]['title']
        for mode,samples in [('tier',rows[:5]),('mix',[rows[2],rows[5],rows[6]])]:
            proof=films.out/(basis[3:]+'-'+mode+'.json')
            if proof.exists() and all(proof.stat().st_mtime>(folder/s['src']/'proof.json').stat().st_mtime for s in samples):continue
            sequence=deepcopy(samples)
            for i,s in enumerate(sequence):
                assert all((folder/s['src']/f"{j:05d}.jpg").exists() for j in range(s['start'],s['frameNo']))
                if mode=='mix':
                    s['variation']=True
                    s['label']=great+' · 原式' if i==0 else ' · '.join(lookup[w]for w in s['words'])
            films.compose(basis[3:],mode,sequence,name,group,great)
def duels(tags):
    for tag in tags:
        d=read(folder/tag/'duel.json')
        bonus=tag in (here/'retreat.txt').read_text().split()
        truce=tag in (here/'truce.txt').read_text().split()
        if not d['fallen'] and not (bonus or truce): print('未分胜负',tag);continue
        for p in d['learned']:
            v=catalog['volumes'][p['school']]
            expected=set(v['lessons']+[x['id']for x in v['forms']]+[x['key']for x in v['variations']])
            assert set(p['verified'])==expected<=set(p['skills']),tag
        if bonus or truce:
            r=replay.compile_take(tag,replay.atlas(),disengaged=bonus,truce=truce)
            r['title']+=' · 停手' if truce else ' · 脱战'
            (replay.dest/(tag+'.cut')).write_text(json.dumps(r,ensure_ascii=False))
        else:replay.render([tag])
def survey():
    # 每行题签都以实际出手的原术为准。近身和远程各按原术镜头取景。
    shots=collect()
    chunks=[]
    for k in schools:
        stage,name=overview()[k]
        book=catalog['volumes'][k]['lessons']
        count=(len(book)+4)//5
        for i in range(count):
            first=i*len(book)//count
            end=(i+1)*len(book)//count
            sample=[deepcopy(shots[id][2])for id in book[first:end]]
            ident=k+str(i)
            title=f"第 {first+1} 至 {end} 式"
            films.compose(ident,'basis',sample,name,stage,title,'金丹原式   ·   依射程取景')
            meta=read(films.out/(ident+'-basis.json'))
            chunks.append((films.out/meta['video'],meta['frames'],name+' · '+title))
    continuous.join('六十五式',chunks)

def groups():
    survey()
    for mode,title in [('tier','六门五境'),('mix','金丹异招')]:
        chunks=[]
        for k,j,basis in codes():
            meta=read(films.out/(basis[3:]+'-'+mode+'.json'))
            chunks.append((films.out/meta['video'],meta['frames'],meta['school']+' · '+meta['great']))
        assert len(chunks)==65
        continuous.join(title,chunks)

def matches():
    encounters=[]
    for tag in (here/'lineup.txt').read_text().split():
        meta=read(replay.dest/(tag+'.cut'))
        encounters.append((replay.dest/meta['video'],meta['frames'],meta['title']))
    continuous.join('全谱斗法',encounters)
if __name__=='__main__':
    args=sys.argv[1:]
    if args==['join']:
        groups();matches()
    elif args==['groups']:groups()
    elif args==['matches']:matches()
    elif args and args[0]=='duel':duels(args[1:]or(here/'lineup.txt').read_text().split())
    else:render(args)
