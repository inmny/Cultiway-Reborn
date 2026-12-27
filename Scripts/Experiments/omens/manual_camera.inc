var actor=person.Base;
actor.setName("沈青玄");
var path=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"manuals-"+Guid.NewGuid().ToString("N"));
System.IO.Directory.CreateDirectory(path);
bool movie=Environment.GetEnvironmentVariable("CULTIWAY_MANUAL_FILM")=="1";
var shots=new List<object>();
var times=new List<float>();
void Store(){
 System.IO.File.WriteAllText(System.IO.Path.Combine(path,"marks.json"),Newtonsoft.Json.JsonConvert.SerializeObject(new{times,shots}));
}
async Task Take(string name,float duration){
 World.world.console.Hide();Tooltip.hideTooltipNow();
 if(!movie && duration<10)duration=.4f;
 shots.Add(new{name,first=times.Count});
 float t=Time.unscaledTime,last=-1;
 do{
  float now=Time.unscaledTime-t;
  if(now-last>=.030f){
   Screen.Capture(System.IO.Path.Combine(path,times.Count.ToString("D5")+".png"));
   times.Add(now);last=now;
  }
  await Game.NextFrame();
 }while(Time.unscaledTime-t<duration);
 Store();
}
