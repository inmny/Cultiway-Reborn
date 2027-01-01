"""根据实机原片、支付、接触和名册复验结果生成可断网查看的逐术图鉴。"""
import csv,json,shutil,subprocess,sys
from pathlib import Path
from finish import folder,here,schools,read,catalog,overview,films,replay,continuous
from arms import index
from plan import compare
from directory import contents
from films import root

legend={
    'sword':'一剑在手，先看锋从哪里起，再看何时归阵。',
    'body':'一寸短，一寸险。肩、肘、拳、掌和足下各有自己的着力点。',
    'strings':'听松有余韵，骤惊会失拍。看琴音抵达与折回的时刻。',
    'stones':'黑白子逐手收紧。棋阵尚未合拢，或被拔去一子，便有脱身的机会。',
    'crimson':'血随身走，伤处生莲。血箭、血衣和血遁取用同一份真血。',
    'maw':'吞入口中才算所得。灵与石、火与器相冲，贪多会遭反噬。'}
context={
    'body_guard':'护甲已有上限。化神这一格完成起手，没有新增护甲状态。',
    'whet_edge':'先佩一柄已醒灵的剑器。','back_blade':'靶子放在瞄点背后。','sword_guard':'另有一名射手从背后出剑。',
    'eat_spell':'敌手在前，另有一柄飞剑从斜上方来袭。','eat_hill':'先吞灵入腹，在前方备一座无主空丘。','eat_relic':'靶子带有正在运转、确有储灵的器物。',
    'eat_flame':'靶子已着火。','refine_meal':'入腹十一份，施术者留出灵力空缺。',
    'give_stone':'先在靶旁布阵，并让施术者带伤。','stone_swap':'安排一名同门执白。','resonate':'同门带着失拍状态，余韵已尽。',
    'quiet_song':'同门正在虚弱。','broken_string':'琴师备有一拍余韵。','sunder_heart':'手动演示，以一件未锁定的剑器承担代价。'}

def dump(value):
    return json.dumps(value,ensure_ascii=False,separators=(',',':'))
out=folder/'gallery'
out.mkdir(exist_ok=True)
assets={}
def export(path,name=None):
    assert path.is_file() and path.stat().st_size>0,path
    key=name or path.name
    assert key not in assets,key
    assets[key]=str(path)
    return key
def datafile(name,v):
    p=out/name
    p.write_text(dump(v));return export(p)
def actual(key):
    x=read(folder/(key+'.log'))['result']['Result']
    assert 'error' not in x,key
    if type(x)==dict:x.pop('dir',None)
    return x

def feedback(s):
    facts=[m['action'].split(' · ')[0].removeprefix('V4 ')for m in s['marks']]
    result=[]
    for event,label in [('Intercepted','拦截'),('Damage','实伤'),('Healed','疗伤'),('StatusApplied','施加状态'),
                        ('StatusCleared','清除状态'),('Pulled','牵引'),('Arrived','到位'),('Braked','卸力'),
                        ('ObjectContact','实物接触'),('ResourceDrained','支取'),('ResourceRestored','回补'),('TileChanged','改地'),('Ignited','点燃'),('Obstacle','遇阻')]:
        n=facts.count(event)
        if n: result.append(label+(' ×'+str(n) if n>1 else ''))
    return '、'.join(result) or '出手无追加回执'

def make():
    guides=dict(line.split(" ",1)for line in (here/"reading.txt").read_text().splitlines())
    assert len(guides)==65
    master=index(folder)
    assert len(list(compare(master)))==73
    assert not catalog['issues']
    data=dict(schools=[],battles=[])
    evidence={k:actual(k)for k in ('catalog','steel','knaves','brushes','formations','ranges','missed','board','contest','chorus','sky_recipe','flood','silence','pledge')}
    for tag in (here/'checks.txt').read_text().split():
        if tag.startswith('scene-'):
            x=actual(tag)
            assert x['ended'] and x['parked']==0 and x['frozen'] and any(a.startswith('Released')for a in x['phase']),tag
            evidence[tag]=x
    timeline={}
    inventory=[['门路','原术','使用条件和作用','施法入口','起手秒','距离','形体','词条甲','词条乙','可用词条编号','原术编号']]
    seen=set()
    total=0
    for k in schools:
        stage,name=overview()[k]
        lesson=catalog['volumes'][k]
        ledger=read(folder/f'ledger-{stage}-{k}/recalled.json')
        assert ledger['same'] and not any(ledger['diff'].values()) and set(lesson['lessons'])<=set(ledger['verified'])<=set(ledger['after'])
        evidence['ledger-'+k]=ledger
        school=dict(name=name,verse=legend[k],pages=[])
        branch=read(films.out/(k+'-tier.json'))
        clips=branch['clips']
        assert [s['id']for s in clips]==lesson['keys']
        assert [s['tier'] for s in clips]==list(range(5)) and all(s['ended'] for s in clips)
        movie=export(films.out/branch['video'])
        timeline[movie]=branch
        school['branch']=dict(url=movie,labels=[s['caption'] for s in clips],events=[feedback(s)for s in clips],
            paid=[round(s['paid'],1)for s in clips])
        for basis in lesson['lessons']:
            assert basis not in seen
            seen.add(basis)
            v=catalog['originals'][basis]
            assert v['drawn']
            id=basis[3:]
            action='身法与走位' if 'ISpellTravel' in v['interfaces'] else '可参与战斗选招' if 'Combat'in v['channel'] else '世界操作'
            page=dict(title=v['title'],guide=guides[id],note='【'+action+'】'+context.get(id,'')+v['note'])
            for mode in ('tier','mix'):
                rec=read(films.out/(id+'-'+mode+'.json'))
                url=export(films.out/rec['video'])
                clips=rec['clips']
                if mode=='tier':
                    assert [s['tier']for s in clips]==list(range(5))
                    gold=clips[2]
                else:
                    assert [s['tier']for s in clips]==[2]*3 and gold['src']==clips[0]['src'] and gold['start']==clips[0]['start']
                assert all(s['basis']==basis and s['ended'] and any('Released'in m['action']for m in s['marks'])for s in clips)
                page[mode]=dict(url=url,labels=[s['caption']for s in clips],paid=[round(s['net'] if 'SinglePayment' in v['needs'] else s['paid'],1)for s in clips],
                    events=[feedback(s)for s in clips])
                total+=len(clips)-(mode=='mix')
                timeline[url]=rec
            pair=read(films.out/(id+'-pair.json'))
            url=export(films.out/pair['video'])
            assert pair['clips'][1]==clips[0]
            timeline[url]=pair
            page['pair']=dict(url=url,labels=['重制前','重制后'],paid=[round(s['net'] if 'SinglePayment' in v['needs'] else s['paid'],1) for s in pair['clips']],events=[feedback(s)for s in pair['clips']])
            inventory.append([name,v['title'],v['note'],action,v['windup'],v['range'],v['body'],*page['mix']['labels'][1:],'、'.join(v['traits']),basis])
            school['pages'].append(page)
        data['schools'].append(school)
    assert len(seen)==65 and total==455
    for tag in (here/'lineup.txt').read_text().split()+(here/'retreat.txt').read_text().split()+(here/'truce.txt').read_text().split():
        cut=read(replay.dest/(tag+'.cut'))
        movie=export(replay.dest/cut['video'])
        d=read(replay.dest/cut['proof'])
        timeline[movie]=d
        lines=[]
        for member in d['learned']:
            k=member['school']
            volume=catalog['volumes'][k]
            know=set(member['verified'])
            assert set(volume['lessons'])<=know<=set(member['skills'])
            used=list(dict.fromkeys(e['Definition'] for e in d['actions'] if e['actor']==member['actor'] and e['Definition']in know))
            title=overview()[k][1]
            lines.append(f"{title}学全 {len(volume['lessons'])} 门原术，连同进阶共 {len(know)} 招。这场用到 {len(used)} 种本门招式，"+'、'.join(d['titleByKey'][key]for key in used)+'。')
        assert len(d['sample'])==cut['frames']
        if tag in (here/'truce.txt').read_text().split():
            assert not d['fallen'] and cut['title'].endswith('停手')
        elif tag in (here/'retreat.txt').read_text().split():
            assert not d['fallen'] and cut['title'].endswith('脱战')
        else:assert d['fallen']
        data['battles'].append(dict(title=cut['title'],url=movie,lines=lines,
            hint=f"双方开局气血 {d['limit']}　／　全场 {cut['duration']:.2f} 秒　／　开战后自主选招与走位"))
    p=out/'arts.csv'
    with p.open('w',encoding='utf-8-sig',newline='')as f:csv.writer(f).writerows(inventory)
    links=[]
    for mode,title in [('pair','新旧同观'),('stones','棋修八术'),('basis','六十五式'),('tier','六门五境'),('mix','金丹异招'),('branch','进阶与巨相'),('duel','全谱斗法')]:
        path=export(continuous.output/(title+'.mp4'),mode+'.mp4')
        links.append((path,'连播 · '+title))
    links.extend([(export(p),'逐术清单'),(datafile('proof.json',evidence),'实机验证'),(datafile('timeline.json',timeline),'逐招记录')])
    html=(here/'index.template').read_text().replace('__DATA__',dump(data)).replace('__LINKS__',''.join(f'<a href="{url}" target="_blank" rel="noopener">{label} ↗</a>' for url,label in links))
    subprocess.run(['node','--check','-'],input=html.split('<script>')[1].split('</script>')[0],text=True,check=True)
    page=out/'index.html';page.write_text(html)
    (out/'upload.json').write_text(dump(dict(file_path=str(page),files=assets,icon='🎞️',label='诸天万法 · 六脉新形录')))
    (root/'Doc/系统/法术/诸天万法目录.md').write_text(contents(master))
    if len(sys.argv)>1:
        dest=Path(sys.argv[1]).expanduser()
        dest.mkdir(parents=True,exist_ok=False)
        shutil.copyfile(page,dest/'index.html')
        for name,source in assets.items():
            shutil.copyfile(source,dest/name)
            assert (dest/name).stat().st_size==Path(source).stat().st_size
    print(total,'段实录',len(assets),'个附件',sum(Path(f).stat().st_size for f in assets.values())//1048576,'MiB')
if __name__=='__main__':make()
