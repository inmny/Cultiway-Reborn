"""重录依赖挡面退场、连片地块和火星的取景。没有受到影响的卷次沿用原帧。"""
import re,sys,collections
import reel,returning,appendix,precursor
p=reel.p
returning.enable()
def changes():
    chosen={'v4.time_stop','v4.fireball'}
    for file in (p.record.root/'Source/Content/Combat/SkillV4').glob('SchoolGestures.*.cs'):
        for code,features in re.findall(r'\bart\("(\w+)",([^;]+)\);',file.read_text()):
            if any(word in features for word in ('B.SoberUp','B.Unlace','ScorchedKernel','K.Ignited','K.Extinguished','K.TileChanged','K.TileBatch')):
                chosen.add('v4.'+code)
    table=p.catalog()
    for school,line in table['volumes'].items():
        if school in ('array','doll'):
            chosen.update(line['lessons'])
        for f in line['forms']:
            if f.get('id')and ({f['basis']}|{t['next']for t in f.get('links')or []})&chosen:chosen.add(f['id'])
    return chosen
def plans(after):
    chosen=changes()
    db=reel.collect()
    table=p.catalog()
    more=appendix.banks()
    batches=collections.defaultdict(set)
    for mode in ('post','words','ranks','opening'):
        for d,r in db[mode].values():
            if (d/'proof.json').stat().st_mtime>after:continue
            k=d.name.split('-')[1]
            if k in p.arms.melee:continue
            base=r['basis']
            touched=base in chosen or r['id']in chosen or base in table['originals']and table['originals'][base]['body']=='ScreenShape'
            if not touched:continue
            n=r['sample']
            batches[mode,k].add(n)
    for (mode,k),pick in batches.items():
        if k in more:
            for n in sorted(pick):
                # 曾经分场取景的版本仍各用同样的新图，勿把余火、阵迹等跨式带入对照。
                label=f'{mode}-{k}-{n}'
                extras=('w0','w1') if mode=='words' else ('t0','t1','t3','t4') if mode=='ranks' else ()
                if k=='tile' and any((p.out/(label+'-'+flag)/'proof.json').exists()for flag in extras):
                    for flag in extras:yield label+'-'+flag
                else:yield label
        elif mode=='opening':yield mode+'-'+k
        elif k in p.shoot.schools:
            for j in sorted(pick):yield mode+'-'+k+'-'+str(j)
        else:
            step=2 if mode=='ranks'else 5 if mode=='words'else 8
            items=sorted(pick)
            for j in range(0,len(items),step):
                yield '-'.join([mode,k,*map(str,items[j:j+step])])
if __name__=='__main__':
    mode,*names=sys.argv[1:]
    stamp=p.out/'flame-epoch'
    after=stamp.stat().st_mtime if stamp.exists() else 1e13
    tasks=names if names and mode in ('prepare','pick') else list(plans(after))
    print('候选',len(tasks),' '.join(tasks)[:431])
    if mode!='list':
        actual=p.record.script
        for q in tasks:
            root=q.split('-')[1]
            if root in appendix.banks():p.record.script=appendix.testbed
            elif root in p.shoot.schools:precursor.enable()
            else:p.record.script=actual
            if mode=='prepare':p.record.script(q)
            else:p.run([q])
