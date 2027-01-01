// 官道按原版地块铺设，地图着色只拿已经发布的快照。相同输入分别交给 1、4、8 路工人。
await Load(initial);
var cities=map.cities.list.OrderByDescending(t=>t.units.Count).Take(2).ToArray();
var layer=Cultiway.Content.MapModes.RoadNetwork;
Color32 Sample(WorldTile t){
    Color32 c=default;layer.kernel_func(t,ref c);return c;
}
var start=map.GetTile(79,80);var last=map.GetTile(109,91);
var path=new List<WorldTile>();
Func<WorldTile,bool> allowed=t=>t!=null && t.x>=72 && t.x<118 && t.y>=72 && t.y<98 &&
    t.Type.ground && !t.Type.block && (t.x!=91 || t.y>89);
for(int x=72;x<118;x++)for(int y=72;y<98;y++){
    var tile=map.GetTile(x,y);
    if(tile.hasBuilding())tile.building.removeBuildingFinal();
    tile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
}
await ResumeFor(4);
foreach(var step in (IEnumerable)Use("IntercityRoads","Plan",start,last,path,allowed))await Game.NextFrame();
Check(path.Count>2 && path.Contains(start)&&path.Contains(last) && path.All(t=>allowed(t)),"未经过合法绕行段 "+path.Count);
Check(path.Zip(path.Skip(1),(a,b)=>Toolbox.SquaredDistTile(a,b)).All(d=>d>0&&d<=2),"路线有断点");
var plain=map.GetTile(79,77);
foreach(var t in path.Append(plain))Use("RoadConstruction","Pave",t,TopTileLibrary.road);
Use("IntercityRoads","Remember",cities[0],cities[1],path,false);
await ResumeFor(4);
layer.publish();
var mark=path[path.Count/2];
var color=Sample(mark);var local=Sample(plain);
Check(color.g==165 && local.g==249,$"官道与普通道路应分色 {color} / {local}");
var tiles=map.tiles_list.ToArray();
var sample=tiles.Select(Sample).ToArray();
var result=new List<object>();
foreach(int count in new[]{1,4,8}){
    var output=new Color32[sample.Length];
    var counts=new int[count];
    var tasks=Enumerable.Range(0,count).Select(worker=>Task.Factory.StartNew(()=>{
        counts[worker]=System.Threading.Thread.CurrentThread.ManagedThreadId;
        for(int i=worker;i<tiles.Length;i+=count)output[i]=Sample(tiles[i]);
    },System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
    while(tasks.Any(t=>!t.IsCompleted))await Game.NextFrame();
    Task.WaitAll(tasks);
    Check(output.SequenceEqual(sample)&&counts.Distinct().Count()==count,"着色与串行结果不一致");
    result.Add(new{count,threads=counts,cells=output.Length});
}
int x0=mark.x,y0=mark.y;
string savedRoads=Path.Combine(Path.GetDirectoryName(initial),"roads-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(savedRoads,new JObject());
await Load(initial);
var empty=map.GetTile(x0,y0);
Check(Sample(empty).g!=165,"换图后仍保留旧图层");
layer.publish();
Check(Sample(empty).g!=165,"原图重复登记旧官道");
await Load(savedRoads);
layer.publish();
var restored=map.GetTile(x0,y0);
Check(Sample(restored).g==165 && (bool)Use("IntercityRoads","MaintainsRoad",restored),"官道读回后没有重新发布");
restored.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
float until=Time.unscaledTime+1.1f;
await Game.WaitUntil(()=>Time.unscaledTime>until,1200);
layer.publish();
Check(Sample(restored).g!=165,"道路已毁仍绘制官道");
return new{length=path.Count,x0,y0,result,cleared=true,restored=true,removed=true};
