"""实机开局一次布置，战斗过程只读。参数依次为卷、两门、境界、初始生命上限、间隔与种子。"""
from pathlib import Path
from books import books
here=Path(__file__).resolve().parent
def play(setup,stage,index,args,experience):
    other,grade,hp,space,seed,*conditions=args
    enemy=books[stage].split().index(other)
    weapon=stage==12
    if not weapon:setup="using Cultiway.Content.Skills;\n"+setup
    source=(here/'encounter.script').read_text()
    if stage==4 and (index==1 or enemy==1):setup=setup.replace('Trust(person);return;','BindSouls(person);return;')
    values={'FIRST':str(index),'SECOND':str(enemy),'LEVEL':grade,'HP':hp,'GAP':space+'f','SEED':seed,'STAGE':str(stage),
        'ENERGY':{10:'p.GetCultisys<Yao>().yao_power=500;',11:'a.setMana(a.getMaxMana());',
            12:'p.GetCultisys<Knight>().vigor=a.stats[BaseStatses.MaxVigor.id];'}.get(stage,'p.GetCultisys<Xian>().wakan=5000;'),
        'LESSONS':'if(index>=6)Initiate(p,index,tier);' if weapon else 'Initiate(p,index,tier);',
        'PARTNER':'','YARD':str('yard'in conditions).lower(),'TEMPER':'a.removeTrait("peaceful");' if 'armed' in conditions else '',
        'FOE':'"mad"' if stage==10 or "hostile" in conditions else 'AssetManager.actor_library.get("wolf").kingdom_id_wild'}
    if stage==4:values['PARTNER']='''if(index>=2&&Partner(p) is { } pet){
    pet.setKingdom(a.kingdom);Ready(pet,a.current_position+Vector2.up*.92f);pet.cancelAllBeh();
  }'''
    values['EXPERIENCE']=experience
    values['MONTHS']=84 if experience else 0
    if experience:
        assert stage not in (11,12)
        source=source[:source.index('  __LESSONS__')]+source[source.index('  Ready(a,center+'):]
        values['EXPERIENCE']+='''
 Experience(left,firstArt);Experience(right,secondArt);
 for(int m=1;m<=months;m++){
  foreach(var p in new[]{left,right})Static("Skills.SkillStudy","NotifyCultivation",p);
  for(int k=0;k<4;k++)Static("Skills.SkillStudy","ProcessCreation");
  map.map_stats.world_time+=31*WorldCalendar.DaySeconds;
  await Game.NextFrame();
  if(m==1||m==16||m==48||m==months)
    course.Add(new{month=m,left=Learned(left).ToArray(),right=Learned(right).ToArray()});
 }'''
    for k,v in values.items():source=source.replace('__'+k+'__',str(v))
    return setup,source
