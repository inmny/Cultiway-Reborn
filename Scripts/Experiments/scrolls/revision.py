"""只给改过画法、出镜依托或镜位的术重新开拍，核对预拍后补录的来源与时间。"""
import sys,re,collections
import reprise as p
import audit,framing,returning,extra_reels

def revisions(mode,keys=()):
    table=p.archive() if mode=='pre'else p.catalog()
    epoch=p.out/'rim-update'
    since=epoch.stat().st_mtime if epoch.exists() else 1e20
    prior=mode=='pre'
    check=collections.defaultdict(set)
    for tag in framing.changes(list(p.book),[mode]):
        _,k,*n=tag.split('-')
        check[k].update(map(int,n))
    seen,_=audit.load()
    aid={'v4.reclaim_gold','v4.seal_bond','v4.wake_tree','v4.dream_entry','v4.sword_vow','v4.sword_draw','v4.draw_blood','v4.siphon','v4.eat_flame','v4.eat_relic'}
    for src in (p.record.root/'Source/Content/Combat/SkillV4').glob('SchoolGestures.*.cs'):
        aid.update('v4.'+m for m in re.findall(r'art\("(\w+)"[^;]*?(?:Seat\.Aid|Front\.(?:Line|Thread))',src.read_text()))
    returning.enable()
    for k,record in table['volumes'].items():
        if k not in p.book or k in p.arms.melee or (keys and k not in keys):continue
        n=len(record['lessons'])
        for slot,t,s,j,words in p.seq(k,mode,table):
            if j<n and k in p.shoot.schools:continue
            f=record['forms'][j-n] if j>=n else {}
            touched=(s=='v4.in_picture' or k=='strings' or k in ('altar','rebirth','market','convoy','pledge','vow','causes','mandate','array','loom','doll','tea','wine','kitchen','elixir','seal','forge'))
            if not prior:
                touched|=bool(f.get('links'))and f.get('body') in ('BeatShape','PlacedArt')
                touched|=s[3:] in p.fields.short or s in aid or s in ('v4.sky_horn','v4.demon_seed')
                touched|=any(a['next'] in aid for a in (f.get('links')or[]))
            value=seen.get((mode,k,j,t,words))
            if not value:check[k].add(j);continue
            if k in p.shoot.schools and framing.variants(p.focus(k,slot,s,j)[1:],value[1]):check[k].add(j)
            if touched and (value[0]/'proof.json').stat().st_mtime<since:check[k].add(j)
    order=['sabre','strings','stones','elixir','array','loom','altar','rebirth','convoy','ossuary','balance','tempter']
    for k in dict.fromkeys([*order,*check]):
        if keys and k not in keys:continue
        picks=sorted(check[k])
        if not picks:continue
        if k=='landscape' and 5 in picks:
            yield mode+'-landscape-5'
            picks.remove(5)
        if picks:yield '-'.join([mode,k,*map(str,picks)])
    import steel,reel
    filmed=reel.collect()
    for k in ('knblade','knpike','knmaul','knaxe','knshield'):
        if keys and k not in keys:continue
        picks=[]
        proofs=steel.native(filmed,p,k)[mode]
        for j,_,_,(key,base,*_),spec,next_id,*_ in steel.rows(p,k,mode,[]):
            group=k=='knpike' and base!='v4.lance_point' and base!='v4.sky_lance' or (
                k=='knblade' and (j==10 or j>=13) or k=='knaxe' and j in (2,8) or
                k=='knshield' and j in (5,6) or k=='knmaul' and (j in (0,7,8) or j>=16))
            if not prior:group|=any(c in aid or c=='v4.landslip' for c in (base,next_id))
            if not group:continue
            if key not in proofs or (proofs[key][0]/'proof.json').stat().st_mtime<since:picks.append(str(j))
        if picks:yield '-'.join([mode,k,*picks])
    if prior or keys:return
    for tag in ['post-supply-23','post-hand-38']:
        exists=any(d.name==tag and (d/'proof.json').stat().st_mtime>=since and audit.gaps.passed(r) for d,r in audit.gaps.clips())
        if not exists:yield tag
def apply():
    how,mode,*keys=sys.argv[1:]
    request=list(revisions(mode,keys))
    print(len(request),'组，涉及',sum(len(t.split('-'))-2 for t in request),'场')
    if how=='list':print(*request);return
    if how!='take':raise ValueError(how)
    p.run(t for t in request if not t.startswith(('post-supply-','post-hand-')))
    p.record.script=extra_reels.a.testbed
    p.run(t for t in request if t.startswith(('post-supply-','post-hand-')))
if __name__=='__main__':apply()
