var rows=new[]{
 ("FireStudent","Pearl"),("Physician","PulseReading"),("StillHeart","Dew"),
 ("SmithHeart","ForgeWay"),("SealHeart","SealWay"),("ArrayHeart","FieldWay"),
 ("DollHeart","ThreadWay"),("SilkHeart","Weft"),("PaperHeart","Pulp"),
 ("SeedHeart","Sprout"),("BeastHeart","Answer"),("HiveHeart","Pollinate"),
 ("TeaHeart","Tea"),("HearthHeart","Hearth"),("MaltHeart","Pour"),
 ("LotsHeart","CastLots"),("SurveyHeart","FindVein"),("StarHeart","TraceStars"),
 ("PenHeart","Script"),("Painter","View"),("Strategist","Gambit"),
 ("StringHeart","Retune"),("Wanderer","Waypoint"),("OreHeart","Hammer")
};
var tags=rows.Select(x=>((ActorTrait)T("ActorTraits").GetProperty(x.Item1,F).GetValue(null)).id).ToArray();
var show=T("ResultArt").GetMethod("Show",F);
var cues=T("PracticeArt");
bool legacy=cues.GetNestedType("Hand",F)==null;
