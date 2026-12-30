// 定点对照统一走驻地轮询，只在明确标注的脚本场景安排站位与日期。
void ReviewShop(double days=0){
 Step(days*WorldCalendar.DaySeconds);
 Call(Ledger(),"RunShops",group,home,map.getCurWorldTime());
 Call(Ledger(),"SettleMarket");
}
void AtGate(){
 PlaceAt(trader.Base,Here(-5,-2));
 PlaceAt(AtWork("Keeper"),Here(-7,0));
 PlaceAt(AtWork("Helper"),Here(-3,0));
}
async Task Invite(){
 Config.setWorldSpeed("x1",false);
 Config.paused=false;
 for(int i=0;i<600&&Phase()=="Idle";i++)await Frames();
 Config.paused=true;
 Check(Phase()=="Inbound","无人响应 "+Evidence());
}
async Task FirstInspection(){
 await Invite();
 Check(Phase()=="Inbound","没有远单 "+Evidence()+" "+Read(home,"Last"));
 AtGate();ReviewShop(.5);
 Check(Phase()=="Working","未开工 "+Evidence());
 ReviewShop(4.1);
 Check(CountAt("First")>0&&Accounts().House.Status=="Half","初验失实 "+Evidence());
}
void FinishInspection(){
 for(int i=0;i<3&&Phase()=="Working";i++)ReviewShop(4.2);
 Check(Phase()=="Returning"&&Accounts().House.Status=="Done","未交货 "+Evidence());
 PlaceAt(trader.Base,map.tiles_list[(int)Read(Shop(),"ReturnTile")]);ReviewShop(1);
 Check(Phase()=="Done","未送达 "+Evidence());
}
