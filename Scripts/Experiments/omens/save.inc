async Task<string> Save()
{
    string folder=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),Guid.NewGuid().ToString());
    var runner=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Performance.CooperativeSimulationRunner");
    await Game.WaitUntil(()=>(bool)runner.GetProperty("IsAtCycleBoundary").GetValue(runner.GetProperty("Instance").GetValue(null)),3600);
    Cultiway.Content.Testing.SimulationLab.SaveSample(folder,new Newtonsoft.Json.Linq.JObject());
    return folder;
}
async Task Load(string folder)
{
    World.world.save_manager.loadWorld(folder);
    await Game.WaitUntil(()=>!SmoothLoader.isLoading(),3600);
    Config.paused=true;
    events=T("OpportunityWorld").GetProperty("Current",F).GetValue(null);
    sites=(IDictionary)Read(events,"Sites");
    manager=Read(Cultiway.ModClass.I,"SubWorldManager");
    fortune=FortuneWorld.Current;
    Check(Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"跳过 "+string.Join("/",Cultiway.ModClass.I.WorldSaves.LastReport.Skipped));
}
