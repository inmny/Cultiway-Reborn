// 预置同版功法与境界，仅供交互对照，不作五境贯通证据。
var volume=Cultiway.Content.Libraries.Manager.CultibookLibrary.AddDynamic(new CultibookAsset{
 id=Guid.NewGuid().ToString(),Name="试弦谱",FinalStats=new BaseStats(),CultivateMethodId=CultivateMethods.PineChord.id,
 Lines=new byte[]{96,97,98}});
WorldCalendar.SetDaySeconds(1);
void Play(ActorExtend player,float days){
 var ctx=new CultivationTriggerContext(player,CultivationTriggerKind.ActiveTick,CultivationActivityKind.EnvironmentalMeditation,WorldCalendar.DaySeconds*days);
 CultivateMethods.TryDispatch(in ctx);
}
RhythmStudy Study(ActorExtend player)=>player.GetComponent<CultivationPracticeState>().rhythm;
void Request(ActorExtend player,bool open){
 new BehSetResponse(open).execute(player.Base);
 Check(Study(player).Choice==(open?1:-1),"未能改变合奏选择");
}
void Hit(ActorExtend player,Actor from,int amount){
 var impact=ElementComposition.Static.Iron;
 player.Base.finishStatusEffect("invincible");player.Base.attackedBy=from;
 player.GetHit(amount,ref impact,from,AttackType.Other,ignore_damage_reduction:true,attacker_power_level_override:20f);
}
void Seat(Actor a,WorldTile place){
 a.finishScale();a.finishStatusEffect("invincible");a.cancelAllBeh();a.stopMovement();a.stopForce();
 a.setCurrentTilePosition(place);a.current_position=new Vector2(place.x+.5f,place.y+.5f);a.setCurrentTile(place);a.updatePos();
}
ActorExtend Member(int offset,string name){
 var other=Human(Here(offset),0,name);
 var actor=other.Base;
 actor.joinKingdom(nation);actor.setCulture(chief.culture);actor.joinLanguage(chief.language);actor.joinCity(city);
 return other;
}
void Ready(ActorExtend player,int level,int offset){
 player.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{0f,3f,2f,0f,0f,0f,0f,0f});
 player.Master(volume,100);player.SetMainCultibook(volume);player.AddMainCultibookMastery(100);
 if(level>0)Cultisyses.Xian.GrantToRealm(player,level);
 var actor=player.Base;
 Seat(actor,Here(offset));player.MarkCultiwayStatsDirty();actor.setStatsDirty();actor.updateStats();
 actor.setHealth(actor.getMaxHealth());player.GetCultisys<Xian>().wakan=0;
 Play(player,15);Request(player,true);
 Check(Study(player).Heard!=0,"未成一阕");
}
var peer=Member(1,"谢知音");
var enemy=Human(Here(7),4,"扰弦客");
enemy.UpgradePowerLevel(20);
Seat(enemy.Base,Here(7));Ready(e,1,-1);Ready(peer,2,1);map.units.checkContainer();await Frames(5);
var friendId=peer.Base.id;
var foe=enemy.Base.id;
