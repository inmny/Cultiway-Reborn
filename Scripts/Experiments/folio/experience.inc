void Mark(ActorExtend holder,string atom){
 var rank=holder.GetCultisys<Xian>().CurrLevel;
 var gained=rank>=4?CoreFormationRealm.Yuanshen:rank==3?CoreFormationRealm.Yuanying:CoreFormationRealm.Jindan;
 var formation=new CoreFormationSnapshot{
  version=CoreFormationSnapshot.CurrentVersion,realm=gained,
  signature="school-"+atom,canonical_name=rank>=4?"神凝":rank==3?"婴成":"丹成",strength=3,finalized=true,
  atoms=new[]{new CoreFormationAtomState{atom_id=atom,weight=1,awakening_stage=0}}
 };
 if(rank>=4)holder.GetOrAddComponent<Yuanshen>()=new Yuanshen{formation=formation,original_body=new PhysicalBodySnapshot{actor_asset_id=holder.Base.asset.id}};
 else if(rank==3)holder.GetOrAddComponent<Yuanying>()=new Yuanying{formation=formation};
 else holder.GetOrAddComponent<Jindan>()=new Jindan(formation,3);
 Check(CoreFormationEffectResolver.TryGetFormation(holder,out _),"境界成果未生效");
}
void Experience(ActorExtend person,int i){
 __CLUE__
}
