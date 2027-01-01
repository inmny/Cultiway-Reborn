// 同城化神修士为寺庙设坛，供同城人物借用。余额只从设立成功的实物读取。
Building hostTemple=null;ActorExtend priest=null;Entity templeEntity=default;
void Temple(ActorExtend guest){
 Civic(guest,5);
 if(priest!=null)return;
 priest=Human(GroundAt(-4),4,"城隍庙祝");Civic(priest,5);
 priest.Base.addTrait("super_health");
 var power=new BaseStats{[BaseStatses.MaxWakan.id]=10000,[nameof(WorldboxGame.BaseStats.DivineSense)]=10000};
 power.addTag("frozen_ai");
 priest.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=power};
 priest.GetOrAddComponent<Yuanshen>()=new Yuanshen{formation=Formation(),original_body=new PhysicalBodySnapshot{actor_asset_id="human"}};
 priest.MarkCultiwayStatsDirty();priest.Base.setStatsDirty();priest.Base.updateStats();Focus(priest);
 var home=priest.Base.city;
 var plotAt=GroundAt(-6);
 if(plotAt.zone.city!=home)plotAt=GroundAt(-4);
 if(plotAt.building!=null)plotAt.building.removeBuildingFinal();
 hostTemple=World.world.buildings.addBuilding("temple_human",plotAt);
 Check(hostTemple!=null,"立庙位置");hostTemple.completeConstruction();World.world.buildings.checkContainer();
 var where=hostTemple.current_position;
 Ready(priest.Base,where);priest.GetCultisys<Xian>().wakan=9400;
 Check(YuanshenAnchorNetworkService.TryConsecrate(priest,where,YuanshenAnchorKind.CityAltar),"立坛失败 "+hostTemple.city?.data.id+" "+home?.data.id+" "+priest.GetComponent<Yuanshen>().stage);
 Check(YuanshenAnchorNetworkService.TryGetAuthorizedAtPoint(guest,where,out _,out templeEntity),"同城未授权");
 for(int n=0;n<7;n++)Check(YuanshenAnchorNetworkService.TryOfferIncense(priest,where),"供愿失败 "+n);
 Ready(priest.Base,center-Vector2.right*38);
}
void EquipSchool(ActorExtend person,int index){
 if(elements[index]=="altar")Temple(person);
 person.Base.data.stamina=100;
}
