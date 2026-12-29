// 复用本轮独立游戏刚刚生成的起档和人物，所有镜头都重新渡劫。
var filename=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"ascent-origin.json");
var descriptor=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(filename));
master=(long)descriptor["master"];townId=(long)descriptor["townId"];
crew=descriptor["crew"].ToObject<List<long>>();
int stores=(int)descriptor["stores"];
var startFile=(string)descriptor["startFile"];
