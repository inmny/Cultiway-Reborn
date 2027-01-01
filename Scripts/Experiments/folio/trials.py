"""洞天、回城、换档和自主斗法沿用固定镜头样本的人物与依托准备。"""
from pathlib import Path
from books import books
from movies import screen
here=Path(__file__).resolve().parent
def trial(tag,setup,old,omens,out):
    family,number,path,*args=tag.split('-')
    stage=int(number)
    n=books[stage].split().index(path)
    tier=9 if stage in (11,12) else 4
    arms=stage==12 and n<6
    tag='b'+number+'-tier-'+path
    setup=screen(tag,setup,old,omens,out)[0]
    rank=tier if not args or family=="duel" else int(args[0])
    learn=f'Initiate(owner,{n},{rank})'
    if arms:
        learn=f'(string)Read( ((Array)((IDictionary)T("KnightCombat.KnightLessons").GetField("Books",F).GetValue(null))[groups[{n}]]).GetValue(2),"Key")'
    if family=='scene':
        # 设局与入场沿用主图相同坐标、旁界停钟的试场。
        text=(omens/'dao_worlds.script').read_text()
        text=text.replace('Adept(5,4)',f'Adept({n},{rank})').replace('Initiate(owner,5,4)',learn)
        text=text.replace('Energy(owner,3)',f'Energy(owner,{n})')
        text=text.replace('var standby=','''if(enemy.kingdom==rider.kingdom)enemy.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("human").kingdom_id_wild));
var standby=''')
        if arms:
            if 'diagonal' in args:text=text.replace('Join(enemy,16*32+19)','Join(enemy,17*32+19)')
            # 演武时由正式的协同入口接手持械行动、回报与冷却，不自行拼接后招。
            if 'human' in args:
                text=text.replace('var enemy=PartnerAt(1,0);','var enemy=Dummy(center+Vector2.right);')
            gap=int(args[1]) if len(args)>1 else [1,2,5,1,5,6][n]
            text=text.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);','''
// 预置双方进入场地时尚有少量收势，免得第一拍自主攻击早于试招。
// 先测收势中会被拒绝，再随当地时间等到出手机会。没有移除或改短冷却。
Config.setWorldSpeed("x1",false);
var delay=(IDictionary)Read(battle,"Recovery");double originTime=(double)Read(time,"LocalTime");
delay[rider.id]=originTime+.032;delay[enemy.id]=originTime+.147;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);''')
            text=text.replace('Join(enemy,16*32+19)',f'Join(enemy,16*32+{13+gap})').replace('Join(enemy,17*32+19)',f'Join(enemy,17*32+{13+gap})')
            text=text[:text.index('var order=')]+'''var ready=ResolveMove(owner,mantra);
var team=Read(space,"Combat");
int hp=enemy.getHealth();float energy=Energy(owner,0);
int used=(int)Read(battle,"WeaponUses");
bool Send()=>(bool)Call(team,"Combined",rider,enemy,ready,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData));
Check(!Send()&&energy==Energy(owner,0),"提前起手或预扣");
Call(time,"SetPaused",false);Config.paused=false;
await Game.WaitUntil(()=>(double)Read(time,"LocalTime")>=originTime+.037,400);Config.paused=true;
var accepted=(bool)Call(team,"Combined",rider,enemy,ready,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData));
if(!accepted){
 var formation=((IDictionary)Read(team,"people")).Values.Cast<object>().First(x=>Read(x,"Body")==from);
 var standing=Activator.CreateInstance(T("Combat.BattleOrder"),F,null,new[]{scene,from,to,outlet},null);
 var use=(ActiveAbilityTarget)Activator.CreateInstance(typeof(ActiveAbilityTarget),F,null,
   new object[]{standing,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData)},null);
 throw new Exception("兵器未受理 "+Newtonsoft.Json.JsonConvert.SerializeObject(new{
   block=ActiveAbilityService.ResolveControlState(owner,ready).BlockReason.ToString(),
   prior=Call(team,"Busy",formation),clock=Read(scene,"Time"),next=Read(formation,"Next"),
   order=Call(standing,"Valid",rider),can=ActiveAbilityService.CanUse(owner,ready,use),
   from=Read(from,"Foot").ToString(),to=Read(to,"Foot").ToString()}));
}
float paid=energy-Energy(owner,0);
var shot=Read(from,"Weapon");
var lead=((IDictionary)Read(team,"people")).Values.Cast<object>().First(x=>Read(x,"Body")==from);
var follow=Read(lead,"Follow") as Cultiway.Content.Visuals.PixelFx.PixelWorldCast;
var receipts=new List<string>();
var history=Read(from,"WeaponResult") as Action<Cultiway.Core.Skills.Spells.SpellEvent>;
Action<Cultiway.Core.Skills.Spells.SpellEvent> watch=e=>receipts.Add(e.Kind.ToString()+" "+e.Amount+" "+e.Target);
Put(from,"WeaponResult",history+watch);
var releases=new List<string>();
Put(follow,"OnFollowRelease",new Action<string,Cultiway.Core.Skills.Spells.SpellEventKind>((name,k)=>releases.Add(name+" "+k)));
int already=(int)Read(scene,"FollowUps");
'''+text[text.index('Call(time,"SetPaused",false);Config'):]
            text=text.replace('ended=Read(shot,"Ended")','ended=shot!=null&&!ReferenceEquals(Read(from,"Weapon"),shot), chain=(int)Read(scene,"FollowUps")-already, receipts,releases,steps=follow?.Facts.Select(x=>x.Phase).Take(12).ToArray(), count=Convert.ToInt32(Read(battle,"WeaponUses"))-used')
            text=text.replace('(int)Read(battle,"WeaponUses")','Convert.ToInt32(Read(battle,"WeaponUses"))')
        else:
            text=text.replace('await Game.WaitUntil(()=>(double)Read(time,"LocalTime")>=until,1600);',
                'await Game.WaitUntil(()=>(double)Read(time,"LocalTime")>=until&&((bool)Read(shot,"Ended")||(double)Read(time,"LocalTime")>until+24),2700);')
        return setup,text
    if family=='study' or 'earned' in args:
        clue={
          3:'''
if(i==1){
 if(person.Base.hasWeapon())person.Base.equipment.weapon.takeAwayItem();
 person.Base.equipment.setItem(map.items.generateItem(AssetManager.items.get("axe_iron"),pTries:0,pActor:person.Base),person.Base);
 person.Base.setStatsDirty();person.Base.updateStats();
}
if(i==2)Mark(person,CoreFormationAtoms.PathBody.id);
if(i==3)Mark(person,CoreFormationAtoms.StructureSpiritual.id);
if(i==4)Mark(person,CoreFormationAtoms.PathIllusion.id);
if(i==5)person.Base.city.setLeader(person.Base,false);
if(i==6)person.Base.addTrait(ActorTraits.StarHeart.id);
''',
         31:'''
if(i==0)person.Base.addTrait(ActorTraits.Mercy.id);
if(i==1)Ready(person.Base,hostTemple.current_position+Vector2.left);
if(i==2)Mark(person,CoreFormationAtoms.TransformMysteriousYin.id);
if(i==3)Human(GroundAt(3),0,"小徒").E.AddRelation(new MasterApprenticeRelation{
   Master=person.E,Intimacy=40,RelationTypeId=MasterApprenticeTypes.Nominal.id});
if(i==4)Mark(person,CoreFormationAtoms.ReturningSoul.id);
''',
         9:'''
if(i>=6)person.Base.addTrait(new[]{ActorTraits.KeepShop,ActorTraits.Freight,ActorTraits.Underwrite}[i-6].id);
'''}.get(stage,'')
        if stage==3:setup=setup.replace('if(path==0||path==1)Wear','if(path==0)Wear')
        experience=(here/'experience.inc').read_text().replace('__CLUE__',clue)
        if family=='study':
            level=int(args[0]) if args else 2
            # 尚无金丹的两级，只试兵器线索，不借丹纹入道。
            size='2' if stage==3 and level<2 else 'elements.Length'
            return setup,((here/'study.script').read_text().replace('__EXPERIENCE__',experience)
                          .replace('__STUDENTS__',size).replace('__GRADE__',str(level)))
    if family=='ledger':
        text=(here/'ledger.script').read_text()
        return setup,text.replace('__FIRST__',learn).replace('__N__',str(n)).replace('__RANK__',str(rank))
    if family=='duel':
        from encounters import play
        return play(setup,stage,n,args,experience if 'earned' in args else '')
    raise ValueError(tag)
