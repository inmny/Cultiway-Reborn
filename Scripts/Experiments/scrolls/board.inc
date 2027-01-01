// 保存人员、地形、双方位置和天时。技能按所在版本在读回后实授，不把另一版自创术带进对照。
const int crowd=__TOTAL__;
var hands=new List<long>();var marks=new List<long>();
Randy.resetSeed(55439);
for(int i=0;i<(crowd==0?0:crowd==1?1:8);i++)marks.Add(PartnerAt(4,i-3).id);
for(int i=0;i<crowd;i++){
 var resident=Human(GroundAt(-6),4,"演法"+i);
 Grant(resident,-1,-1);
 resident.SetPowerLevel(Cultisyses.Xian.PowerLevels[4]);
 Ready(resident.Base,center+new Vector2(-5,i%7-3));
 hands.Add(resident.Base.id);
}
if(crowd==0){
 // 中央留一段平地，较远处保留林木作为比例参照。
 for(int u=-13;u<=13;u++)for(int v=-9;v<=9;v++){
   var plot=GroundAt(u,v);
   if(plot.hasBuilding())plot.building.removeBuildingFinal();
   if(!plot.Type.ground||plot.Type.block||plot.Type.damage_units||plot.Type.mountains||plot.Type.rocks)
      plot.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
 }
 foreach(var q in new[]{(-11,-1),(-10,0),(-9,4),(-6,6),(-8,3),(4,7),(7,4),(9,1),(10,4),(12,-3)}){
   var t=GroundAt(q.Item1,q.Item2);
   if(t!=null&&t.Type.ground&&!t.hasBuilding())map.buildings.addBuilding("tree_green_1",t,pCheckForBuild:false);
 }
 map.buildings.checkContainer();
}
await Frames(4);
string fieldPath=System.IO.Path.Combine(outRoot,"scroll-board-"+crowd);
if(System.IO.Directory.Exists(fieldPath))return new{exists=true,crowd};
var checkpoint=await Save();
System.IO.Directory.Move(checkpoint,fieldPath);
System.IO.File.WriteAllText(System.IO.Path.Combine(fieldPath,"roster.json"),
 Newtonsoft.Json.JsonConvert.SerializeObject(new{x=field.x,y=field.y,hands,marks,clock=map.getCurWorldTime()}));
return new{crowd,amount=map.units.Count,hands,marks};
