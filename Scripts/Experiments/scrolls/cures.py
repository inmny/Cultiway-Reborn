"""让各门共用同一份可解病况。先试只中毒，再试三种状态同在时的次序。"""
from pathlib import Path
import sys,json
import reprise as p,precursor,stage,findings,side_by_side
paths={'tea':2,'strings':3,'hide':3,'wine':4,'vitality':6,'defence':3,'telepathy':6}
def script(tag):
    _,k,n=tag.split('-')
    if k=='strings':precursor.enable()
    name='post-'+k+'-'+str(paths[k])
    src=precursor.script(name) if k=='strings' else p.capture(name)
    src=stage.bank(src)
    prep='''
   int scenario=__TEMP__;
   var sickMember=own?a:b;
   double WineLeft()=>basis=="v4.sober"?(double)Static("Crafting.TableArt","Wine",person):0;
   double wineBefore=WineLeft();
   Relief.CleanseNegativeStatuses(sickMember);
   var adverse=new[]{Ailment.Poison,Ailment.Slow,Ailment.Weaken};
   int[] State()=>adverse.Select(c=>Relief.HasStatus(sickMember,c)?1:0).ToArray();
   foreach(var mark in adverse.Take(scenario==1?3:scenario==2?0:1))Relief.ApplyStatus(sickMember,mark,12,sickMember);
   var beforeCure=State();
   int priority=Relief.ResolveHighestNegativePriority(sickMember);
'''
    if k=='wine'and n=='3':
        src=src.replace('||basis=="v4.sober"','')
    token='var handle=ResolveMove(person,id);'
    assert token in src
    src=src.replace(token,prep.replace('__TEMP__',n)+token)
    src=src.replace('var row=new{','var row=new{wineBefore,wineAfter=WineLeft(),beforeCure,afterCure=State(),priority,patient=sickMember.id,scenario,remaining=Relief.ResolveHighestNegativePriority(sickMember),')
    return 'using Relief=Cultiway.Content.Combat.CombatStatusEffects;\nusing Ailment=Cultiway.Content.StatusEffects;\n'+src
def tags(keys):
    for k in keys or paths:
        for i in range(4 if k=='wine'else 3 if k=='tea'else 2):yield f'cures-{k}-{i}'
def report(keys,publish=False):
    clips=[];rows=[];brews=[]
    for tag in tags(keys):
        d,r=side_by_side.read(tag)
        c=r['scenario'];initial=r['beforeCure'];after=r['afterCure']
        true=[e for e in r['marks']if 'StatusCleared'in e['action']and e['target']==r['patient']]
        print(tag,r['title'],initial,'→',after,r['priority'],r['remaining'],len(true))
        assert initial==[[1,0,0],[1,1,1],[0,0,0],[1,0,0]][c] and after==[[0,0,0],[0,1,0],[0,0,0],[0,0,0]][c]
        wine=tag.startswith('cures-wine-')
        assert len(true)==int(c!=2)+int(wine and c!=3)
        if wine:
            assert (r['wineBefore']>0)==(c!=3) and r['wineAfter']==0
            brews.append((d,r,['醉中有毒','醉中三恙','只有酒意','未饮中毒'][c],
               ['醒酒　解毒','醒酒　余缓速','只解酒','只解毒'][c]))
        rows.append([r['title'],r['patient'],r['priority'],*initial,*after,r['remaining'],len(true),r.get('wineBefore',0),r.get('wineAfter',0),tag])
        if tag.startswith('cures-tea-'):
            clips.append((d,r,['单有中毒','中毒、缓速、虚弱','身上无恙'][c],['毒已清','尚有缓速','未生净化'][c]))
    if publish and not keys:
        assert len(clips)==3 and len({tuple(r['setup'])for _,r,*_ in clips})==1
        findings.export('清心与解厄','术名 受术者 最高紧要度 原有中毒 原有缓速 原有虚弱 剩余中毒 剩余缓速 剩余虚弱 剩余紧要度 净化回执数 原有酒意 余下酒意 试场',rows)
        assert len(brews)==4 and len({tuple(r['setup'])for _,r,*_ in brews})==1
        side_by_side.comparison('aid_sober','醒神 · 酒意与余毒','金丹 · 同一人饮与未饮','obstacles',brews)
        side_by_side.comparison('aid_tea','清心茶 · 一盏解几重','金丹 · 同一饮者','obstacles',clips)
if __name__=='__main__':
    act,*keys=sys.argv[1:]
    if act in ('take','pick','fix'):
        def load(tag):
            src=script(tag);p.record.script=load
            return src
        p.record.script=load;p.run(keys if act=='pick'else(t for t in tags(keys)if act=='take'or not(p.out/t/'proof.json').exists()))
    elif act in ('report','render'):report(keys,act=='render')
