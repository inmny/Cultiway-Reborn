var black=Cultiway.Content.ActorTraits.Strategist.id;
var pale=Cultiway.Content.ActorTraits.Mercy.id;
var road=Cultiway.Content.ActorTraits.Wanderer.id;
var keeper=Cultiway.Content.ActorTraits.Deliberate.id;
var stringHeart=Cultiway.Content.ActorTraits.StringHeart.id;
void PlaceAt(Actor a,WorldTile at){
 a.finishScale();a.finishStatusEffect("invincible");a.cancelAllBeh();a.stopForce();a.stopMovement();a.setCurrentTilePosition(at);
 a.current_position=new Vector2(at.x+.5f,at.y+.5f);a.setCurrentTile(at);a.updatePos();
}
void Nature(Actor a,string label){
 foreach(string tag in new[]{black,pale,road,keeper,stringHeart}) if(a.hasTrait(tag))a.removeTrait(tag);
 if(label!=null)a.addTrait(label);
}
ActorExtend Student(int x,string name,string tag){
 var pupil=Human(Here(x),0,name);
 var a=pupil.Base;
 a.joinKingdom(nation);a.setCulture(chief.culture);a.joinLanguage(chief.language);a.joinCity(city);
 PlaceAt(a,Here(x));Nature(a,tag);
 pupil.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{0f,3f,2f,0f,0f,0f,0f,0f});
 pupil.GetCultisys<Xian>().wakan=0;
 return pupil;
}
InquiryNotes Note(ActorExtend person)=>person.TryGetComponent(out CultivationPracticeState state)?state.inquiry:null;
bool Train(ActorExtend person,float days){
 var ctx=new CultivationTriggerContext(person,CultivationTriggerKind.ActiveTick,CultivationActivityKind.EnvironmentalMeditation,WorldCalendar.DaySeconds*days);
 return CultivateMethods.TryDispatch(in ctx);
}
object Order(string action,Actor a){
 var work=(BehInquiry)typeof(BehInquiry).GetField(action,F).GetValue(null);
 return work.execute(a);
}
ground=map.tiles_list.Where(t=>Math.Abs(t.x-ground.x)<5&&Math.Abs(t.y-ground.y)<5).OrderBy(t=>Math.Abs(t.x-ground.x)+Math.Abs(t.y-ground.y)).First(t=>new[]{map.GetTile(t.x-2,t.y-1),map.GetTile(t.x,t.y+2),map.GetTile(t.x+2,t.y-1)}.Select(a=>a.zone).Distinct().Count()==3);
for(int col=-4;col<=4;col++)for(int row=-3;row<=3;row++){var land=Here(col,row);if(land.hasBuilding())land.building.removeBuildingFinal();land.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);WorldWakanService.SetClean(land.tile_id,3200);}
Nature(who,black);PlaceAt(who,ground);who.setName("苏弈");
