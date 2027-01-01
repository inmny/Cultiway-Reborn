"""预置完整所学和对敌关系。镜头只跟随，不补发招式，不续仇，不回填生命。"""
import json,sys,functools
from pathlib import Path
import reprise as p
from books import books
import appendix
here=Path(__file__).resolve().parent
plan=[
 (3,'sabre sword','mind mirage','mandate body','astral sabre'),
 (4,'spectre crimson','ossuary brood'),(5,'hostility maw','tempter weal'),
 (31,'altar vow','reverie causes','rebirth vow'),
 (6,'strings stones','script landscape','balance footpath'),
 (7,'elixir healer','forge seal','array doll'),
 (8,'garden beasts','hive tea','wine kitchen','loom wine'),
 (9,'lots compass','sky sap','smelt pulp','market convoy','pledge lots'),
 (10,'talon fang','plume hide','antler tails','flood moonfox','sunbird flood'),
 (11,'elements evocation','defence summoning','necromancy alteration','telepathy arcana'),
 (12,'knblade knpike','knshield knaxe','knmaul knbow','vitality company'),
 (17,'metal wood','water fire','earth wind','ice poison','yin yang','space time','chaos lightning'),
 (18,'common loose'),(19,'astral sky','brood hive','lightning elements')]
roster=[(n,*pair.split()) for n,*group in plan for pair in group]
db=p.catalog()
old=p.shoot.take.original
def jobs(numbers=(),limit='reg',seed=3471,space=5.4,options='yard'):
    for j,(n,a,b) in enumerate(roster):
        if numbers and j not in numbers:continue
        hp=int(limit)if limit!='reg'else (0 if n in (10,11) else 146 if n==12 else (354 if n in (3,4,5,17)else 246))
        yield f'fight-{j}-{a}-{b}-{hp}-{space}-{seed+j*13}-{options}'
def preset(k,tier):
    n=p.book.get(k)
    if n is None:n=next((i for i,b in books.items() if k in b.split()),None)
    if n is None:return None
    return old(f'duel-{n}-{k}-{k}-{tier}-0-5-41-yard-hostile-armed')
def pair(n,a,b,tier,hp,gap,seed,flags):
    main=n if n not in (17,18,19)else (9 if a=='astral'else 8 if a=='brood'else 11 if b=='elements'else 3)
    keys=books[main].split();first=a if a in keys else keys[0];second=b if b in keys else keys[1]
    src=old('-'.join(map(str,['duel',main,first,second,tier,hp,gap,seed,*flags,'hostile','armed'])))
    src=src.replace('Reserve=1,Choice=1','Reserve=3,Choice=1')
    if n in (17,18):
        src=src.replace('EquipSchool(student,n);return student;', 'return student;')
    if n in (17,18,19):
        i=src.index('string[] elements=');j=src.index(';',i)
        src=src[:i]+'string[] elements={"'+a+'","'+b+'"}'+src[j:]
        src=src.replace('var firstArt='+str(keys.index(first))+';var secondArt='+str(keys.index(second))+';', 'var firstArt=0;var secondArt=1;')
    if n==19 and a=='astral':
        src=src.replace('EquipSchool(student,n);return student;', 'if(n==1)EquipSchool(student,2);return student;')
    if n==19 and a=='brood':
        template=preset('brood',4)
        extra=template[template.index('CultibookAsset Volume('):template.index('Entity Trust(')]
        extra+=template[template.index('void EquipSchool(ActorExtend person,int path)'):template.index('float Stock(ActorExtend')].replace('void EquipSchool(','void Raise(').replace('Trust(person);','')
        src=src.replace('EquipSchool(student,n);return student;', 'if(n==0)Raise(student,3);else EquipSchool(student,2);return student;')
        src=src.replace('const string V4=',extra+'const string V4=')
    if n==19 and b=='elements':
        src=src.replace('var left=Adept(firstArt,tier);','var left=Student(4,4);left.SetPowerLevel(Cultisyses.Xian.PowerLevels[4]);')
        src=src.replace('float Energy(ActorExtend p,int n)=>','float Energy(ActorExtend p,int n)=>p.HasCultisys<Xian>()?p.GetCultisys<Xian>().wakan:')
        src=src.replace('  a.setMana(a.getMaxMana());\n  var h=', '  if(p.HasCultisys<Xian>())p.GetCultisys<Xian>().wakan=5000;else a.setMana(a.getMaxMana());\n  var h=')
    if 'reverse' in flags:
        src=src.replace('second.setKingdom(map.kingdoms_wild.get("mad"));','first.setKingdom(map.kingdoms_wild.get("mad"));',1)
    if 'shore' in flags:
        start=src.index(' for(int x=-22;x<=22;x++)')
        stop=src.index(' await Frames(5);',start)
        src=src[:start]+"""
 // 同一片曲岸与疏林。树、浅滩和南岸由地图实物形成，人物能跨过浅水或自行离开。
 for(int u=-19;u<=19;u++)for(int v=-12;v<=12;v++){
   var plot=GroundAt(u,v);
   if(plot==null)continue;
   float curve=(float)Math.Sin((u-2)*.29f)*1.35f+(float)Math.Cos(u*.63f)*.83f;
   if(v<=-6.4f+curve){
      if(plot.building!=null)plot.building.removeBuildingFinal();
      plot.setTileTypes(v<=-8.63f+curve?TileLibrary.close_ocean:TileLibrary.shallow_waters,null,true);
   }else if(!plot.Type.ground||plot.Type.block||plot.Type.damage_units)
       plot.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
 }
 foreach(var q in new[]{(-11,-1),(-10,0),(-9,4),(-6,6),(-8,3),(2,6),(4,6),(7,4),(9,1),(10,4),(13,-3),(-15,2)}){
   var plot=GroundAt(q.Item1,q.Item2);
   if(plot!=null&&plot.Type.ground&&!plot.hasBuilding())map.buildings.addBuilding("tree_green_1",plot,pCheckForBuild:false);
 }
 map.buildings.checkContainer();
""" +src[stop:]
    return src
def master(keys):
    known=db['volumes']
    items={}
    for k in keys:
        if k in ('loose','common'):
            members=[spell for code,lines in appendix.banks().items() if code!='rivers' for school,spell in lines if school==k]
            # 仅有世界操作的术不参与斗法但保留所学。其他卷另有独立的入门考核。
            items[k]=members
        else:
            book=known[k]
            items[k]=list(dict.fromkeys([*book['lessons'],
                *(form['id']if form.get('id')else book['joins'][i]['key'] for i,form in enumerate(book['forms'])),
                *(v['key'] for v in book.get('variations',[]))]))
    spec=','.join('{"'+k+'",new string[]{'+','.join(map(json.dumps,ids))+'}}'for k,ids in items.items())
    return (here/'duel_lesson.inc').read_text().replace('__REQUIRED__',spec)
def script(tag):
    _,sample,a,b,hp,gap,seed,*flags=tag.split('-')
    n=roster[int(sample)][0]
    tier=9 if n in (11,12)or b=='elements'else 4
    src=pair(n,a,b,tier,hp,gap,seed,flags)
    src=src.replace('try{\n// 入场前',master([a,b])+'\ntry{\n// 入场前')
    i=src.index('  var a=p.Base;int index=')
    i=src.index('\n',i)
    j=src.index('  Ready(a,center+',i)
    src=src[:i]+'''
  var verified=Master(p,index);
'''+src[j:]
    if 'company' in (a,b):
        src=src.replace('  var verified=Master(p,index);','''
  if(elements[index]=="company"){
    var fellow=Adept(5,tier);
    fellow.Base.setKingdom(a.kingdom);
    Ready(fellow.Base,center+Vector2.right*(a==first?-4:4)+Vector2.up*1.21f);
    fellow.Base.cancelAllBeh();fellow.Base.attack_timer=0;
  }
  var verified=Master(p,index);''')
    if n==19 and a=='brood':
        src=src.replace('  a.removeTrait("peaceful");','''  if(index==0&&Partner(p) is {} gu){gu.setKingdom(a.kingdom);Ready(gu,a.current_position+Vector2.up);gu.cancelAllBeh();}
  a.removeTrait("peaceful");''')
    if n==8 or n==19 and b=='hive':
        src=src.replace('  a.removeTrait("peaceful");','''  if(elements[index] is "beasts" or "hive" && ResidentOf(p) is {} pet){
    pet.setKingdom(a.kingdom);Ready(pet,a.current_position+Vector2.down);pet.cancelAllBeh();
  }
  a.removeTrait("peaceful");''')
    if n==7 and 'doll'in(a,b):
        src=src.replace('  a.removeTrait("peaceful");','''  if(elements[index]=="doll" && Doll(p) is {} tool){
    tool.setKingdom(a.kingdom);Ready(tool,a.current_position+Vector2.up);tool.cancelAllBeh();
  }
  a.removeTrait("peaceful");''')
    if 'retinue'in flags and n==4:
        # 两边都带着实际结契的子体。只在进场前预设体魄，开战后由契主和子体自行寻敌与离场。
        src=src.replace('pet.setKingdom(a.kingdom);Ready(pet,a.current_position+Vector2.up*.92f);pet.cancelAllBeh();','''
    pet.setKingdom(a.kingdom);pet.addTrait("super_health");pet.setStatsDirty();pet.updateStats();
    pet.setHealth(pet.getMaxHealth());Ready(pet,a.current_position+Vector2.up*1.72f+Vector2.right*(a==first?-1.6f:1.6f));
    pet.cancelAllBeh();pet.clearWait();pet.attack_timer=0;
''')
        src=src.replace('learned.Add(new{actor=', '''var servant=Partner(p);
  int available=h.Count(x=>verified.Contains(x.EntryId)&&ActiveAbilityService.ResolveControlState(p,x).CanUse);
  learned.Add(new{verified,available,servant=servant?.id,hp=servant?.getHealth(),actor=''')
        src=src.replace('entrance.Add(new{at,actor=', '''var guard=Partner(person);
     bool activePartner=Static("PracticeShares","Offspring",person,elements[person==left?firstArt:secondArt]=="brood")!=null;
     entrance.Add(new{at,activePartner,guard=guard?.getHealth(),actor=''')
    if 'clans'in flags:
        # 疯狂阵营把自己的契兽也判作仇人。两方改用异族势力，保留进场前已有的契约。
        src=src.replace('map.kingdoms_wild.get("mad")','map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild)')
    if 'adult'in flags:
        src=src.replace('  var verified=Master(p,index);',"""
  // 普通新造生灵可能仍被原版判作幼体；只在准备时跨过成年岁数，之后不干预行为。
  for(int growth=0;growth<12&&a.isBaby();growth++){
      a.data.age_overgrowth+=2;Call(a,"calcAgeStates");
  }
  Check(!a.isBaby(),"未成年，不作本场试招 "+a.id);
  a.clearSprites();a.finishScale();a.setNutrition(1000);a.setStatsDirty();a.updateStats();
  var verified=Master(p,index);
""")
    if 'classics'in flags:
        src=src.replace(" var required=indexOfPages[book];","""
 var required=indexOfPages[book];
 if(book=="common"){
    var indexOfCommon=(string[][])T(V4+"HeavenScrolls").GetField("Common",F).GetValue(null);
    required=required.Concat(indexOfCommon.SelectMany(section=>section.Select(code=>"v4."+code))).Distinct().ToArray();
 }
""")
    if 'lanterns'in flags and a=='spectre':
        # 同场拘下来历不同的魂念。开战后每次借用都按原价消耗，战中不能再补。
        src=src.replace('ArtifactAtoms.SoulJade,ArtifactAtoms.CommandRunes,ArtifactAtoms.EarthCore,ArtifactAtoms.WorldWood','ArtifactAtoms.SoulJade,ArtifactAtoms.WorldWood')
        start=src.index('List<Entity> BindSouls')
        total=3 if 'treble'in flags else 2
        src=src[:start]+src[start:].replace('for(int n=0;n<2;n++){','for(int n=0;n<'+str(total)+';n++){',1)
        src=src.replace('BindSouls(person);return;','var bound=BindSouls(person);Check(bound.Count=='+str(total)+' && bound.All(x=>person.GetOperatingArtifacts().Contains(x)),"未同时御使诸幡");return;')
        src=src.replace('learned.Add(new{actor=', 'learned.Add(new{pledges=Stock(p,index),actor=')
        src=src.replace('learned.Add(new{pledges=Stock(p,index),actor=', '''
  var stores=p.GetItems().Where(it=>it.HasComponent<ArtifactStorageState>()).Select(it=>it.GetComponent<ArtifactStorageState>())
      .Select(s=>new{limit=ArtifactStorageOperations.GetCapacity(s,"soul_essence"),stored=ArtifactStorageOperations.GetAmount(s,"soul_essence")}).ToArray();
  if(elements[index]=="spectre")Check(stores.Length>0&&stores.All(cap=>cap.limit>0&&cap.stored>0&&cap.stored<=cap.limit),"同帧未收魂 "+Newtonsoft.Json.JsonConvert.SerializeObject(stores));
  learned.Add(new{stores,pledges=Stock(p,index),verified,actor=''')
        src=src.replace('var duel=new{months,','float remain=first.isAlive()?Stock(left,firstArt):-1;var duel=new{months,remain,')
    if 'stout'in flags:
        src=src.replace('  a.removeTrait("super_health");','  a.addTrait("super_health");')
    if 'company' in (a,b):
        # 变更入场武备时一并学习相应的完整兵器卷，军阵卷仍按同一套规则核验。
        gear=next((i for i,option in enumerate(('sword','pike','shield','axe','hammer','bow')) if option in flags),None)
        if gear is not None:
            source='int n=i<6?i:i%6;'
            assert source in src
            src=src.replace(source,f'int n=i==7?{gear}:i<6?i:i%6;')
    if 'camp'in flags and 'company'in(a,b):
        src=src.replace('    var fellow=Adept(5,tier);','    for(int companion=0;companion<3;companion++){var fellow=Adept(new[]{5,2,3}[companion],tier);')
        src=src.replace('Vector2.up*1.21f);','Vector2.up*(companion-1)*1.42f+Vector2.right*(a==first?-1:1)*1.44f);')
        src=src.replace('fellow.Base.cancelAllBeh();fellow.Base.attack_timer=0;', 'fellow.Base.cancelAllBeh();fellow.Base.attack_timer=0;}')
    if 'steady'in flags:
        # 同一真实种族和势力的随行者。出场后自行索敌、援护、走动。
        src=src.replace('  var verified=Master(p,index);',"""
  var verified=Master(p,index);
  a.clearWait();a.stopForce();
""")
        src=src.replace('a.cancelAllBeh();a.setStatsDirty();','a.cancelAllBeh();a.clearWait();a.setStatsDirty();')
        src=src.replace('fellow.Base.cancelAllBeh();fellow.Base.attack_timer=0;', 'fellow.Base.cancelAllBeh();fellow.Base.clearWait();fellow.Base.attack_timer=0;')
    if 'aid'in flags and 'common'in (a,b):
        src=src.replace('  a.removeTrait("peaceful");',"""
  if(elements[index]=="common"){
    var helper=Human(GroundAt(-5,2),1,"受伤同道");
    helper.Base.setKingdom(a.kingdom);
    Ready(helper.Base,a.current_position+Vector2.up*1.77f);
    helper.Base.setHealth(System.Math.Max(1,helper.Base.getMaxHealth()/4));
    helper.Base.addStatusEffect("poisoned",5f,false);
  }
  a.removeTrait("peaceful");""")
    if n==7 and 'inlay'in flags:
        items=db['volumes']
        want=[*items['array']['lessons'],'v4.ice_lance','v4.spirit_blade']
        bolt=[*items['doll']['lessons'],'v4.thunder_writ','v4.frost_awl']
        src=src.replace('if(index>=2)Learn(person,"v4.fireball");',"""
 if(index>=4){
    // 先查本门能封存的术。需本人、阵旗或临时取材的部分按正式装载规则排除。
    var shelf=index==4?new string[]{__FIELD__}:new string[]{__DOLL__};
    var pages=((IEnumerable)T("Combat.SkillV4.SpellV4Catalog").GetProperty("Recipes",F).GetValue(null)).Cast<object>()
      .Select(o=>Read(o,"Item1")).ToDictionary(o=>(string)Read(o,"Id"));
    var declared=shelf.FirstOrDefault(k=>pages.ContainsKey(k)&&(bool)Read(Static("Combat.SkillV4.SpellPort","For",pages[k]),"Mounted"));
    Check(declared!=null,"未见可刻录的完整法术");
    Learn(person,declared);
 }else if(index>=2)Learn(person,"v4.fireball");
""".replace('__FIELD__',','.join(map(json.dumps,want))).replace('__DOLL__',','.join(map(json.dumps,bolt))))
        src=src.replace('learned.Add(new{actor=',"""
  var sourceDevice=Static("Crafting.InscribedDevices","Spell",ToolOf(p));
  Check(sourceDevice!=null,"实物缺刻印 "+index);
  string loaded=(string)Read(sourceDevice,"Id");
  learned.Add(new{verified,loaded,imprint=Heading(loaded),actor=""")
    if 'camp'in flags:
        src=src.replace('entrance.Add(new{at,actor=', 'entrance.Add(new{at,company=(int)Static("KnightCombat.KnightLessons","Companions",person),actor=')
        src=src.replace('learned.Add(new{actor=',"""
  // 原版的区块名册按 0.1 秒刷新。开战前移位后只重建名册，不提前让任何一方行动。
  Call(map.sim_object_zones,"recalc");
  int fellowCount=(int)Static("KnightCombat.KnightLessons","Companions",p);
  if(elements[index]=="company")Check(fellowCount>=3,"队列未成 "+fellowCount+" / "+
    string.Join("/",map.units.getSimpleList().Where(z=>z.id!=a.id&&z.isAlive()).Select(z=>
       z.id+":"+z.kingdom?.id+"+"+z.hasWeapon()+"+"+z.isBaby()+"+"+z.GetExtend().HasCultisys<Knight>()+" @"+z.current_position)));
  learned.Add(new{verified,fellowCount,actor=""")
    if 'line' in flags and 'company' in (a,b):
        # 同场测算应召与实际应召分开。留到结账时才读同伴的真实格挡、冲刺与轮射。
        src=src.replace('learned.Add(new{verified,fellowCount,actor=',"""
  float Callers(string key){
   var ability=h.First(x=>x.EntryId==key);
   return (float)Read(ActiveAbilityService.ResolveTacticalProfile(p,ability,a==first?second:first),"Assistance");
  }
  float offered=elements[index]=="company"?Callers("v4.full_attack"):0f;
  if(elements[index]=="company"){
    Check(offered>0&&Callers("v4.beat_drum")==0&&Callers("v4.legion")==offered,"同伴估值不符 "+offered);
  }
  learned.Add(new{offered,verified,fellowCount,actor=""")
        src=src.replace(' Inspect(0);',"""var lines=new Dictionary<object,double>();
 var allSignals=(IEnumerable)T("Concord").GetField("live",F).GetValue(null);
 Inspect(0);""")
        src=src.replace('  foreach(Cultiway.Content.Visuals.PixelFx.PixelWorldCast cast in Flying()){',"""  foreach(object call in allSignals)
   if(!lines.ContainsKey(call)&&(long)Read(call,"chief")==secondId)lines.Add(call,elapsed);
  foreach(Cultiway.Content.Visuals.PixelFx.PixelWorldCast cast in Flying()){""")
        src=src.replace(' var duel=new{months,',""" var response=lines.Select(pairing=>new{at=pairing.Value,guards=Read(pairing.Key,"Guards"),shots=Read(pairing.Key,"Shots"),
    charges=Read(pairing.Key,"Charges"),result=Read(pairing.Key,"Result"),done=Read(pairing.Key,"Finished")}).ToArray();
 var duel=new{months,response,""")
    # 活体、武器、卷册的实际角色与题名均保留。开战时的当前气血和上限分开，远近镜头不改变出手。
    src=src.replace('learned.Add(new{actor=', 'learned.Add(new{verified,actor=')
    src=src.replace('lens=5.37f;lookAt=center+Vector2.up*.73f;','lens=7.33f;lookAt=center+Vector2.up*1.4f;')
    src=src.replace('Vector2.up*.78f,.16f','Vector2.up*1.4f,.16f')
    src=src.replace('Mathf.Max(4.72f,Mathf.Abs(axx.y-bxx.y)*.65f+2.62f,(axx-bxx).magnitude*.349f+2.73f)','Mathf.Max(6.86f,Mathf.Abs(axx.y-bxx.y)*.71f+3.79f,(axx-bxx).magnitude*.349f+3.61f)')
    src=src.replace('while(elapsed<105)', 'while(elapsed<'+('720'if'long'in flags else '315'if not int(hp)else '148')+')')
    src=src.replace('double lastThreat=0;', 'double lastThreat=0;long orderCount=0;')
    src=src.replace('if(elapsed-lastThreat>12)break;', '''int attacks=tracked.Count+starts.Count+hits.Count;
  if(attacks>orderCount){lastThreat=elapsed;orderCount=attacks;}
  if(elapsed-lastThreat>16)break;''')
    src=src.replace('var duel=new{months,','var duel=new{scope='+str(n)+',departed=fallen==0&&elapsed-lastThreat>16,months,')
    src=src.replace('}catch(Exception detail){return new{error=detail.ToString()};}', '}catch(Exception detail){return new{dir,error=detail.ToString()};}')
    src=src.replace("var duel=new{scope=","var duel=new{options="+json.dumps("-".join(flags))+",scope=")
    return src
def stats(path):
    row=json.loads(path.read_text())
    skill_casts=[act['Definition'] for act in row['actions'] if act['Definition']and act['Definition'].startswith('v4.')]
    methods=set(skill_casts+[w['AbilityId']for w in row['weapon']])
    event=json.loads((path.parent/'events.json').read_text())
    altered=sum(x['HealthLost']for x in event if x['HealthLost']>0)
    return dict(match=int(path.parent.name.split('-')[1]),file=path.parent.name,a=row['learned'][0]['school'],b=row['learned'][1]['school'],
        study=[len(x['verified'])for x in row['learned']],start=row['limit'],takes=len(skill_casts),weapons=len(row['weapon']),styles=len(methods),
        hit=altered,frames=row['frameNo'],ended=bool(row['fallen']),apart=row['departed'],end=row['sample'][-1]['t'])
if __name__=='__main__':
    import argparse
    parser=argparse.ArgumentParser()
    parser.add_argument('action')
    parser.add_argument('cases',nargs='*',type=int)
    parser.add_argument('--hp',default='reg')
    parser.add_argument('--seed',type=int,default=3471)
    parser.add_argument('--gap',type=float,default=5.4)
    parser.add_argument('--options',default='shore')
    opts=parser.parse_args()
    lst=list(jobs(opts.cases,opts.hp,opts.seed,opts.gap,opts.options))
    if opts.action=='draft':
        for tag in lst:
            (p.out/('model-'+tag.split('-')[1]+'.txt')).write_text(script(tag))
    elif opts.action=='shoot':
        p.record.script=script
        p.run(lst)
    elif opts.action=='stats':
        for path in sorted(p.out.glob('fight-*/duel.json')):
            r=stats(path)
            if not opts.cases or r['match']in opts.cases:
                print(r['file'],r['study'],round(r['end'],1),'秒',r['takes'],r['weapons'],r['styles'],r['hit'],'胜负'if r['ended']else'脱离'if r['apart']else'未决')
    else:print('\n'.join(lst))
