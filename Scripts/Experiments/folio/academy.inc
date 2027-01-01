// 机位试招只预置对应境界、亲和、目标与资源，不更改环级、容量、准备或出手检查。
ActorExtend Adept(int n,int tier){
 var e=Human(GroundAt(-4),0,"观星台学徒"+n);
 e.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{3,3,3,3,3,3,3,3});
 if(e.HasCultisys<Xian>())e.E.RemoveComponent<Xian>();
 if(e.Base.hasWeapon())e.Base.equipment.weapon.takeAwayItem();
 e.Base.equipment.setItem(map.items.generateItem(AssetManager.items.get("white_staff"),pTries:0,pActor:e.Base),e.Base);
 Grant(e,tier,-1);
 e.SetPowerLevel(Cultisyses.Magic.PowerLevels[tier]);
 e.GetCultisys<Magic>().spirit=e.Base.stats[BaseStatses.MaxSpirit.id];
 e.Base.addTrait("super_health");e.Base.setStatsDirty();e.Base.updateStats();
 e.Base.setHealth(e.Base.getMaxHealth());e.Base.setMana(e.Base.getMaxMana());
 Ready(e.Base,center-Vector2.right*43);return e;
}
