"""沿用万法的固定机位和自主交锋，只替换所读卷册和必要的入场依托。"""
import sys
from pathlib import Path
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'folio'))
import record
folder=record.root/'artifacts/cadence'
folder.mkdir(parents=True,exist_ok=True)
record.out=folder
original=record.script
def script(tag):
    checks={'flood':'b4-tier-crimson','silence':'b6-tier-strings','missed':'b3-tier-body'}
    if tag in checks:
        src=original(checks[tag])
        return src[:src.index('try{\n if(capture)')]+(here/(tag+'.script')).read_text()+src[src.rindex('}catch(Exception detail)'):]
    text=original(tag)
    if tag=='catalog':
        text=text.replace('volumes.Add(path,new{lessons,forms,keys});','''var variations=new List<object>();
 foreach(object entry in (IEnumerable)Read(line,"Variations")){
   try{
    var variant=Static(V4+"SpellV4Catalog","CompileDesign",Call(entry,"CopyForEdit"));
    variations.Add(new{key=Call(entry,"Identity"),shape=Read(Read(variant,"Recipe"),"Shape").GetType().Name,words=Read(entry,"Affixes")});
   }catch(Exception e){issues.Add(path+" 练习谱 "+e.GetBaseException().Message);}
 }
 volumes.Add(path,new{lessons,forms,keys,variations});''')
        text=text.replace("origina"+"ls.Add(key,new{title,",'''var shape=Read(recipe,"Shape");
 var port=Static(V4+"SpellPort","For",spell);
 originals.Add(key,new{title,gesture=Read(recipe,"Gesture").ToString(),bodyPath=shape.GetType().FullName,
 interfaces=shape.GetType().GetInterfaces().Select(t=>t.Name).ToArray(),
 observed=Read(port,"Results").ToString(),needs=Read(port,"Needs").ToString(),
 kind=shape.GetType().Name=="BeatShape"?Read(shape,"Extent").ToString():null,
 aimed=Read(recipe,"GroundAim"),motion=Read(recipe,"NeedsMotion"),
 barrier=Read(Read(recipe,"Contact"),"Barrier"),loop=Read(recipe,"PulseInterval"),
 stroke=Read(recipe,"ActorAction")?.ToString(),native=Read(recipe,"Count"),
 windup=Read(recipe,"Windup"),span=Read(recipe,"Duration"),''')
    if tag.startswith('b') and '-' in tag:
        text=text.replace('  if(slot=="tier")Initiate(person,i,tier);',(here/'input.inc').read_text()+'  if(slot=="tier")Initiate(person,i,tier);')
        text=text.replace('    if(capture&&map.','''    if(archer!=null&&!shot&&map.getCurWorldTime()-began>(block?.35:.19)){
     shot=ActiveAbilityService.TryUse(archer,ResolveMove(archer,"v4.spirit_blade"),
          new ActiveAbilityTarget(null,a.current_position+(block?Vector2.zero:Vector2.right*2.45f),attackKingdom:archer.Base.kingdom),ActiveAbilityUseOrigin.Script);
    }
    if(capture&&map.''').replace('school,slot,tier,id,basis,','school,slot,tier,id,basis,shot,')
        text=text.replace('  if(!(bool)Call(manager','  if(archer!=null)Ready(archer.Base,center+Vector2.right*49);\n  if(!(bool)Call(manager')
        zoom={'body':'4.2','sword':'6.6','stones':'5.65','crimson':'6.15','maw':'6.1','strings':'7.8'}[tag.split('-')[2]]
        text=text.replace('7.64f;lookAt=center+Vector2.up*1.06f',zoom+'f;lookAt=center+Vector2.up*.76f')
    if tag.startswith('duel-'):
        if '-focus' in tag:
            start=text.index('  if(paths[elements[index]] is')
            text=text[:start]+text[text.index('  Ready(a,center+',start):]
        if '-blade' in tag:
            text=text.replace('"hostility", "maw"','"sword", "maw"').replace(' var book=path==0?', ' if(path==0){Focus(p);Wear(p,Sword(p));return;} var book=path==0?')
        if '-river' in tag:
            text=text.replace('"hostility", "maw"','"crimson", "maw"').replace('path==0?Page(CultivateMethods.DesolateDevouring)','path==0?Volume(CultivateMethods.KillAbsorb,0)').replace('Guard=path==0?28:0','Essence=path==0?20:0,Blood=path==0?20:0')
    if tag.startswith('scene-'):
        if '-quiet' in tag:
            text=text.replace('Call(worlds,"Focus",id);','foreach(object person in ((IDictionary)Read(Read(space,"Combat"),"people")).Values)Put(person,"Next",(double)Read(time,"LocalTime")+9d); Call(worlds,"Focus",id);')
        if '-alone' in tag:
            text=text.replace('var mantra=Initiate(owner,0,4);Join','Join').replace('var ability=ResolveMove(owner,mantra);','var mantra=Initiate(owner,0,4);var ability=ResolveMove(owner,mantra);')
        if '-voice' in tag:
            text=text.replace('Reserve=1,Choice=1','Reserve=3,Choice=1')
        if '-still' in tag:
            text=text.replace('Call(to,"Apply","bound"','Call(to,"Apply","stunned"')
        gap={'body' :2,'maw':3}.get(tag.split('-')[2],6)
        text=text.replace('Join(enemy,16*32+19)',f'Join(enemy,16*32+{13+gap})')
        text=text.replace('var shot=Read(order,"Cast");','''var shot=Read(order,"Cast");
var phase=new List<string>();
var continuation=new List<string>();
Put(shot,"OnPrincipalEvent",new Action<Cultiway.Core.Skills.Spells.SpellEvent>(x=>phase.Add(x.Kind+" "+x.Target+" "+x.Amount)));
Put(shot,"OnFollowRelease",new Action<string,Cultiway.Core.Skills.Spells.SpellEventKind>((name,k)=>continuation.Add(name+" "+k)));
''').replace("var marks=new{other,id,mantra,","var marks=new{other,id,mantra,phase,continuation,")
    if tag.startswith("scene-6-strings"):
        text=text.replace('var phase=new List<string>();','var phase=new List<string>();var singer=owner.GetComponent<CultivationPracticeState>().rhythm;phase.Add("开始 "+singer.Reserve);')
        text=text.replace('phase.Add(x.Kind+" "+x.Target+" "+x.Amount)', 'phase.Add(x.Kind+" "+x.Target+" "+x.Amount+" "+singer.Reserve+" "+singer.Recovery+" "+Read(shot,"interruptedWaves")+" "+Read(shot,"elapsed"))')
    if tag=='board':
        text=text.replace('v4.settle_board','v4.play_stone').replace('await RunFor(1.11f)','await RunFor(.96f)').replace('await RunFor(.69f)','await RunFor(.54f)')
    if tag=='brushes':
        text=text.replace('var poses=new object[32];','''foreach(var f in T("Visuals.PixelFx.SectInk").GetMethods(F).Where(x=>x.IsStatic&&new[]{"Handwork","Resonance","GoBoard","Stream","Accretion"}.Contains(x.Name)))
 patterns.Add((f.Name,Delegate.CreateDelegate(kind,f)));
var poses=new object[32];''')
    return text
record.script=script
if __name__=='__main__':
    for tag in sys.argv[1:]:
        record.run(tag)
