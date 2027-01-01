"""洞天内改第一口气，再把在途阵位保存后拆开。一个初始场地共用对手与种子。"""
import sys
import reprise as p,sideclock,findings
origin='scroll-refrain'
def script(tag):
    if tag=='cadence-origin':return sideclock.script('sideclock-origin').replace('scroll-room-start',origin)
    _,school,tier,step=tag.split('-')
    src=sideclock.script('sideclock-'+step).replace('scroll-room-start',origin)
    form=p.catalog()['volumes'][school]['forms'][int(tier)-1]
    begin=src.index('string basis="v4.thunder_writ"')
    end=src.index('var ability=ResolveMove(owner,mantra);',begin)
    select='''
var verse=paths["__GROUP__"];
string original=((string[])Read(verse,"Keys"))[__TIER__];
Check(original=="__ID__","本次定本改变");
var page=Call(verse,"DesignAt",__TIER__);
var basis=(string)Read(page,"Basis");Learn(owner,basis);
if(Read(page,"Stages") is Array follows)foreach(object follow in follows)Learn(owner,(string)Read(follow,"Spell"));
Check(Static(V4+"HeavenScrolls","Pass",owner,page,original)!=null,"未授原谱");
var revision=Call(page,"ChangeTerm","swift_hand");
string mantra=(string)Call(revision,"Identity");
Check(Static(V4+"HeavenScrolls","Pass",owner,revision,mantra)!=null,"未授改谱");
Check((string)Static(V4+"HeavenScrolls","FigureFor",mantra,rider)==original,"本次编排无法留形");
var picture=Static(V4+"HeavenScrolls","Cover",original);
var plan=Static(V4+"SpellV4Catalog","RecipeFor",mantra);
float ready=(float)Read(plan,"Preparation");
'''.replace('__GROUP__',school).replace('__TIER__',tier).replace('__ID__',form['id'])
    src=src[:begin]+select+src[end:]
    src=src.replace('Check(releases==observed+1,"单拍多次出手");','Check(releases>observed,"非本场增量");')
    src=src.replace('    times.Add(at);observed=releases;', '    for(int n=observed;n<releases;n++)times.Add(at);observed=releases;')
    src=src.replace('long castNo=running.Id;','''long castNo=running.Id;
Check(picture!=null&&ReferenceEquals(Read(running,"crest"),picture),"洞天未能借用定本合相");
string Members(){
 var group=((IEnumerable)Read(Read(running,"runner"),"Parts")).Cast<object>();
 return string.Join("/",group.Where(x=>!(bool)Read(x,"IsFollowUp")).Select(x=>
          Read(Read(x,"Step"),"FormationIndex")+((bool)Read(x,"Released")?"发":"候")));
}''')
    src=src.replace('string checkpoint=await Save();','string places=Members();string checkpoint=await Save();')
    src=src.replace('  snaps.Add(new{localTime,','''  Check(ReferenceEquals(Read(running,"crest"),picture),"洞天读回失去合相");
  Check(places==Members(),"阵位变化 "+places+" "+Members());
  snaps.Add(new{places,localTime,''')
    src=src.replace('await Wait(.99);','await Wait(ready+.147);').replace('await Wait(5.14);','await Wait(6.27);')
    src=src.replace('times.Count==3&&totalFollow==2&&result.lost>0&&paid>0&&net>paid','times.Count>=1&&result.lost>0&&paid>0')
    return src.replace('new{step,castNo,began', 'new{original,mantra,ready,step,castNo,began')
examples=['lightning-2','lightning-3','lightning-4']
def deliver(keys):
    results=[]
    for k in keys or examples:
        direct,after=[findings.answer(f'cadence-{k}-{step}')for step in ['direct','late']]
        for col in ['mantra','castNo','totalFollow','net','paid','lost','hits','parked','frozen','ended']:
            assert direct[col]==after[col],(k,col,direct[col],after[col])
        assert len(direct['times'])==len(after['times']) and all(abs(u-v)<.0001 for u,v in zip(direct['times'],after['times']))
        assert not direct['snaps'] and len(after['snaps'])==1
        snap=after['snaps'][0]
        assert snap['from']==snap['after']and snap['flights']==1
        f=p.catalog()['volumes'][k.split('-')[0]]['forms'][int(k.split('-')[1])-1]
        results.append([f['title'],direct['castNo'],round(snap['localTime']-after['began'],5),snap['places'],
                        len(direct['times']),len(after['times']),direct['totalFollow'],direct['net'],direct['lost'],after['lost'],after['parked'],after['frozen'],after['mantra']])
        print(k,results[-1][:-1])
    if not keys:findings.export('洞天改谱的在途接续','定本 动作号 存盘秒 原位状态 不停机离手次数 读回离手次数 接招次数 总消耗 不停机实伤 读回实伤 主界同位损血 旁界停钟 改作编号',results)
if __name__=='__main__':
    mode,*cases=sys.argv[1:]
    if mode=='report':deliver(cases)
    else:
        p.record.script=script
        if mode=='take':p.run(['cadence-origin'])
        p.run(f'cadence-{q}-{s}'for q in (cases or examples)for s in ('direct','late'))
