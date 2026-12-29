// 仅预置持有人、灵气、神识、书版与师徒名分。亲授、伤害、驾驭和原术走正式入口。
CultibookAsset Page(CultivateMethodAsset source){
 var entry=Read(source,"Teaching");
 return Cultiway.Content.Libraries.Manager.CultibookLibrary.AddDynamic(new CultibookAsset{
  id=Guid.NewGuid().ToString(),Name=((string)Read(entry,"Item2")).Localize(),FinalStats=new BaseStats(),
  CultivateMethodId=source.id,Clause=(PracticeClause)Read(entry,"Item1"),Lines=new byte[]{0,1,2}});
}
void ReadBook(ActorExtend owner,CultibookAsset page){
 owner.Master(page,100);owner.SetMainCultibook(page);owner.AddMainCultibookMastery(100);
}
void Focus(ActorExtend owner,float sense=12000){
 var a=owner.Base;
 a.finishScale();a.finishStatusEffect("invincible");a.stopForce();a.cancelAllBeh();a.stopMovement();
 a.updateStats();a.stats[nameof(WorldboxGame.BaseStats.DivineSense)]=sense;
 a.stats[BaseStatses.MaxWakan.id]=10000;a.setHealth(a.getMaxHealth());
 owner.GetCultisys<Xian>().wakan=1000;
}
void Spell(ActorExtend e){
 foreach(var skill in ((IEnumerable<Entity>)typeof(ActorExtend).GetMethod("GetLearnedSkillsInOrder",F).Invoke(e,null)).ToArray())
  Cultiway.Core.Skills.SkillOwnershipService.Forget(e,skill);
 Learn(e,"v4.spirit_guard");
}
Entity Banner(ActorExtend owner){
 var design=ArtifactComposer.ComposeDesign(new ArtifactDesignRequest{
  Shape=ItemShapes.Banner,Atoms=new[]{ArtifactAtoms.SoulBanner,ArtifactAtoms.SoulJade,ArtifactAtoms.CommandRunes,ArtifactAtoms.EarthCore,ArtifactAtoms.WorldWood},
  Level=new ItemLevel{Stage=3,Level=8},Name="归魂幡"});
 var item=ArtifactBlueprintCodec.Materialize(ArtifactBlueprintCodec.FromComposeResult(design),owner.Base.getName());
 owner.AddSpecialItem(item);return item;
}
void Wear(ActorExtend e,Entity item){
 Check(e.EquipArtifact(item,locked:true,mode:ArtifactEquipMode.ForcedOperating,priority:100),"未佩戴");
 Check(e.GetOperatingArtifacts().Contains(item),"神识不足 "+e.Base.stats[nameof(WorldboxGame.BaseStats.DivineSense)]);
}
void Tuition(ActorExtend from,ActorExtend to){
 var lesson=Page(CultivateMethods.Standard);
 ReadBook(from,lesson);Spell(from);
 to.E.AddRelation(new MasterApprenticeRelation{Master=from.E,Intimacy=40,RelationTypeId=MasterApprenticeTypes.Nominal.id});
 var guild=T("Knowledge.Scholarship");
 var text=guild.GetMethod("MethodPage",F).Invoke(null,new object[]{lesson,100f});
 Check((bool)guild.GetMethod("Receive",F).Invoke(null,new object[]{to,text,from,Enum.Parse(T("Knowledge.Lesson"),"Tuition")}),"亲授未成");
}
void Flush(object space=null)=>T("Artifacts.ArtifactReactions").GetMethod("Flush",F).Invoke(null,new[]{space});
void Wound(ActorExtend owner, Actor attacker){
 Hit(owner,attacker,owner.Base.getMaxHealth()*.21f);
 Check(owner.Base.isAlive() && owner.Base.getHealth()<owner.Base.getMaxHealth(),"受击");
 Flush();
}
SpellPledge Promise(Entity item){
 Check(item.HasComponent<SpellPledge>(),"未结约");
 return item.GetComponent<SpellPledge>();
}
