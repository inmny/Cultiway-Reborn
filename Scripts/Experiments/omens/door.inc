Put(site,"Charge",.95d);
void Focus(WorldTile t,float zoom)
{
    Call(manager,"FocusMainWorld");
    MoveCamera.instance.focusOn(new Vector3(t.x+.5f,t.y+.5f,0));
    MoveCamera.instance.forceZoom(zoom);
}
async Task Shot(string label)
{
    await Frames(20);
    Screen.Capture("omens-"+label+".png");
    await Frames(4);
}
Focus(ground,13);
await Shot("buildup");
Put(site,"Charge",1d);
Call(events,"OpenReady",manager,World.world.getCurWorldTime());
Check((bool)Read(site,"Published"),"开门 "+Read(site,"Retry")+" "+Read(site,"Charge")+" "+Read(site,"Prepared")+" "+sites.Count);
var space=Call(manager,"Get",Read(site,"Space"));
var door=World.world.tiles_list[(int)Read(site,"Tile")];
