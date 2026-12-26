LocalizedTextManager.instance.setLanguage("cz");
ScrollWindow.hideAllEvent(false);
World.world.console.Hide();
var old=World.world.map_stats;
Randy.resetSeed(41731);
Config.current_map_template="continent";
Config.paused=false;
World.world.generateNewMap();
await Game.WaitUntil(()=>World.world.map_stats!=old&&WorldboxGame.I.SpiritVeins.IsReady&&!SmoothLoader.isLoading(),3600);
await Frames(70);
Config.paused=true;
events=T("OpportunityWorld").GetProperty("Current",F).GetValue(null);
sites=(IDictionary)Read(events,"Sites");
fortune=FortuneWorld.Current;
var legal=T("SubWorlds.SubWorldSimulation").GetMethod("CanOpenNaturalSite",F);
var ground=World.world.tiles_list.Where(t=>t.Type.ground&&!t.Type.block&&!t.Type.damage_units&&!t.hasBuilding()&&t.neighbours.All(n=>n.Type.ground&&!n.Type.block&&!n.hasBuilding()))
    .OrderBy(t=>Math.Abs(t.x-MapBox.width/2)+Math.Abs(t.y-MapBox.height/2)).First(t=>!t.Type.mountains && !t.Type.rocks && !t.Type.edge_mountains && (bool)legal.Invoke(null,new object[]{manager,t,Cultiway.Content.Buildings.CloudSpring}));
