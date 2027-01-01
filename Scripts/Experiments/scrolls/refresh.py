"""对齐调整后的兵锋、受术者让位和新旧交接。逐招回执独立保留。"""
import sys
from pathlib import Path
import collections
import motion_book,appendix,returning,framing
p=motion_book.p

def updates():
    returning.enable()
    book=p.catalog()
    portraits=motion_book.actual()['identities']
    selected={key for key,value in portraits.items() if value['attachment']=='Aid'}
    selected.add('v4.part_sea')
    registered=set()
    for key,moves in {'knblade':[0,7],'knpike':[0,4],'knbow':[1,5,9],'knmaul':[0,7]}.items():
        selected.update(book['volumes'][key]['lessons'][n]for n in moves)
    for k in ['company','knpike','knblade','knbow','knmaul','sabre',*(q for q in p.book if q not in ('company','knpike','knblade','knbow','knmaul','sabre'))]:
        group=book['volumes'][k]
        picks=[]
        for j,t in enumerate(group['lessons']):
            if t in selected:picks.append(j);registered.add(t)
        for j,form in enumerate(group['forms'],len(group['lessons'])):
            if 'id'in form:
                parts=set([form['basis'],*(q['next']for q in(form.get('links')or[]))])
            else:
                join=group['joins'][j-len(group['lessons'])]
                parts={join['first'],join['second']}
            if parts&selected and (k,j)!=('sabre',17):picks.append(j)
        if picks:yield '-'.join(['post',k,*map(str,picks)])
    for tag,group in appendix.banks().items():
        for j,(k,t) in enumerate(group):
            if t in selected:
                registered.add(t)
                yield 'post-'+tag+'-'+str(j)
    assert registered==selected,selected-registered
def affected(picks):
    """由本体找到引用它的进阶、接续、巨相和持械接法。重名时必须明确指定登记号。"""
    import folio_book
    book,ids=folio_book.contents()
    chosen=set()
    for hint in picks:
        if hint in ids:
            chosen.add(hint)
            continue
        options={i for i,k in ids.items()if book[k]['title']==hint}
        if len(options)!=1:raise ValueError((hint,'请提供唯一术名或登记号',sorted(options)))
        chosen.update(options)
    if not chosen:raise ValueError('请指定本次改动涉及的术名或登记号')
    uses=collections.defaultdict(set)
    for row in p.catalog()['volumes'].values():
        for f in row['forms']:
            if f.get('id'):
                for ref in [f['basis'],*(step['next']for step in f.get('links')or [])]:
                    uses[ref].add(f['id'])
        for item in row.get('joins',[]):
            for ref in (item['first'],item['second']):uses[ref].add(item['key'])
    wait=list(chosen)
    while wait:
        more=uses[wait.pop()]-chosen
        chosen.update(more)
        wait.extend(more)
    print('涉及',len(chosen),'门','、'.join(book[ids[i]]['title']for i in ids if i in chosen))
    return chosen

def needs_take(folder,row,after):
    """日期晚于本次改动画稿，也要有可供重剪的完整原帧。"""
    import film
    proof=folder/'proof.json'
    if after is None or not proof.is_file() or proof.stat().st_mtime_ns<after:return True
    return not film.available(folder,row['start'],row['frameNo'])

def by_spells(picks,since=None):
    """保留前录。按上次实际有效的场景划分，原来拆开的场景不因为这次相邻而合拍。"""
    import editions,reel
    chosen=affected(picks)
    after=Path(since).stat().st_mtime_ns if since else None
    plan=collections.defaultdict(set)
    shots=reel.collect()
    for mode in ('post','ranks','words','opening'):
        for d,r in shots[mode].values():
            if not chosen.intersection((r['basis'],r['id'],r.get('follow'))):continue
            if not needs_take(d,r,after):continue
            plan[d.name].add(r['sample'])
    names=[]
    for tag,items in plan.items():
        mode,k,*slots=tag.split('-')
        if mode=='opening':
            names.append(tag)
            continue
        suffix=[s for s in slots if not s.isdigit()]
        names.append('-'.join([mode,k,*map(str,sorted(items)),*suffix]))
    lessons=collections.defaultdict(list)
    for (school,code),(d,r)in editions.issued().items():
        if r['parent']in chosen and needs_take(d,r,after):lessons[d.name].append(code)
    for name,options in lessons.items():
        names.extend(editions.groups({name.split('-')[1]:options}))
    return list(dict.fromkeys(names))

def run(action):
    jobs=list(updates())
    print('调整涉及',len(jobs),'组',' '.join(jobs))
    if action=='take':
        appendix_jobs=[tag for tag in jobs if tag.split('-')[1]in appendix.banks()]
        p.run(tag for tag in jobs if tag not in appendix_jobs)
        p.record.script=appendix.testbed
        p.run(appendix_jobs)
if __name__=='__main__':run(sys.argv[1])
