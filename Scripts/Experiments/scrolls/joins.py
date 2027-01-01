"""固定镜头，一次学成，一次撤走辅术。正招、后招与实际物件全部来自正在运行的游戏。"""
import sys
from pathlib import Path
import reprise as p,stage
here=Path(__file__).resolve().parent
orig=p.script
old='wood_escape fire_escape earth_escape thunder_escape ice_mirror fast_hour river_lotus draw_poison'.split()
schools={
    'blade_chorus':'script','blood_temper':'script','echo_song':'script','running_script':'script',
    'living_ink':'beasts','bitter_dose':'array','walking_post':'array','bolt_forging':'array',
    'grave_bloom':'garden','drunken_bronze':'wine','oracle_stones':'script','aether_house':'array',
    'vigor_blade':'script','spirit_body':'talon',**dict.fromkeys(old,'script')}
# 各卷已有的入门准备。两篇同运转须先交给本人的功法与同修账。
setups={
    'blade_chorus':'''var person=Student(3,tier);var a=person.Base;
 EquipBlade(a);''',
    'blood_temper':'''var person=Student(0,tier);var a=person.Base;
 ReadBook(person,Page(CultivateMethods.KillAbsorb));
 person.GetOrAddComponent<PracticeReserve>()=new PracticeReserve{Day=(double)Static("PracticeShares","Today",person),Essence=9,Blood=9};
 var other=PartnerAt(0,0);Stay(other,center-Vector2.right*.75f+Vector2.up*.19f);a.addAggro(other);''',
    'echo_song':'''var person=Student(2,tier);var a=person.Base;
 ReadBook(person,Tome(CultivateMethods.PineChord,"听松引魂曲"));
 person.GetOrAddComponent<CultivationPracticeState>().rhythm=new RhythmStudy{Method=CultivateMethods.PineChord.id,Days=18,Period=9,Heard=6,Reserve=1};''',
    'running_script':'''var person=Adept(2,tier);var a=person.Base;
 Keep(person,person.GetMainCultibook(),Tome(CultivateMethods.SealWay,"云篆"));
 Give(person,ItemShapes.Stone,"青石");Learn(person,"v4.fireball");
 Stay(a,origin);Check((bool)Call(events,"Inscribe",person,true,false),"没有前一笔");map.buildings.checkContainer();
 point=origin;''',
    'living_ink':'''var person=Adept(1,tier);var a=person.Base;
 Keep(person,person.GetMainCultibook(),Tome(CultivateMethods.PaintedHills,"百兽图谱"));
 person.GetOrAddComponent<CultivationPracticeState>().brush=new BrushStudy{Method=CultivateMethods.PaintedHills.id,Days=90,Subjects=3,Received=60,Sketch=2399};
 Stay(ResidentOf(person),origin+new Vector2(.89f,1.02f));point=aim+Vector2.left*1.35f;''',
    'bitter_dose':'''var person=Adept(0,tier);var a=person.Base;
 friend=Human(ground,2,"试药人").Base;friend.setKingdom(a.kingdom);Stay(friend,aim+Vector2.up*1.19f);''',
    'walking_post':'''var person=Adept(5,tier);var a=person.Base;
 carrier=Doll(person);
 var gears=person.GetMainCultibook();var page=NotesOf(person);
 Ready(a,center+Vector2.up*1.63f);EquipSchool(person,4);
 person.GetComponent<CultivationPracticeState>().Arts[CultivateMethods.ThreadWay.id]=page;
 Keep(person,person.GetMainCultibook(),gears);
 // 通用静靶会把攻击恢复期延到 999 秒。携阵人仍要使用自己的攻击恢复与正常步法。
 float recovery=carrier.attack_timer;
 Ready(carrier,center+Vector2.right*.87f);carrier.attack_timer=recovery;point=carrier.current_position;''',
    'bolt_forging':'''var person=Adept(2,tier);var a=person.Base;''',
    'grave_bloom':'''var person=Adept(0,tier);var a=person.Base;
 var root=ResidentOf(person);Ready(root,center-Vector2.right*39);
 NotesOf(person).Care=null;SeedOf(person);
 var gardenPage=person.GetMainCultibook();
 var burial=Volume(CultivateMethods.KillAbsorb,1);
 Keep(person,burial,gardenPage);
 var provenance=Source(person);Check(Balance(person).Lot.Source==provenance,"遗骸未交割");
 point=origin;''',
    'drunken_bronze':'''var person=Adept(5,tier);var a=person.Base;
 Check((int)Static("Crafting.TableArt","Portion",person,CultivateMethods.VintageWay,true,true)>0,"无酒");
 point=aim;''',
    'oracle_stones':'''var person=Adept(1,tier);var a=person.Base;
 var board=person.GetMainCultibook();
 var chance=Tome(CultivateMethods.LotsWay,"梅花课");
 Keep(person,chance,board);
 person.GetOrAddComponent<CultivationPracticeState>().Arts=new Dictionary<string,ArtStudy>{{CultivateMethods.LotsWay.id,new ArtStudy{Days=54,Received=120}}};
 Check((bool)Static("ArtCourse","Act",person,true),"未起卦");''',
    'aether_house':'''var person=Adept(4,tier);var a=person.Base;
 Grant(person,9,-1);MagicSkill(person,aid);''',
    'vigor_blade':'''var person=Student(0,tier);var a=person.Base;
 Grant(person,-1,7);EquipBlade(a);
 var style=Cultiway.Content.KnightCombat.KnightStyles.Duelist;
 Cultiway.Content.KnightCombat.KnightStyleMasteryService.Master(person,style);
 Cultiway.Content.KnightCombat.KnightTechniqueSkills.LearnStyle(person,style);
 person.GetCultisys<Knight>().vigor=a.stats[BaseStatses.MaxVigor.id];''',
    'spirit_body':'''var person=BeastAdept(0,3);var a=person.Base;
 person.NewCultisys(Cultisyses.Xian);person.GetCultisys<Xian>().level=tier;
 AgeTo(person,3);person.SetPowerLevel(Cultisyses.Xian.PowerLevels[tier]);''',
    'river_lotus':'''var person=Student(1,tier);var a=person.Base;''',
    'ice_mirror':'''var person=Student(4,tier);var a=person.Base;point=center;
 for(int u=-2;u<=2;u++)for(int v=-8;v<=8;v++)GroundAt(u,v).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);''',
}
def script(tag):
    if tag=='joints':
        template=orig('post-array-2')
        return template[:template.index('try{\n// 锁定机位')]+(here/'joints.inc').read_text()
    if not tag.startswith('join-'):return orig(tag)
    _,key,mode=tag.split('-')
    template=stage.fresh(orig(f'post-{schools[key]}-1'))
    src=template[:template.index(' foreach(var item in new string[]{',template.index('if(capture){lens='))]
    if key in ('walking_post','aether_house'):
        # 备物镜头在岸外，原阵旗须先由本人移回身侧。未能移回时不进入合参对照。
        placement='''
 Stay(a,center+Vector2.up*1.63f);
 var banner=person.GetItems().Single(it=>it.TryGetComponent(out Cultiway.Content.Crafting.Heirloom mark)&&mark.Method==CultivateMethods.FieldWay.id);
 Check((bool)Static("Crafting.InscribedDevices","Transpose",person,banner,true),"没有把同一副阵旗移回");'''
        setup=setups[key]+placement
    else:setup=setups.get(key,'var person=Student(4,tier);var a=person.Base;')
    if key=='grave_bloom':
        bone=orig('post-ossuary-1')
        src+=bone[bone.index('CultibookAsset Volume('):bone.index('object RunStatic(')]
        src+=bone[bone.index('long Source(ActorExtend'):bone.index('// 书版、灵力与师徒身份预置')]
    src+=(here/'join.inc').read_text().replace('__KEY__',key).replace('__MODE__',mode).replace('__SETUP__',setup)
    if mode in ('lock','swap','turn','meter'):
        src=src[:src.index(' var handle=ResolveMove(person,id);')]+(here/'relic.inc').read_text()+'\n'+src[src.rindex('}finally{Config.paused=true;'):]
    if key in ('blade_chorus','echo_song'):
        script=(here/'reserves.inc').read_text()
        src=src.replace(' var handle=ResolveMove(person,id);',script+' InspectOffer(person,"开局");\n var handle=ResolveMove(person,id);')
        src=src.replace('   if(capture && map.getCurWorldTime()-began>=','   if(limit%7==1&&offerings.Count<8)InspectOffer(person,"第"+limit+"帧");\n   if(capture && map.getCurWorldTime()-began>=')
        src=src.replace('var row=new{basis,','var row=new{offerings,basis,')
    return src
def batches(keys=None,modes=('cast','without')):
    for k in keys or schools:
        for mode in modes:yield 'join-'+k+'-'+mode
if __name__=='__main__':
    p.record.script=script
    args=sys.argv[1:]
    if args and args[0] in ('both','cast','without','save'):
        p.run(batches(args[1:],('cast','without')if args[0]=='both' else [args[0]]))
    else:p.run(args or ['joints'])
