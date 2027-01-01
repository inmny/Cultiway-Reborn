var map=World.world;
var mod=typeof(ActorJobs).Assembly;
Type Part(string k)=>mod.GetType("Cultiway.Content."+k,true);
object Use(string part,string method,params object[] args)=>AccessTools.Method(Part(part),method).Invoke(null,args);
object Read(object obj,string key)=>AccessTools.Field(obj.GetType(),key)?.GetValue(obj)??AccessTools.Property(obj.GetType(),key)?.GetValue(obj);
async Task Pause(){
    Config.paused=true;
    await Game.WaitUntil(()=> (bool)engine.GetProperty("IsAtCycleBoundary").GetValue(simulation),3600);
}
async Task ResumeFor(int frames){
    Game.Resume();Config.paused=false;
    for(int i=0;i<frames;i++)await Game.NextFrame();
    await Pause();
}
void Refresh(){
    map.buildings.checkContainer();
    AccessTools.Method(typeof(CityManager),"updateDirtyBuildings").Invoke(map.cities,null);
}
Building BuildAt(string key,WorldTile at){
    var house=map.buildings.addBuilding(key,at);
    Check(house!=null,"没有建起 "+key);
    map.buildings.checkContainer();
    if(house.isUnderConstruction())house.completeConstruction();
    Refresh();
    return house;
}
DebugConfig.setOption(DebugOption.CityInfiniteResources,false);
LocalizedTextManager.instance.setLanguage("cz");
ScrollWindow.hideAllEvent(false);
