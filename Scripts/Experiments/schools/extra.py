"""同一套出手清单用于存读、洞天和双方放手交战。"""
from pathlib import Path
import re
here=Path(__file__).resolve().parent

def trial(tag,source):
    if tag.startswith(('duel-','ledger-')):
        body=(here/'complete.inc').read_text()
        src='HashSet<string> Learned(ActorExtend x)'
        pos=source.index('\n',source.index(src))
        source=source[:pos]+'\n'+body+source[pos:]
    if tag.startswith('duel-'):
        start=source.index('  Initiate(p,index,tier);')
        end=source.index('  Ready(a,center+',start)
        source=source[:start]+'''  var verified=Master(p,index);
'''+source[end:]
        source=source.replace('learned.Add(new{actor=', 'learned.Add(new{verified,actor=')
        source=source.replace('Reserve=1,Choice=1','Reserve=3,Choice=1')
        if '-fist' in tag:
            source=source.replace('"crimson", "spectre", "ossuary"','"crimson", "body", "ossuary"')
            source=source.replace('if(path==1){BindSouls(person);return;}','if(path==1){a.data.stamina=100;return;}')
        if 'river' in tag:
            source=source.replace('Essence=path==0?20:0,Blood=path==0?20:0','Essence=path==0?30:0,Blood=path==0?30:0')
    if tag.startswith('ledger-'):
        a=source.index('var skill=Initiate(owner,')
        b=source.index('string[] IndexOf(',a)
        index=int(source[a:].split(',')[1])
        source=source[:a]+f'var verified=Master(owner,{index});var skill=BookAt({index},4);\n'+source[b:]
        source=source.replace('count=before.Length,after,diff,','count=before.Length,verified,after,diff,')
    if tag.startswith('scene-'):
        extra=tag.split('-')[-1]
        if '_' in extra or extra in ['siphon','enclose','overtone']:
            source=re.sub(r'var mantra=Initiate\(owner,\d,4\);','',source)
            source=source.replace('var ability=ResolveMove(owner,mantra);',f'var mantra="v4.{extra}";Learn(owner,mantra);var ability=ResolveMove(owner,mantra);')
            if extra=='iron_shoulder':
                source=source.replace('Join(enemy,16*32+15)','Join(enemy,16*32+14)')
            if extra=='sword_draw':
                source=source.replace('Join(enemy,16*32+19)','Join(enemy,16*32+17)')
            a=source.index('Check(ActiveAbilityService.TryUse(owner,ability,aim')
            b=source.index('var phase=new List<string>();',a)
            source=source[:a]+"""var team=Read(space,"Combat");
var local=((IDictionary)Read(team,"people")).Values.Cast<object>().First(x=>Read(x,"Body")==from);
Check((bool)Call(team,"UseHandle",local,to,ability,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null),"战场未受理 "+mantra);
float paid=energy-Energy(owner,0);
var shot=Read(local,"FixedCast");
Check(shot!=null,"无在场施放 "+mantra);
"""+source[b:]
            if extra=='siphon':
                source=source.replace('var parked=PartnerAt', 'var victim=enemy.GetExtend();if(!victim.HasCultisys<Xian>())victim.NewCultisys(Cultisyses.Xian);victim.GetCultisys<Xian>().wakan=48;var parked=PartnerAt')
    if tag=='brushes':
        source=source.replace('var poses=new object[32];','''foreach(var f in T("Visuals.PixelFx.SectInk").GetMethods(F).Where(x=>x.IsStatic&&new[]{"BellWave","Rupture","Through","RovingSteel","Uppercut"}.Contains(x.Name)))
 patterns.Add((f.Name,Delegate.CreateDelegate(kind,f)));
foreach(var f in T("Visuals.PixelFx.Brushwork").GetMethods(F).Where(x=>x.IsStatic && x.GetParameters().Select(a=>a.ParameterType).SequenceEqual(kind.GetMethod("Invoke").GetParameters().Select(a=>a.ParameterType))))
 patterns.Add((f.Name,Delegate.CreateDelegate(kind,f)));
foreach(object row in (IEnumerable)T("Combat.SkillV4.SpellV4Catalog").GetProperty("Recipes",F).GetValue(null)){
 var shape=Read(Read(row,"Item2"),"Shape");
 if(shape.GetType().Name=="BeatShape") patterns.Add(("beat",(Delegate)Read(shape,"<ink>P")));
}
var poses=new object[32];''')
    return source
