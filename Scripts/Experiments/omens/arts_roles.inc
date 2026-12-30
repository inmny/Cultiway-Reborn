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
// 展示顺序只用于布景，与正式选课无关。
int[] firstSix={0,4,9,10,19,17};
int[] nextEighteen={2,1,3,23,5,16,6,7,8,11,12,13,14,15,18,20,21,22};
