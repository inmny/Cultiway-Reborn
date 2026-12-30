// 五境等距取景。仅预置依托，不改实际技能条件、受击与放行。
string[] arts={"flying_blade","blood_river","call_echo","plucked_string","play_stone","brush_tiger","elixir_flame","dragon_cry"};
string Key(int n)=>"v4."+arts[n];
ActiveAbilityHandle FindArt(ActorExtend actor,int n){
 var list=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(actor,list);
 return list.FirstOrDefault(h=>h.EntryId==Key(n));
}
ActorExtend Student(int n,int level){
 var p=Human(GroundAt(-4),level,new[]{"霜河","朱照","何归","晚弦","弈秋","墨生","抱朴","龙渊"}[n]);
 var body=p.Base;
 Grant(p,-1,-1);
 var capacity=new BaseStats();capacity[nameof(WorldboxGame.BaseStats.DivineSense)]=12000;capacity[BaseStatses.MaxWakan.id]=10000;
 p.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=capacity};p.MarkCultiwayStatsDirty();body.setStatsDirty();
 Focus(p);
 foreach(var skill in ((IEnumerable<Entity>)typeof(ActorExtend).GetMethod("GetLearnedSkillsInOrder",F).Invoke(p,null)).ToArray())
  Cultiway.Core.Skills.SkillOwnershipService.Forget(p,skill);
 if(n==0){
  if(body.hasWeapon())body.equipment.weapon.takeAwayItem();
  body.equipment.setItem(map.items.generateItem(AssetManager.items.get("sword_iron"),pTries:0,pActor:body),body);
  Focus(p);Wear(p,Sword(p));
 }
 if(n==1){
  ReadBook(p,Page(CultivateMethods.KillAbsorb));Focus(p);
  p.GetOrAddComponent<PracticeReserve>()=new PracticeReserve{Day=(double)Static("PracticeShares","Today",p),Essence=8,Blood=8};
 }
 if(n==2){
  var mentor=Human(GroundAt(-5),4,"执幡人");Focus(mentor);
  var banner=Sword(p);Wear(p,banner);Tuition(mentor,p);Promise(banner);Ready(mentor.Base,center-Vector2.right*50);mentor.Base.makeWait(999);mentor.Base.attack_timer=999;
 }
 if(n>=3&&n<=6){
  var m=new[]{CultivateMethods.PineChord,CultivateMethods.Endgame,CultivateMethods.PaintedHills,CultivateMethods.Furnace}[n-3];
  ReadBook(p,Tome(m,"山中传法"));
  if(n==3)p.GetOrAddComponent<CultivationPracticeState>().rhythm=new RhythmStudy{Method=m.id,Days=18,Period=9,Heard=6,Reserve=1};
  if(n==5)p.GetOrAddComponent<CultivationPracticeState>().brush=new BrushStudy{Method=m.id,Days=9,Subjects=1,Received=9};
 }
 if(n==7){
  // 启灵本身会引发天地异象。只把启灵地点移到镜头外，正式出手仍回同一位置。
  Ready(body,center-Vector2.right*38);
  p.E.RemoveComponent<Xian>();
  Check(YaoAwakeningService.TryAwakenByRain(p),"启灵");
  p.GetCultisys<Yao>().level=level;
  p.GetCultisys<Yao>().BodyStability=100;
  p.GetOrAddComponent<YaoGenome>().PrimaryBloodlineId=YaoBloodlines.Jiaolong.Id;
  p.GetOrAddComponent<YaoGenome>().PrimaryPurity=.9f;
  p.MarkCultiwayStatsDirty();body.setStatsDirty();body.updateStats();
  body.stats[BaseStatses.MaxYaoPower.id]=1000;p.GetCultisys<Yao>().yao_power=500;
 }else Focus(p);
 return p;
}
double Left(ActorExtend p,int n)=>n switch{
 1=>Balance(p).Essence,
 2=>p.GetItems().Where(x=>x.HasComponent<SpellPledge>()).Sum(x=>x.GetComponent<SpellPledge>().Uses),
 3=>p.GetComponent<CultivationPracticeState>().rhythm.Reserve,
 5=>p.GetComponent<CultivationPracticeState>().brush.Used,
 _=>0};
float Energy(ActorExtend p,int n)=>n==7?p.GetCultisys<Yao>().yao_power:p.GetCultisys<Xian>().wakan;

// 剑谱只选已有的词条、群阵与接续。登记后仍由人物学习、支付和实际出手。
string ComposeArt(object spec){
 var design=Newtonsoft.Json.Linq.JObject.FromObject(spec).ToObject(T("Combat.SkillV4.SpellV4Design"));
 try{Static("Combat.SkillV4.SpellV4Creations","Restore",design);}catch(Exception ex){throw new Exception(Newtonsoft.Json.JsonConvert.SerializeObject(spec)+" "+ex.GetBaseException().Message);}
 return (string)Call(design,"Identity");
}
string[] Repertoire(){
 string id=Key(0);
 return new[]{
  ComposeArt(new{Rules=3,Basis=id,Affixes=new[]{"gather_force_deep"}}),
  ComposeArt(new{Rules=3,Basis=id,Affixes=new[]{"flank_flight","orbit_release_deep"}}),
  ComposeArt(new{Rules=3,Basis=id,Affixes=new[]{"scale_growth","sky_fall"}}),
  ComposeArt(new{Rules=3,Basis=id,Affixes=new[]{"pierce_on_damage"},Swarm=new{From=1,To=5,Beat=100,Window=600,Wave=2,Spacing=170,Bond=2,Returns=1}}),
  ComposeArt(new{Rules=3,Basis=id,Swarm=new{From=2,To=3,Beat=60,Window=1380,Wave=5,Spacing=170,Bond=1},
   Stages=new[]{new{On=32,Spell="v4.lightning",Limit=1}}}),
  ComposeArt(new{Rules=3,Basis=id,Affixes=new[]{"arc","scale_divide"}})
 };
}
void PrepareAid(ActorExtend owner,bool music){
 var path=CultivateMethods.KillAbsorb;
 var extra=music?Tome(CultivateMethods.PineChord,"松泉曲"):
   Tome(path,"绛河经",(PracticeClause)Read(Read(path,"Teaching"),"Item1"));
 owner.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{0,3,2,0,0,0,0,0});
 var main=Tome(CultivateMethods.LastStroke,"剑帖");StudyTwo(owner,main,extra);
 owner.MarkCultiwayStatsDirty();owner.Base.setStatsDirty();owner.Base.updateStats();
 WorldWakanService.SetClean(owner.Base.current_tile.tile_id,100000);
 for(int j=0;j<28;j++){var page=j%2==0?main:extra;Way("Practised",owner,Cultisyses.Xian,1f,page.GetCultivateMethod(),page);}
 if(music)owner.GetOrAddComponent<CultivationPracticeState>().rhythm=new RhythmStudy{Method=CultivateMethods.PineChord.id,Days=18,Period=9,Heard=6,Reserve=3};
 else owner.GetOrAddComponent<PracticeReserve>()=new PracticeReserve{Day=(double)Static("PracticeShares","Today",owner),Essence=8,Blood=8};
 Focus(owner);
}
