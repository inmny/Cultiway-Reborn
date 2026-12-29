// 正式挑战，无强制成功。未借到气血就保留失败回执。
PrepareMaster();
Config.paused=false;await Frames(28);Config.paused=true;
int stores=city.stockpiles.Count;
warehouse=city.stockpiles.FirstOrDefault(b=>b.isUsable());
if(warehouse!=null){warehouse.addResources("wood",165);warehouse.addResources("stone",144);city._storage_version++;}
PrepareWeather(true);
var startFile=await Save();
var descriptor=new{master,townId,crew,stores,startFile};
System.IO.File.WriteAllText(System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"ascent-origin.json"),Newtonsoft.Json.JsonConvert.SerializeObject(descriptor));
