var master=Human(ground,3,"谢秋白");
Learn(master,"v4.ice_lance");
master.Base.stats[strings.S.lifespan]=1;
var sword=Sword(master);
var site=Call(events,"Deposit",master,true);
Check(site!=null && (bool)Read(site,"HasItem"),"暮年封存");
Call(master.Base,"die",false,AttackType.Age,true,false);
Check(!(bool)Read(site,"Prepared"),"死亡未激活");
