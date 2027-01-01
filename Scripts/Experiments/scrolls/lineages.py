"""把同一次实际学习送入已有的洞天与入册验证入口。不会给来客或回场者重新教授。"""
import sys, pathlib, re, json
import joins,duels
p=joins.p
base=p.script
links=('blade_chorus','blood_temper','echo_song','bolt_forging','vigor_blade','spirit_body','aether_house')
chapters=list(p.reference()['volumes'])[:14]+['common','loose']
def grant(key):
    if key in chapters:
        src=duels.script(next(duels.jobs([46 if key in ('loose','common')else 39])))
        prefix=src[:src.index('var indexOfPages=')]
        a=prefix.index('string[] elements=');b=prefix.index(';',a)
        prefix=prefix[:a]+'string[] elements={"'+key+'"}'+prefix[b:]
        required=duels.master([key])
        return prefix+required+'\ntry{\n', 'var owner=Adept(0,4);var verified=Master(owner,0);var skill=verified[0];\n'
    src=joins.script('join-'+key+'-cast')
    prefix=src[:src.index('try{\n if(capture){lens=')]
    prefix=prefix.replace('var aim=center+','var oldAim=center+')
    lesson=src[src.index(' // 合参前先授'):src.index(' var b=guard?')]+src[src.index(' Learn(person,basis);Learn(person,aid);'):src.index(' if(withdrawn&&route')]
    if key=='blood_temper':
        lesson=lesson[:lesson.index(' var other=PartnerAt(0,0);')]+lesson[lesson.index(' Learn(person,basis);Learn(person,aid);'):]
    prefix+='async Task<(ActorExtend,string,string[])> TrainPair(){\n var aim=oldAim;\n'+lesson+'''
 a.data.stamina=100;
 person.GetCultisys<Xian>().wakan=3000;
 await Frames(3);
 return (person,id,new[]{basis,aid,id});
}
'''
    return prefix,'var (owner,skill,verified)=await TrainPair();\n'
def ledger(key):
    head,learn=grant(key)
    seed=base('ledger-3-sabre')
    credit=seed[seed.index('// 先按本门'):seed.index('var owner=Adept(')]
    fresh=seed[seed.index('Ready(person,center);'):seed.index('var verified=Master')]
    roll=seed[seed.index('string[] IndexOf(ActorExtend'):]
    roll=roll.replace('school=elements[1]','school="'+key+'"')
    roll=roll.replace('Check(before.Contains(skill),','Check(verified.All(before.Contains),')
    roll=roll.replace('"未能回城 "+cause','"未能回城 "+cause+" / "+string.Join("|",owner.GetItems().Select(e=>e.ToString()+" "+string.Join(",",e.GetComponentTypes().Select(t=>t.Name))+" "+e.Tags))')
    if key in ('echo_song','blood_temper','vigor_blade','bolt_forging'):
        fresh+='''
// 法宝仍在地图上飞行时不能入册。通过同一卸下入口归匣，在原物撤回后才测试常住名册。
var flying=owner.GetItems().Where(q=>q.HasComponent<ArtifactManifestation>()).ToArray();
if(flying.Length>0){
 Check(T("Persistence.WorldObjectSaveService").GetMethod("BlockedBy",F).Invoke(null,new object[]{owner})!=null,"显化中未拦");
 foreach(var weapon in flying)Check(owner.UnequipArtifact(weapon,true),"未收器");
 Config.paused=false;
 await Game.WaitUntil(()=>flying.All(e=>!e.HasComponent<ArtifactManifestation>()),240);
 Config.paused=true;
 Check(flying.All(e=>owner.GetItems().Contains(e)),"收器遗失");
}
int heldTools=owner.GetItems().Count(q=>q.HasComponent<Artifact>());
'''
        roll=roll.replace('var after=IndexOf(back.GetExtend());','var after=IndexOf(back.GetExtend());Check(heldTools==back.GetExtend().GetItems().Count(q=>q.HasComponent<Artifact>()),"回场器物数不符");')
    return head+credit+learn+'var person=owner.Base;\n'+fresh+roll
def chamber(key):
    head,learn=grant(key)
    seed=base('scene-3-sabre-4-quiet-draw_cut')
    action=seed[seed.index('// 洞天内出手'):]
    action=action.replace('var owner=Adept(1,4);',learn)
    action=action.replace('var mantra="v4.draw_cut";Learn(owner,mantra);','var mantra=skill;')
    # MeetResidents 创建遭遇时马上运行第一拍。先让双方等待脚本的这一次请求，避免自动抢先用掉同一份琴意。
    action=action.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);',"""
var entranceDelay=(IDictionary)Read(battle,"Recovery");
entranceDelay[rider.id]=(double)Read(time,"LocalTime")+.01d;
entranceDelay[enemy.id]=(double)Read(time,"LocalTime")+12d;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);
""")
    action=action.replace('var shot=Read(local,"FixedCast");',"""
var shot=Read(local,"FixedCast");
Put(local,"Next",Math.Max((double)Read(local,"Next"),(double)Read(time,"LocalTime")+12d));
""")
    action=action.replace('var phase=new List<string>();','''Check(shot!=null&&Read(shot,"ability")?.ToString()==mantra,"并非此次试招 "+(shot==null?"无在场招式":Read(shot,"ability")?.ToString())+" / "+mantra);
var phase=new List<string>();''')
    action=action.replace('Energy(owner,1)','Fuel()').replace('Energy(owner,0)','Fuel()')
    action=action.replace('int hp=enemy.getHealth();','''float Fuel()=>owner.HasCultisys<Knight>()?owner.GetCultisys<Knight>().vigor:owner.GetCultisys<Xian>().wakan;
float magic=owner.Base.getMana();
int hp=enemy.getHealth();''')
    action=action.replace('var marks=new{other,','var site=Read(shot,"Local");var marks=new{gone=Read(site,"MissingTarget"),blocked=Read(site,"UnavailableSlot"),other,')
    action=action.replace('other,id,mantra,phase,continuation,paid,','other,id,mantra,phase,continuation,paid,remaining=Fuel(),net=energy-Fuel(),magic=magic-owner.Base.getMana(),')
    if key in ('blade_chorus','echo_song'):
        action=action.replace('Join(enemy,16*32+19);','Join(enemy,16*32+16);')
    if key not in ('vigor_blade','spirit_body'):
        action=action.replace('Join(enemy,16*32+15);','Join(enemy,16*32+18);')
    if key in ('blade_chorus','echo_song','spirit_body','vigor_blade'):
        action=action.replace('Check(paid>0&&marks.lost','Check(continuation.Count>0&&paid>0&&marks.lost')
    # 验证固定阵在主图时，不能把同一份实物借给在洞天内的主人。
    if key=='aether_house':
        action=action.replace('Check((bool)Call(team,"UseHandle",local,to,ability,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null),"战场未受理 "+mantra);',
           '''bool released=(bool)Call(team,"UseHandle",local,to,ability,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null);
Check(!released && energy==Fuel() && magic==owner.Base.getMana(),"借用了不在场的旗");
return new{other,id,mantra,released,paid=energy-Fuel(),spent=magic-owner.Base.getMana(),frozen=Equals(frozen,Read(hold,"LocalTime"))};''')
        action=action[:action.index('float paid=energy-')] +action[action.index('}catch(Exception detail)'):]
    if key in ('blade_chorus','echo_song'):
        script=(joins.here/'reserves.inc').read_text()
        action=action.replace('var rider=owner.Base;',script+' InspectOffer(owner,"入内前");\nvar rider=owner.Base;')
        action=action.replace('int hp=enemy.getHealth();','InspectOffer(owner,"入内后");int hp=enemy.getHealth();')
        action=action.replace('x=>phase.Add(x.Kind+" "+x.Target+" "+x.Amount)','x=>{if(offerings.Count<8)InspectOffer(owner,x.Kind.ToString());phase.Add(x.Kind+" "+x.Target+" "+x.Amount);}')
        action=action.replace('var marks=new{gone=', 'FileOf("backing",offerings);var marks=new{gone=')
    action=action.replace('&&marks.lost>0','&&phase.Any(x=>x.StartsWith("Released"))&&marks.lost>0')
    return head+action
def script(tag):
    group,key=tag.split('-',1)
    return (chamber if group=='chamber'else ledger)(key)
def batches():
    for k in links:
        yield 'chamber-'+k
        yield 'recall-'+k
    for k in chapters:yield 'recall-'+k
if __name__=='__main__':
    p.record.script=script
    tags=list(batches())
    if 'draft'in sys.argv:
        for t in tags:(p.out/(t+'.check')).write_text(script(t))
    else:p.run(sys.argv[1:]or tags)
