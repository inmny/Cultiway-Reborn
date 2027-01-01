"""把演示用地图读回同一时刻。地形、光照和时间都来自该实机档。"""
def fresh(head):
    at=head.index('Randy.resetSeed(41731);')
    end=head.index('Call(manager,"FocusMainWorld");',at)
    return head[:at]+"""
var boardPath=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"scroll-board-0");
var inputs=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(boardPath,"roster.json")));
await Load(boardPath);await Frames(7);
var ground=World.world.GetTile((int)inputs["x"],(int)inputs["y"]);
Randy.resetSeed(44147);
"""+head[end:]


def bank(src):
    """只改横向试招的场地。旧图原样读入，向外补齐树岸，保持中心互动物件、朝向和路线一致。"""
    if 'async Task Fix()' not in src or 'Randy.resetSeed(41731);' not in src:return src
    # 两个版本都使用同一河段。此处离天然火山、云泉与村落较远，不受地图中心的自然生成影响。
    src=fresh(src).replace('var ground=World.world.GetTile((int)inputs["x"],(int)inputs["y"]);','var ground=World.world.GetTile(96,94);')
    begin=src.index(' for(int x=-10;x<=10;x++)for(int y=-6;y<=6;y++){',src.index('async Task Fix()'))
    end=src.index(' map.buildings.checkContainer();',begin)
    return src[:begin]+"""
 // 场景用相同棋盘，树、浅水与高地都是真实地块和建筑。保留中心空地给近身和大范围招式。
 for(int u=-34;u<=34;u++)for(int v=-22;v<=22;v++){
   var cell=GroundAt(u,v); if(cell==null)continue;
   if(cell.hasBuilding())cell.building.removeBuildingFinal();
   if(cell.isFrozen())cell.unfreeze(99);
   float bankLine=-5.15f+1.38f*Mathf.Sin(u*.39f-.29f)+.51f*Mathf.Sin(u*1.3f)-.37f*Mathf.Cos(1.97f*u+1.04f);
   float hillLine=14.64f+2.56f*Mathf.Sin(u*.29f)+Mathf.Cos(u*.85f);
   if(v<bankLine)cell.setTileTypes(v<bankLine-2.07f?TileLibrary.close_ocean:TileLibrary.shallow_waters,null,true);
   else if(v>hillLine)cell.setTileTypes(TileLibrary.hills,TopTileLibrary.grass_low,true);
   else cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
 }
 map.buildings.checkContainer();
 Randy.resetSeed(12817);
 foreach(var corner in new[]{(-21,4),(-18,7),(-16,6),(-16,3),(-12,1),(-12,-2),(-11,5),(-10,4),(-9,9),(-8,5),
      (-7,3),(-6,2),(-4,4),(-4,8),(-2,10),(2,8),(2,11),(6,4),(7,3),(9,2),(10,5),(11,9),(13,2),
      (14,1),(15,6),(16,0),(17,7),(19,1),(21,3),(22,2),(24,5),(25,4),(29,4),(-16,11),(-13,12),
      (-8,14),(-7,14),(-4,16),(-2,15),(2,15),(6,14),(8,12),(9,12),(13,11),(15,11),(19,14)}){
   var plot=GroundAt(corner.Item1,corner.Item2);
   if(plot!=null&&plot.Type.ground&&!plot.hasBuilding())map.buildings.addBuilding("tree_green_1",plot,pCheckForBuild:false);
 }
""" +src[end:]
