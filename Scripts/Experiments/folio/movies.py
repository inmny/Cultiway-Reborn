"""生成领取实物、逐门试招和五境录像共用的实机输入。"""
from pathlib import Path
import json
from books import books
here=Path(__file__).resolve().parent
def screen(tag,setup,old,omens,output):
    code,mode,*picks=tag.split('-')
    stage=int(code[1:])
    paths=books[stage].split()
    setup=setup[:setup.index('string[] elements=')]+'string[] elements='+json.dumps(paths).replace('[','{').replace(']','}')+';\n'+setup[setup.index('object LineAt('):]
    setup=setup.replace(' return student;\n}', ' EquipSchool(student,n);return student;\n}')
    setup=setup.replace('n==7?p.GetCultisys<Yao>().yao_power:', 'p.HasCultisys<Yao>()&&!p.HasCultisys<Xian>()?p.GetCultisys<Yao>().yao_power:')
    before=after=rig=mix=''
    if stage==3:
        setup+=(omens/'sect.inc').read_text()
        setup+=(here/'give.inc').read_text()
        before=(here/'early.inc').read_text()
    if stage==31:
        setup=holy(setup,omens)
        before="""
        if(basis=="v4.cut_tie"){var child=Human(ground,1,"弟子");Begin(person,child,2);Stay(child.Base,origin+Vector2.up*2);}
        if(basis=="v4.wake_dream")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Daze,8,b);
        if(basis=="v4.redeem"){
          Civic(person,5);var faith=map.religions.newReligion(a,true);a.setReligion(faith);
          Ready(b,center+Vector2.right*42);b=Human(GroundAt(2),1,"听经人").Base;
          b.setKingdom(PartnerAt(41,0).kingdom);
          a.addAggro(b);Stay(b,aim);
        }
        if(basis=="v4.retribution")a.attackedBy=b;
        if(basis=="v4.shift_debt"){var luck=Qiyun.Read(person,out _);luck.Burden=8;person.GetOrAddComponent<Qiyun>()=luck;}
        if(basis=="v4.new_life"){
          Civic(person,5);var friend=Human(GroundAt(2),2,"他生");Civic(friend,5);
          friend.Base.data.age_overgrowth+=40;friend.GetOrAddComponent<XianBase>()=new XianBase{jing=1,qi=1,shen=1};
          long taken=friend.Base.id;Ready(b,center+Vector2.right*40);
          Hit(friend,b,friend.Base.getMaxHealth()*3);friend.Base.checkDeath();
          Config.paused=false;await Game.WaitUntil(()=>map.units.get(taken)==null,1400);Config.paused=true;
          point=(Vector3)Read(Pending()[taken],"Point");
        }
        """
    if stage==4:
        setup+=(omens/'lineage.inc').read_text().split('void Progress(')[0]+(omens/'rite.inc').read_text()
        before=(here/'rites.inc').read_text()
        after='if(i>=2&&Partner(person)!=null)Ready(Partner(person),center-Vector2.right*43);'
    if stage==5:
        setup+=(omens/'lineage.inc').read_text()+(here.parent/'omens/adverse.inc').read_text()
        before='if(i==1){if(!b.GetExtend().HasCultisys<Xian>())b.GetExtend().NewCultisys(Cultisyses.Xian);b.GetExtend().GetCultisys<Xian>().wakan=32;}'
        before+="""
        if(basis=="v4.eat_flame")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Burn,12,a);
        if(basis=="v4.move_thought"||basis=="v4.heart_lure")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(basis=="v4.move_thought"?a:b,Cultiway.Content.StatusEffects.Weaken,12,a);
        if(i==3){
          var q=Qiyun.Read(person,out _);q.Burden=12;q.Value=19;person.GetOrAddComponent<Qiyun>()=q;
          var debt=Qiyun.Read(b.GetExtend(),out _);debt.Burden=8;b.GetExtend().GetOrAddComponent<Qiyun>()=debt;
        }
        """
        before+=(here/'adverse.inc').read_text()
    if stage==6:
        setup+=(here/'students.inc').read_text()+(here/'give.inc').read_text()
        before="""
        if(i==2||i==3)Give(person,i==2?ItemShapes.Stone:ItemShapes.Silk,"旧料");
        if(basis=="v4.quiet_song")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Weaken,15,a);
        if(basis=="v4.resonate"){
          EquipSchool(b.GetExtend(),0);b.GetExtend().GetComponent<CultivationPracticeState>().rhythm.Reserve=0;
        }
        if(basis=="v4.stone_swap"){
          Ready(b,center+Vector2.right*44);b=Human(GroundAt(2),2,"执白").Base;b.setKingdom(a.kingdom);
          Stay(b,aim);a.clearAttackTarget();
        }
        if(basis=="v4.cross_sea"||basis=="v4.water_step")for(int dy=-3;dy<=3;dy++)GroundAt(-1,dy).setTileTypes(TileLibrary.shallow_waters,null);
        if(basis=="v4.resonate")b.GetExtend().GetComponent<CultivationPracticeState>().rhythm.Recovery=2;
        if(basis=="v4.shift_view"||basis=="v4.unroll"){
          for(int dy=-4;dy<=4;dy++)GroundAt(-1,dy).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
        }
        if(basis=="v4.fill_eyes"||basis=="v4.track")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,15,b);
        if(basis=="v4.shift_view"){GroundAt(-4,1).setTileTypes(TileLibrary.hills,null,true);Ready(b,center+Vector2.right*40);}
        """
        before+=(here/'lessons.inc').read_text()
        after='if(basis=="v4.shift_view"){GroundAt(-4,1).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);GroundAt(2).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);}'
    if stage==7:
        setup+=workshop(omens)
        before=(here/'intervene.inc').read_text()
        after='if(visitor!=null)Ready(visitor,center+Vector2.right*40);if(i==5&&Doll(person)!=null)Ready(Doll(person),center-Vector2.right*39);'
    if stage==8:
        setup+=living(omens)
        before=(here/'hospitality.inc').read_text()
        after='foreach(var visitor in household)Ready(visitor,center-Vector2.right*37);if(i==0&&ResidentOf(person)!=null)Ready(ResidentOf(person),center-Vector2.right*36);'
    if stage==9:
        setup+=trade(omens)
        before=(here/'bargain.inc').read_text()
        after='if(guest!=null)Ready(guest.Base,center-Vector2.right*38);'
    if stage==10:
        setup=beast(setup)
        before=(here/'claws.inc').read_text()
        after='if(basis=="v4.cloud_step"||basis=="v4.rainbow_pass")GroundAt(-2).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);'

    if stage==11:
        setup=academy(setup)
        before=(here/'circles.inc').read_text()
        after='if(guest!=null&&guest.isAlive())Ready(guest,center+Vector2.right*42);'
    if stage==12:
        from arms import melee,tapes
        setup=knight(setup)
        if picks and picks[0] in melee:return setup,tapes(tag,output)
        before=(here/'banner.inc').read_text()
        after='foreach(var member in lineMates)Ready(member,center-Vector2.right*43);'
    data=json.loads((output/'catalog/all.json').read_text())
    old_ids={r['key'] for r in json.loads((output.parent/'fifth/catalog/catalog.json').read_text())} if mode=='new' else set()
    body=(here/'screen.script').read_text()
    if stage==11:
        body=body.replace('  int start=frameNo,','  if(basis=="v4.mind_join")b.setMana(1,false);\n  int start=frameNo,')
        body=body.replace('var row=new{school,','var row=new{allyUse=b.GetExtend().HasCultisys<Magic>(),allyMana=b.getMana(),school,')
        body=body.replace('  var handle=ResolveMove(person,id);','  Check(Learned(person).Contains(id),"未写入知识 "+id+" "+slot+" "+tier);var handle=ResolveMove(person,id);')
    if stage==4:
        body=body.replace('var person=Adept(i,tier);','''bool forming=basis=="v4.raise_dead"||basis=="v4.feed_gu";
  var person=forming?House(i-1):Adept(i,tier);if(forming)Source(person);''')
    if stage==7:
        body=body.replace('  if(help)b.setHealth(Math.Max(1,b.getMaxHealth()/3));','  if(visitor!=null){visitor.setHealth(Math.Max(1,visitor.getMaxHealth()/4));visitor.clearAttackTarget();}if(basis=="v4.melt_pill")a.setHealth(a.getMaxHealth()/3);if(help)b.setHealth(Math.Max(1,b.getMaxHealth()/3));')
    if stage==8:
        body=body.replace('  if(help)b.setHealth(Math.Max(1,b.getMaxHealth()/3));','  if(i==3||i==4)foreach(var diner in household){diner.setHealth(diner.getMaxHealth()/4);diner.GetExtend().GetCultisys<Xian>().wakan=0;}if(help)b.setHealth(Math.Max(1,b.getMaxHealth()/3));')
    clips=[]
    for path in (picks or paths):
        volume=data['volumes'][path]
        if mode=='tier':
            items=[('tier',j)for j in range(5)]
        elif mode=='upper':
            items=[('tier',j)for j in range(5,10)]
        elif mode=='forms':
            items=[('form'+str(j),3) for j in range(sum(x['extra']for x in volume['forms']))]
        elif mode=='mix':
            items=[('mix'+str(j),2)for j in range(6)]
            rig=old[old.index('int branch=5;'):old.index('try{\n lens=')].replace('int branch=5;','int branch=0;')
            rig=rig.replace('new[]{"pierce_on_damage"}','new[]{Array.IndexOf((string[])Static("Combat.SkillV4.SpellV4Catalog","AffixOptions",id),"pierce_on_damage")>=0?"pierce_on_damage":"gather_force"}')
            mix='branch=i;id=Vary(int.Parse(slot.Substring(3)));Learn(person,id);'
        elif mode.startswith("one"):
            items=[(k,3)for k in volume['lessons'] if k[3:] in mode[3:].split(",")]
        elif mode=='new':
            items=[(k,2)for k in volume['lessons'] if k not in old_ids]
        else:
            items=[(k,2)for k in volume['lessons']]
        if stage in (11,12) and mode not in ('tier','upper'):
            items=[(k,7)for k,t in items]
        clips.extend(path+'/'+slot+'/'+str(tier) for slot,tier in items)
    values={'RIG':rig,'BEFORE':before,'AFTER':after,'MIX':mix,'TAPES':','.join(map(json.dumps,clips)),
            'LENS':'7.64f' if mode in ('tier','upper','mix') else '5.65f',
            'CAPTURE':'true','DURATION':'4.85' if mode in ('tier','upper','mix') else '2.55'}
    for k,v in values.items():body=body.replace('__'+k+'__',v)
    return setup,body

def holy(setup,omens):
    src=(omens.parents[1]/'SpellDemos/verify_yuanshen_admission.script').read_text()
    f=src[src.index('CoreFormationSnapshot Formation()'):src.index('ActorExtend Make(')]
    return 'using Cultiway.Core.Semantics;\n'+setup+(omens/'lineage.inc').read_text()+(omens/'sect.inc').read_text().replace('void EquipSchool','void Civic')+f+(here/'temple.inc').read_text()

def workshop(omens):
    return (here/'students.inc').read_text().split('// 只准备')[0]+(omens/'sign_craft.inc').read_text().split('Entity Deploy')[0]+(here/'craft.inc').read_text()

def living(omens):
    return (here/'students.inc').read_text().split('// 只准备')[0]+(omens/'sign_craft.inc').read_text().split('Entity Deploy')[0]+'Entity ToolOf'+(here/'craft.inc').read_text().split('Entity ToolOf')[1].split('Entity Ore')[0]+(here/'living.inc').read_text()

def trade(omens):
    return (here/'students.inc').read_text().split('// 只准备')[0]+(omens/'sign_craft.inc').read_text().split('Entity Deploy')[0]+'Entity ToolOf'+(here/'craft.inc').read_text().split('Entity ToolOf')[1].split('object Device')[0]+(here/'trade.inc').read_text()

def beast(setup):
    return setup[:setup.index('ActorExtend Adept(')]+(here/'beasts.inc').read_text()+'''
ActorExtend Adept(int n,int tier)=>BeastAdept(n,tier);
'''

def academy(setup):
    setup=setup[:setup.index('ActorExtend Adept(')]
    setup=setup.replace('"KnownRecipes",disciple,false','"KnownRecipes",disciple,true').replace('for(int j=0;j<7;j++){','for(int j=0;j<12;j++){')
    setup=setup[:setup.index('float Energy(')]+'float Energy(ActorExtend p,int n)=>p.Base.getMana();\n'+setup[setup.index('string ComposeArt('):]
    return setup+(here/'academy.inc').read_text()

def knight(setup):
    setup=setup[:setup.index('ActorExtend Adept(')]
    begin='using Cultiway.Content.KnightCombat; using Cultiway.Content.Skills; using Cultiway.Core.Visuals.ActorActions;\n'
    setup=setup[:setup.index('float Energy(')]+'float Energy(ActorExtend p,int n)=>p.GetCultisys<Knight>().vigor;\n'+setup[setup.index('string ComposeArt('):]
    setup=setup.replace('"KnownRecipes",disciple,false','"KnownRecipes",disciple,null').replace('for(int j=0;j<7;j++){','for(int j=0;j<12;j++){')
    return begin+setup+(here/'knights.inc').read_text()
