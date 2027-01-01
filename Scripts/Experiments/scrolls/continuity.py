"""逐格检查原术、所学、实拍相机与场地坐标。条件不成立的低阶角色只验证门槛和没有支出。"""
import collections,json,sys
import folio_book as book, reel, findings,steel
p=reel.p
titles={'pair':'新旧','ranks':'各境','words':'同境','grades':'进阶'}
expected={'pair':1454,'words':1454,'ranks':1373,'grades':87}

def exact(values):
    return tuple(round(float(x),2)for x in values)
def viewpoint(r):
    return exact((r.get('camera',r.get('scale',0)),r.get('rise',1.06),r.get('pan',0)))
def feet(r):
    if r.get('setup'):return exact(r['setup']+(r.get('guestStart')or[])+(r.get('altarFoot')or[]))
    if 'x'in r:return exact((r['x'],r['y']))
    # 这个试场在收势后记录 target，那是击退后的落点。比较开场使用 home、goal。
    if 'home'in r:return exact([*r['home'],*r['goal']])
    return ()
def rejected(row):
    return row.get('blocked') not in ('None',None,'') and not row.get('accepted')
def issues(k,mode,vs):
    if len({viewpoint(r)for r in vs})>1:yield '镜位'
    if not all(viewpoint(r)[0]>0 for r in vs):yield '镜位未记'
    if k=='altar':
        sites={exact(r.get('altarFoot') or []) for r in vs if not rejected(r)}
        if len(sites)!=1 or ()in sites:yield '庙脚'
    if mode!='grades':
        layouts=[feet(r)for r in vs if not rejected(r)]
        if any(not v for v in layouts):yield '站位未记'
        if len(set(layouts))>1:
            # 弃子点的是本人已经布在阵边的实子。五境只改变阵幅，相机、两人和棋盘中心仍须相同。
            board=mode=='ranks' and vs[0]['basis']=='v4.give_stone'
            if not board or len(set(v[:4]for v in layouts))!=1:yield '脚点或瞄准'
            elif any(not (b[4]>a[4] and b[5]>a[5]) for a,b in zip(layouts,layouts[1:])):yield '未随阵幅移位'
    adapted=any('formIndex'in r for r in vs)
    if adapted and mode=='words':
        import editions
        slots=editions.choices(vs[0]['id'])
        if len(vs)!=1+len(slots)or tuple(r['choice']for r in vs[1:])!=slots:yield '改作顺序'
        if any(r['parent']!=vs[0]['id']or r['basis']!=vs[0]['basis']for r in vs[1:]):yield '改作来源'
        if len(set(r['id']for r in vs))!=len(vs):yield '改作重复'
        if any(not r['words']for r in vs[1:]) or len({tuple(r['words'])for r in vs[1:]})!=len(slots):yield '改作词条'
    if mode=='words' and not adapted:
        basis=vs[0]['id']
        if any(r['basis']!=basis for r in vs):yield '原术'
        if len(set(r['id']for r in vs))<3:yield '成品重复'
        if basis.startswith('v4.'):
            choices=p.variants(p.catalog()['originals'][basis])
            if choices!=[r.get('words') for r in vs[1:]]:yield '词条'
    if mode in ('pair','words') and len(set(r['tier'] for r in vs))!=1:yield '同境'
    if mode=='ranks':
        first=p.catalog()['volumes'][k]['forms'][next(r['formIndex']for r in vs if 'formIndex'in r)]['level'] if adapted else 0
        if [r['tier']for r in vs]!=list(range(first,len(reel.level_names(k)))):yield '修为顺序'
        if len(set(r['id']for r in vs))!=1:yield '同一原术'
    if mode=='grades' and k not in p.arms.melee:
        if [r['tier']for r in vs]!=list(range(len(reel.level_names(k)))):yield '进阶顺序'
        if len(set(r['id']for r in vs))!=len(vs):yield '进阶重复'
    for r in vs:
        if r['tier']!=r.get('practiced',r['tier']):yield '身份'
        if not r.get('ended') or not r.get('releasedControl',True):yield '未收势'
        if not r.get('main',True):yield '离开主界'
        if abs((r['frameNo']-r['start'])/20-r['elapsed'])>.07:yield '实拍时长'
        if rejected(r):
            if mode!='ranks' or r.get('paid')!=0:yield '门槛'
        elif not reel.audit.gaps.passed(r):yield '未出手'

def inspect(data,keys):
    import editions, itertools, film
    additions=editions.issued()
    for k in keys:
        for part in itertools.chain(reel.arranges(data,k),editions.jobs(data,[k],additions)):
            path,k,title,name,mode,clips,cap=part
            vs=[r for d,r,*_ in clips]
            reasons=list(dict.fromkeys(issues(k,mode,vs)))
            for d,r,*_ in clips:
                if not film.available(d,r['start'],r['frameNo']):reasons.append('原片缺帧 '+d.name)
            yield str(path),k,mode,clips,reasons

def continuum(keys,write=False):
    reports=reel.collect()
    tasks=list(inspect(reports,keys))
    stats=collections.Counter(t[2]for t in tasks)
    reasons=collections.Counter(why for _,_,_,_,errors in tasks for why in errors)
    differences=[];frames=[]
    for name,k,mode,clips,problems in tasks:
        if problems:
            differences.append(dict(file=name,issues=problems,samples=[[d.name,viewpoint(r),feet(r),r.get('id'),r['tier']] for d,r,*_ in clips]))
        for d,r,label,observation in clips:
            frames.append([name,book.schools[k],titles[mode],label,reel.level_names(k)[r['tier']],
              *viewpoint(r),' / '.join(map(str,feet(r))),r['frameNo']-r['start'],round(r['elapsed'],4),round((r['frameNo']-r['start'])/20-r['elapsed'],4),
              r.get('blocked')if rejected(r)else'依本境阵边弃子'if mode=='ranks' and r.get('basis')=='v4.give_stone'else'出手并收势',r.get('paid'),d.name,r['start'],r['id']])
    print(dict(stats),'分格数',len(frames),'待核对',len(differences),dict(reasons))
    if differences:
        (p.out/'shifted.json').write_text(json.dumps(differences,ensure_ascii=False,indent=1))
        for sample in differences[:10]:print(sample['file'],sample['issues'])
    if write:
        import editions
        assert not editions.inspect(keys)
        assert not differences
        assert stats==expected
        findings.export('同机位逐格核验','文件 门路 模式 格子 实拍修为 镜头半高 纵向偏移 横向偏移 预设站位及目标（庙宇另附相对脚点） 有效帧 世界经过秒 画面减世界秒 施放情况 初耗 场次 首帧 施放编号',frames)

if __name__=='__main__':continuum(sys.argv[2:] or list(reel.stage_of)+list(p.shoot.schools),'publish'in sys.argv)
