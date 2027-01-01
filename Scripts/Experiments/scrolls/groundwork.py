"""同一独靶的出手与收脚。原地留阵则另看两名来敌在场的情形。"""
import json,sys,collections,math
import reprise as p
import receivers as v
import reel,side_by_side,outcomes,folio_book as folio
import returning
import findings

def changed():
    current=p.catalog()['volumes']
    before=json.loads((p.out/'first-grounds.json').read_text())['volumes']
    for code,group in current.items():
        old=before[code]
        if code in p.arms.melee:continue
        assert len(old['forms'])==len(group['forms']),code
        for i,(a,b) in enumerate(zip(old['forms'],group['forms'])):
            if a['id']==b['id']:continue
            assert a['title']==b['title'] and a['basis']==b['basis'] and a['cost']==b['cost'] and a['parts']==b['parts'],(a,b)
            key=code+'-'+str(len(group['lessons'])+i)
            if code in list(current)[:14]:
                key='rivers-'+str(list(current).index(code)*4+i)
            assert key in v.roster,key
            yield key,b
def script(name):
    # 此处只增加坐标读取，用原版录像入口固定地图、动作和视野。
    return v.script('reach-'+name[5:]+'-revised')
def family(key):
    k,j=key.split('-')
    if k=='rivers':
        path,level=v.appendix.banks()['rivers'][int(j)]
        return path,level-1
    return k,int(j)-len(folio.volumes[k]['lessons'])
def sections(key,role):
    if role=='revised':
        d=p.out/('post-'+key)
        if not d.exists() or not (d/'proof.json').exists():return None,None
        r=json.loads((d/'proof.json').read_text())[0]
        return d,r if r.get('witnesses') and r.get('ended') else None
    return v.read(role,key)
def receipts(key,row):
    school,j=family(key)
    form=folio.volumes[school]['forms'][j]
    first=form.get('parts',1)
    text=v.roster[key][1]
    state=[None,None,None]
    flags=collections.Counter();hurt=0
    bodies=set();contacts=set()
    for m in row['marks']:
        title,_,index=m['action'].removeprefix('V4 ').partition(' · ')
        if title=='接续取消' and index.startswith(text):state[2]=index.partition(' · ')[2]
        if title=='接续受理' and index==text:state[0]=m['t']
        if state[0]==None or not index.isdigit() or int(index)<first:continue
        if title=='Released':state[1]=m['t']
        if state[1]==None:continue
        if title=='Actor'and m.get('target'):contacts.add(m['target'])
        if title in ('Damage','StatusApplied','StatusCleared','Healed','Arrived','Pulled','Braked','Grown','ResourceDrained','ResourceRestored','TileChanged','Intercepted'):
            flags[title]+=1
            hurt+=m.get('hp',0)
            if m.get('target'):bodies.add(m['target'])
    points=row.get('witnesses')or[]
    nearest=[math.hypot(w['cx']-q['x'],w['cy']-q['y']) for w in points for q in w['bodies'] if q['id']==row['audienceIds'][0]]
    flags_cn='、'.join(folio.actions.get(k,k)+str(n) for k,n in flags.items())
    report=(str(len(contacts))+' 人触身' if contacts else '未触人')
    if hurt:report+=f' · 后招实伤 {hurt}'
    elif flags:report=flags_cn
    if state[1]==None:report=state[2]or '未接出'
    return dict(when=state[0],sent=state[1],why=state[2],hurt=hurt,effects=flags_cn,summary=report,contact=len(contacts),
       nearest=round(min(nearest),3)if nearest else '',ids=sorted(bodies))
def results(keys,render=False):
    updates=dict(changed())
    rows=[]
    for key in keys or v.roster:
        school,j=family(key)
        link=folio.volumes[school]['forms'][j].get('links')
        name,nxt=v.roster[key]
        clips=[]
        def add(role,label):
            d,r=sections(key,role)
            if not r: print('未拍',key,role);return False
            rec=receipts(key,r)
            fee=round(r.get('net') or 0,2)
            rows.append([name,folio.spell(nxt),label,r['id'],len(r['audienceIds']),rec['when'],rec['sent'],fee,rec['contact'],rec['effects'],rec['hurt'],rec['nearest'],rec['why'],d.name])
            clips.append((d,r,label,rec['summary']))
            print(key,label,rec['summary'],fee,rec['nearest'],end='  ')
            return True
        if key in updates:
            if not add('single','调整前 · 独靶') or not add('revised',folio.ground(link[0])+' · 独靶'):
                print();continue
            if clips[0][1]['setupFeet']!=clips[1][1]['setupFeet']:
                if render:raise AssertionError('靶子初始状态不同 '+key)
                print('独靶待重拍 '+key,end='  ')
            if not add('flank','调整后 · 另有两敌'):print();continue
        else:
            if not add('single','一名来敌')or not add('crowd','两人协防'):print();continue
            if key in v.retreat:
                if not add('return','两人尝试入阵'):print();continue
                if key in v.late and not add('late','稍后从两侧入阵'):print();continue
                if key=='rivers-27':
                    if not add('pass','斜入 · 赶在末阵'):print();continue
                    if not add('gone','斜入 · 错开末阵'):print();continue
        print()
        if render:
            side_by_side.comparison('link_'+key,name+' · '+folio.spell(nxt),'追击与留阵','obstacles',clips)
    if not keys and render:
        assert len(rows)==2*len(v.roster)+len(updates)+len(v.retreat)+len(v.late)+2
        findings.export('后招的脚点与结果','成品 接续原术 对照 动作编号 初始靶数 受理秒 出手秒 净耗 后招触身人数 后招效果 后招实伤 主靶与后招中心最小平距格 未接原因 试场',rows)
def test():
    task,*keys=sys.argv[1:]
    returning.enable()
    renew=dict(changed())
    if task=='list':print(len(renew),*renew)
    if task in ('take','fix'):
        p.record.script=script
        todo=keys or renew.keys()
        p.run('post-'+k for k in todo if task=='take'or not (sections(k,'revised')[1] or {}).get('id')==renew[k]['id'])
    if task=='match':
        p.record.script=script
        for k in keys or renew.keys():
            sample=sections(k,'revised')[1]
            if not sample or v.read('single',k)[1]['setupFeet']!=sample['setupFeet']:p.run(['post-'+k])
    if task=='flank':
        p.record.script=v.script
        p.run('reach-'+k+'-flank'for k in(keys or renew.keys()))
    if task in ('compose','report'):results(keys,task=='compose')
if __name__=='__main__':test()
