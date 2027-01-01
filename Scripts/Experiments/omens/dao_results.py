"""用登记、收据与前后状态做交叉校验，再从同一份输出生成检索页。"""
import json,csv,collections
from pathlib import Path

root=Path(__file__).resolve().parents[3]
d=root/'artifacts/complete'
out=d/'film'
read=lambda f:json.loads(f.read_text())
load=lambda tag:read(d/(tag+'.log'))['result']['Result']
books=read(d/'checks/books.json')
curr=read(d/'restore/catalog.json')
prev=read(root/'artifacts/second/catalog.json')
base={r['key']:r for r in curr}
assert len(set(r['name'] for r in curr))==len(curr)==len(base)
assert all(base[x['key']]==x for x in prev)
fresh=set(base)-{r['key'] for r in prev}
groups=read(d/'lineage/classes.json')
common=[['v4.'+k for k in row]for row in groups['common']]
paths=[[b['steps'][0]['id'],b['finish'],*b['related']]for b in books]
scope=set().union(*common,*paths)
assert fresh<=scope<=base.keys() and scope==set(groups['branchSet'])
assert all(not (set(s['id'] for s in b['steps'][1:])&scope)for b in books)
names='金行 木行 水行 火行 土行 雷道 风道 冰道 毒道 阴道 阳道 空间 时间 混沌'.split()
kinds='聚气吐纳 灵力外放 护体 御空身法 隐匿探查 操物摄取 封禁控制 驱散净化 疗伤恢复 日常行道 传讯感应 代价禁术'.split()
index=dict(zip(names+kinds,paths+common))
locale=dict(x[:2]for x in csv.reader(open(root/'Locales/basic_spells/skill_v4.csv'))if len(x)>=2)
meaning={v:locale.get(k+'.Use','')for k,v in locale.items()if not k.endswith('.Use')}
report={}
tapes={}
for tag in ['walk_2','ward_2','strike_2','work_2','mix_2',*('compare_'+str(i) for i in range(5))]:
    r=load(tag)
    assert not r['failed'],r
    rows=read(d/tag/'proof.json');tapes[tag]=rows
    assert len(rows)==r['keys'] and all(x['ok'] and x['ended'] for x in rows)
    if tag in ['walk_2','ward_2','strike_2','work_2']:report.update({x['key']:x for x in rows})
assert set(report)=={k[3:] for k in fresh}|{'dry'}
def got(key,term):return any(term in x for x in report[key]['marks'])
for k in 'split_mail thunder_finger fulgur_net sinkhole wind_eye ice_cell caustic grave_wind soul_snare solar_flare exorcise sever'.split():
    assert got(k,'Damage') and report[k]['lost']>0,k
for k in 'sense sever exorcise venom_brew leach'.split():assert got(k,'StatusCleared'),k
for k in 'gold_mail borrow_hour veil_mist heart_fire leach message venom_brew earth_pass storm_pass fire_pass'.split():assert got(k,'StatusApplied'),k
for k in 'wood_pass earth_pass fire_pass storm_pass ride_gale'.split():assert abs(report[k]['moved']-3.5)<.05,k
assert got('wood_pass','Healed') and got('sinkhole','Pulled') and got('wind_eye','Arrived')
assert got('cold_mirror','Reflected') and got('cold_mirror','TileBatch') and report['cold_mirror']['selfLost']==0
assert report['blood_oath']['cost']<0 and report['blood_oath']['selfLost']>0 and report['heart_fire']['selfLost']>0
assert report['leach']['toxin'] and not report['leach']['host'] and report['message']['rally']
assert report['exchange']['moved']==5 and report['exchange']['target']==5 and report['transplant']['target']>0
assert (report['draw_metal']['sender'],report['draw_metal']['receiver'])==(1,0)
assert (report['fetch']['sender'],report['fetch']['receiver'])==(0,1)
assert report['divert']['dest']=='shallow_waters' and report['move_rock']['dest']=='hills'
assert report['dry']['cost']==0 and report['dry']['dest']=='soil_low'
assert report['breath']['clean']<1000<report['dissolve']['clean']
assert report['purify']['dirty']<60 and report['meld']['dirty']<60 and report['meld']['clean']>1000
assert len(tapes['mix_2'])==5 and all(x['lost']>0 for x in tapes['mix_2'])
chapters={n:read(out/(n+'.json'))for n in ['arms','body','work','evolve']}
shots={x:[k,t] for k,rows in chapters.items()for t,a,b in rows for x in [a,b]}
shots['裂甲锥']=['arms',0]
entries=[]
for k,r in base.items():
    title=r['name']
    groupsHere=[i for i,list_ in index.items()if k in list_]
    if k in fresh:assert meaning[title] and title in shots,title
    entries.append([title,k,groupsHere,len(r['traits']),r['cost'],meaning.get(title,''),shots.get(title)])
tests={}
for key in ['checks','lineage','restore','threads','scene','custody','objects']:
    info=load(key)
    if isinstance(info,dict):
        assert 'error' not in info,info
        info.pop('dir',None)
    tests[key]=info
duels={}
for tag in ['duel','finale']:
    x=read(d/tag/'duel.json');x.pop('dir',None)
    duels[tag]=x
    print(tag,x['frameNo'],x['elapsed'],x['fallen'],len(x['actions']),x['sample'][-1])
details={'catalog':curr,'tests':tests,'records':tapes,'duels':duels,'books':books,'scope':index}
(out/'verify.json').write_text(json.dumps(details,ensure_ascii=False))
nav={'chapters':chapters,'entries':sorted(entries,key=lambda r:(not r[6],not r[2],r[0])),'names':list(index)}
(out/'index.html').write_text(Path(__file__).with_name('dao_complete.template').read_text().replace('@@DATA@@',json.dumps(nav,ensure_ascii=False)))
print(len(curr),len(fresh),len(scope),len(set().union(*paths)),len(set().union(*common)))
