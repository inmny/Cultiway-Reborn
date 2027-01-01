"""重用已经拍摄成功的试招脚本，在另一场单独验证反制和撤销。原片不受试探影响。"""
import sys,collections,json,re
import reel
p=reel.p
selections=[
    ('person,handle,new ActiveAbilityTarget(own?a:mode=="Object"?b:null,point,attackKingdom:a.kingdom)','id','Energy(person,i)'),
    ('owner, handle, order','castId','owner.GetCultisys<Xian>().wakan'),
    ('p,h,order','id','p.GetCultisys<Xian>().wakan'),
    ('owner,ability,aim','id','owner.GetCultisys<Knight>().vigor')]
def select(tag,body,keys):
    """原脚本可能包含后来换机位补过的镜头。只跑仍由这份脚本负责的施法，保留条件与原顺序。"""
    if not keys:return body
    match=re.search(r'foreach\(var (item|line) in new string\[\]\{([^\n]*?)\}\)',body)
    proof=p.out/tag.replace('test-','post-',1)/'proof.json'
    rows=json.loads(proof.read_text())
    samples={str(r.get('sample'))for r in rows if r.get('id')in keys}
    if not match:
        if len(samples)!=len(keys)or not all(s.isdigit()for s in samples):raise ValueError((tag,samples))
        for loop,slot in [('foreach (var sample in samples)','sample.row'),('foreach(var trial in testing)','trial.sample')]:
            if loop in body:
                start=body.index('{',body.index(loop))+1
                test='if(!('+ '||'.join(f'{slot}=={n}'for n in sorted(samples))+'))continue;'
                return body[:start]+test+body[start:]
        return body
    items=json.loads('['+match[2]+']')
    selected=[item for item in items if item.split('/')[4 if match[1]=='item'else 0]in samples]
    if len(selected)!=len(keys):raise ValueError((tag,len(selected),len(keys)))
    return body[:match.start(2)]+json.dumps(selected,ensure_ascii=False)[1:-1]+body[match.end(2):]

def cut(tag,keys):
    # 独立场仅取原片中指定的一格，保留该格全部材料、修为、角色与出手条件。
    name,sep,slot=tag.partition('-only-')
    if not sep:return tag,keys
    proof=p.out/name.replace('test-','post-',1)/'proof.json'
    matches={r['id'] for r in json.loads(proof.read_text()) if str(r.get('sample'))==slot}
    assert len(matches)==1 and (not keys or matches<=keys)
    return name,matches

def script(tag,keys=None):
    tag,keys=cut(tag,keys)
    path=p.out/(tag.replace('test-','post-',1)+'.script')
    body=select(tag,path.read_text(),keys)
    # 只从自己的试招脚本还原场景。去掉写出图片的过程，游戏和施法继续走完整时间。
    assert 'cultiway-dev' in body and 'ActiveAbilityService.TryUse('in body
    # 暂停中新设的随行者要先被原版登记到所在区块。只等一次正常更新时间，不改伤情和可用条件。
    marker='  var feet=a.current_position-center;'
    if 'Actor visitor=null;'in body and marker in body:
        body=body.replace(marker,'''  if(visitor!=null&&!Finder.getUnitsFromChunk(visitor.current_tile,1,1f).Contains(visitor)){
      Config.paused=false;await Frames(3);Config.paused=true;
  }
'''+marker)
    marker=body.index('\n',body.index('var dir='))
    body=body[:marker]+'\n'+(p.here/'refusal.inc').read_text()+body[marker:]
    for call,identity,account in selections:
        source='ActiveAbilityService.TryUse('+call+(','if ', ' not in call else ', ')+'ActiveAbilityUseOrigin.Script)'
        if source not in body:continue
        assert body.count(source)==1,(tag,source)
        body=body.replace(source,'Challenge('+call+',ActiveAbilityUseOrigin.Script,'+identity+',()=>'+account+')')
        break
    else:raise ValueError(tag)
    return re.sub(r'(void Record(?:Frame)?\(string path\)\s*\{)',r'\1if(path.EndsWith(".jpg"))return;',body)

def tests():
    records=reel.collect()['post']
    sources=collections.defaultdict(set)
    for i,(d,r) in records.items():sources[d.name.replace('post-','test-',1)].add(i)
    return sources
def check(row):
    expected={k:True for k in ['qualified','taken','unavailable','stopped','restored','accepted']}
    if not row['far']:expected.update(refused=True)
    if 'power' not in row:return ['旧试场']
    expected.update(distanceTax=0,cleared=1,injury=0,unpaid=0)
    return [k for k,v in expected.items()if v!=row[k]]

def summarize(tags,verbose=False):
    result={}
    base=p.out
    for path in sorted((base.glob('test-*/tests.json')),key=lambda x:x.stat().st_mtime):
        name=path.parent.name.split('-only-')[0]
        if name not in tags:continue
        _,relevant=cut(path.parent.name,tags[name])
        records=json.loads(path.read_text())
        proof=path.parent/'proof.json'
        finished={r.get('id')for r in json.loads(proof.read_text())if reel.audit.gaps.passed(r)}if proof.is_file() and proof.stat().st_mtime>=path.stat().st_mtime else set()
        for r in records:
            if r['id'] not in relevant:continue
            problems=check(r)
            if r['id']not in finished:problems.append('未收势')
            result[r['id']]=(path.parent.name,r,problems)
    for tag,r,problems in result.values():
        if verbose or problems:print(tag,r['id'],problems,*(f'{key} {r[key]}' for key in problems if key in r),r['reason'])
    return result

def issue_run(tags,results):
    wanted={k for entries in tags.values()for k in entries}
    passed={k for k,(d,r,why)in results.items() if not why}
    need=wanted.difference(passed)
    queue=[]
    for name,group in tags.items():
        if not group&need:continue
        if group&need==group or any(k not in results for k in group):
            queue.append(name)
            continue
        original=p.out/name.replace('test-','post-',1)
        scripttext=original.with_suffix('.script').read_text()
        if not any(s in scripttext for s in [' in new string[]{','foreach (var sample in samples)','foreach(var trial in testing)']):
            queue.append(name)
            continue
        take={r['id']:r.get('sample')for r in json.loads((original/'proof.json').read_text())}
        if any(take.get(k)is None for k in group&need):queue.append(name)
        else:queue.extend(name+'-only-'+str(take[k])for k in sorted(group&need))
    print(len(wanted),'项，反制与恢复相符',len(passed),'待查',len(need),'需重拍',len(queue),' '.join(queue[:6]))
    return queue

def publish(results):
    import folio_book as book,findings
    roster,idx=book.contents()
    data=[]
    for key,token in idx.items():
        entry=roster[token]
        tag,r,issues=results[key]
        assert not issues
        data.append([book.schools[entry['school']],entry['title'],entry['group'],key,r['power'],'可用'if r['qualified']else'',
                     '拒绝'if r['refused']else'仍可选',r['distanceTax'],'封术生效'if r['stopped']else'',r['unpaid'],r['injury'],
                     '解除后受理并收势'if r['restored']else'',r['paid'],tag])
    findings.export('出手前的反制','门路 术名 类别 编号 同等战力 启用 远方空地 试探花费 封术 封术时发起花费 封术时发起损血 解封 正式出手初耗 试场',data)

if __name__=='__main__':
    action,*picks=sys.argv[1:]
    cases=tests()
    if action=='list':
        for tag in cases:script(tag)
        print('试场',len(cases),sum(map(len,cases.values())))
    elif action=='take':
        p.record.script=script
        p.run(picks or cases)
    else:
        results=summarize(cases,action=='details')
        queue=issue_run(cases,results)
        if action=='fix':
            p.record.script=lambda tag:script(tag,cases[tag.split('-only-')[0]])
            p.run(queue)
        if action=='publish':
            assert not queue
            publish(results)
