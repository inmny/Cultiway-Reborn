"""以登记目录、实机回执和成片时间码生成卷册目录。"""
from pathlib import Path
import csv,json,sys
root=Path(__file__).resolve().parents[3]
adverse='--adverse' in sys.argv
rites='--rites' in sys.argv
four=rites or adverse
count_books=4 if four else 7
d=root/('artifacts/fifth' if adverse else 'artifacts/fourth' if rites else 'artifacts/third')
out=d/'film'
read=lambda f:json.loads(f.read_text())
catalog=read(d/'catalog/catalog.json')
old=read(root/('artifacts/fourth/catalog/catalog.json' if adverse else 'artifacts/third/catalog/catalog.json' if rites else 'artifacts/complete/restore/catalog.json'))
shelf={x['key']:x for x in catalog}
assert len(shelf)==len(catalog)==len({x['name']for x in catalog})
assert all(shelf[r['key']]==r for r in old)
new=set(shelf)-{r['key']for r in old}
texts=dict(x[:2]for x in csv.reader(open(root/'Locales/basic_spells/skill_v4.csv'))if len(x)>=2)
books=read(d/'check/books.json')
lessons=read(d/'natural/natural.json')
assert len(books)==count_books and all(x['gained']==[1,2,3,4] for x in lessons)
scope=set()
for i,b in enumerate(books):
    ids=[b['steps'][0]['id'],b['finish'],*b['related']]
    scope.update(ids)
    b['existing']=[shelf[k]['name']for k in ids if k not in new]
    b['more']=[(shelf[k]['name'],texts['Cultiway.SkillV4.'+k[3:]+'.Use'],len(shelf[k]['traits']))for k in ids if k in new]
    assert len(b['more'])==(8-len(b['existing']) if four else 5)
assert new<=scope
def test(key):
    x=read(d/(key+'.log'))['result']['Result']
    if isinstance(x,dict):
        assert 'error' not in x and not x.get('failures'),key
        x.pop('dir',None)
    return x
checks={k:test(k) for k in ('catalog','check','threads','ink','scene','custody','cases')}
if adverse:
    checks.update({k:test(k) for k in ('life','keep','short','flight','reap')})
    proof={k:read(d/k/'proof.json') for k in ('cases','life')}
    assert len(new)==len(scope)==32
    assert all(not checks[k]['failed'] and len(proof[k])==12 for k in proof)
    results={r['key']:r for batch in proof.values() for r in batch}
    assert set(results)=={k for b in books for k in b['related']}
    assert all(r['ended'] and any('Released' in y for y in r['marks']) for r in results.values())
    keep=checks['keep']; flight=checks['flight']
    assert len(keep['result'])==4 and all(r['ready'] and not r['accepted'] and r['cost']==0 for r in keep['result'])
    assert keep['hurt']>0 and keep['overflow']>0 and keep['after']==keep['empty']==0
    assert flight['captured'] and flight['resumed'] and flight['finished'] and any('Damage' in m for m in flight['marks'])
    assert flight['before']-flight['paid']==2 and flight['after']==flight['paid']
    assert checks['custody']['Stomach']==0 and 0<checks['short']['Stomach']<7
    assert all(len({r['expected']for r in checks['custody']['split']if r['count']==n})==1 for n in (10**6,10**8))
    assert len({(r['positions'],r['paths'],r['checks']) for r in checks['threads']})==1
    assert results['v4.eat_relic']['relicLeft']==3 and results['v4.eat_flame']['after']>0
    assert results['v4.eat_hill']['before']>0 and results['v4.eat_hill']['after']==0 and results['v4.eat_hill']['lost']>0 and results['v4.gather_malice']['guard']==0
    proof['reap']=read(d/'reap/proof.json')
    assert proof['reap'][0]['pending']>0 and proof['reap'][0]['after']>0
    assert results['v4.reverse_lot']['lost']>0 and results['v4.carry_doom']['shared']==4
    assert results['v4.pass_doom']['otherDebt']==5 and results['v4.take_luck']['otherLuck']==-4
elif rites:
    checks.update({k:test(k) for k in ('life','keep','host','flight')})
    proof={k:read(d/k/'proof.json') for k in ('cases','life')}
    assert len(new)==30 and len(scope)==32
    assert all(r['ready'] and not r['accepted'] and r['cost']==0 for r in checks['keep']['defeat'])
    host=checks['host']; flight=checks['flight']
    assert checks['keep']['after']==checks['keep']['vessel']
    assert all(len({row['expected'] for row in checks['custody']['split'] if row['count']==n})==1 for n in (10**6,10**8))
    assert len({(r['positions'],r['paths'],r['checks']) for r in checks['threads']})==1
    assert len(set(host['souls']))==len(set(host['sources']))==host['removed']==host['received']==2 and host['uses']==[1,1]
    assert flight['captured'] and flight['resumed'] and flight['finished']
    assert flight['before']==1 and flight['after']==flight['paid']==0 and any('Damage' in m for m in flight['marks'])
    for k in proof:
        assert not checks[k]['failed'] and len(proof[k])==12
        assert all(x['ended'] and any('Released' in y for y in x['marks']) for x in proof[k])
    results={r['key']:r for batch in proof.values() for r in batch}
    assert set(results)=={k for b in books for k in b['related']}
    for k in ('v4.raise_dead','v4.feed_gu'):
        r=results[k]
        assert r['remaining']==r['lot']-1 and not r['former'] and r['current'] and r['cost']==8
    assert results['v4.corpse_burst']['former'] and not results['v4.corpse_burst']['current']
    for k in ('v4.stitch_dead','v4.life_gu'):
        r=results[k]
        assert r['after']>r['startStock'] and r['former']==r['current']
else:
    proof={k:read(d/k/'proof.json')for k in ('gates','force','cases')}
    assert all(r['ready'] and r['denied'] and r['cost']==0 for r in proof['gates']['result'])
    day,night=proof['gates']['timeRows']
    assert day['distance']<.01 and night['distance']>1
    brake,lift,copy,miss=proof['force']
    assert any('Braked' in x for x in brake['marks']) and lift['top']>.1 and copy['gone']
    assert not any('接续' in x for x in miss['marks'])
    assert all(x['ended'] for x in proof['force'])
    assert len(proof['cases'])==21
    assert all(x['ended'] and any('Released' in y for y in x['facts']) for x in proof['cases'])
    assert proof['cases'][0]['growth']>0
assert len({r['id'] for b in books for r in b['steps']})==count_books*5
chapters={k:read(out/(k+'.json'))for k in ['tier','mix',*('g'+str(i)for i in range(5))]}
ratings={}
for prefix,count in [('g',5),('v',count_books)]:
    for i in range(count):
        tag=prefix+str(i);tape=read(d/tag/'proof.json')
        assert len({r['skill'] for r in tape})==len(tape)
        assert len(tape)==(count_books if prefix=='g' else 6)
        assert all(r['ended']and r['released'] for r in tape)
        if prefix=='g':
            for j,r in enumerate(tape):
                assert r['hits']>0 and r['weight']>0 and r['skill']==books[j]['steps'][i]['id']
                if i>2:assert any('接续受理' in f for f in r['follow'])
        else:assert len(set(r['skill']for r in tape))==6
        proof[tag]=tape
        ratings[tag]=[[r['parts'],r['cost'],r['hits'],sum(1 for x in r['timeline']if '接续受理' in x['action'])]+([f"{r['reserve']:g} → {r['after']:.2f}"] if four else [])for r in tape]
duels={}
titles={entry['id']:entry['title'] for b in books for entry in b['steps']}
titles.update({r['key']:r['name']for r in catalog})
for key in (['duel','plain','long','veil'] if four else ['duel','plain']):
    x=read(d/key/'duel.json');x.pop('dir',None)
    proof[key]={'recording':x,'events':read(d/key/'events.json')}
    print(key,x['fallen'],len(x['actions']),x['elapsed'],x['sample'][-1])
    duels[key]={'time':round(x['elapsed'],2),'turns':[[round(a['t'],2),int(a['actor']!=x['left']),titles.get(a['Definition'],'法宝出手')]for a in x['actions']],'hp':[[s['t'],s['left'],s['right']]for s in x['sample']]}
    if adverse:
        catches=[r for r in proof[key]['events'] if 'Intercepted' in r['Phase']]
        duels[key]['stops']=[r['t'] for r in catches if any(a['Id']==r['Id'] and a['Definition']=='v4.eat_spell' for a in x['actions'])]
data=dict(adverse=adverse,rites=rites,books=books,ratings=ratings,chapters=chapters,duels=duels)
(out/'proof.json').write_text(json.dumps(dict(records=proof,catalog=catalog,checks=checks,learning=lessons,books=books),ensure_ascii=False))
page=Path(__file__).with_name('sect.template').read_text()
if adverse:
    page=page.replace('仙道七脉','煞、吞天、天魔与劫运').replace('okynbcthwquisfi5v2l3cdlovq','4rkp54ngj46tdethepgl773d3e').replace('第二卷 · 通用仙术与天地诸法','第四卷 · 血魂尸蛊')
    page=page.replace('七卷共用 71 门原术，新增 35 门。','第五卷 · 新增 32 门原术，四脉各有一门化神巨相。')
    page=page.replace('装备、城邑归属','运转中的功法、护煞、气运').replace('七名','四名').replace('七卷 35','四卷 20').replace('另测体修入册 720 天','另测吞天修士入册 4 天和 720 天').replace('2112','1440')
    page=page.replace('<th>接续</th>','<th>接续</th><th>出手前后</th>').replace('数字取自本次实战回执。','末列分别是护煞、腹中积蓄、杂障、个人气运的开场和收势实测值，含当地时日内自然变化。')
    page=page.replace('<h3>原有旁通术</h3><p id="old"></p>','<p id="old" hidden></p>')
    page=page.replace('<a href="proof.json"', '''<p>另在读档后核实四种依托失效与阵中续飞。煞道满仓时不再收取，空仓引煞后跳过四个当地日，炼成四份护煞。吞天修士实测先吞灵、再吞山，失去十四点气血。另以预置积蓄核对读档后的冲突与过量反噬。劫运试验使用真实亲授担保，师徒当面替劫，弟子的十点厄债有六点转至师父。</p>
<a href="proof.json"''')
elif rites:
    page=page.replace('仙道七脉','魔道四脉').replace('okynbcthwquisfi5v2l3cdlovq','wgmj6c2aekgafjfc3oe5gdgmo4').replace('第二卷 · 通用仙术与天地诸法','第三卷 · 仙道七脉')
    page=page.replace('七卷共用 71 门原术，新增 35 门。','四脉共 32 门原术，新增 30 门，沿用血河术与御魂诀。')
    page=page.replace('装备、城邑归属','装备、真血、寄念、尸仆或本命蛊').replace('七名','四名').replace('七卷 35','四卷 20').replace('另测体修','另测血修').replace('2112','1920')
    page=page.replace('<a href="proof.json"', '''<p>四种依托在读档后分别测试真血不足、魂幡易主、尸仆离远和活契解除，均未扣灵。试验重新启用原幡后才测试易主。另将金丹阴箭存于半空，重载后余箭继续命中，寄念余量保持为零。</p>
<p>双幡试验中，两面幡各由不同的故人留下两次寄念。万鬼噬身唤来两位战魂，各幡余一次，两魂随后退场。起尸消耗整具遗骸，育蛊从同一批四份原料中用去一份。</p>
<a href="proof.json"''')
    page=page.replace('<th>接续</th>','<th>接续</th><th>依托余量</th>').replace('数字取自本次实战回执。','余量为起手至收势的实测值，含期间恢复。血道看真血，魂道看寄念次数，尸蛊看灵仆气血。')
(out/'index.html').write_text(page.replace('@@DATA@@',json.dumps(data,ensure_ascii=False)))
print('原术',len(scope),'新增',len(new),'旧术',len(old),'全库',len(catalog))
