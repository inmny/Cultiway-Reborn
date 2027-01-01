using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void SpiritKindBook(Page art)
    {
        var rain=new P("#1b233f","#145179","#228a93","#86d7cd","#fbffe5","#a5fff4");
        var fox=new P("#302248","#6c456a","#936cad","#f0c1d7","#fff9e6","#bce1ff");
        var light=new P("#301a31","#9d2e2b","#e45d2b","#ffc855","#ffffd2","#fbe888");
        art("dragon_water",B.RiverSpout,rain,on:K.Arrived,response:B.SplashDrop,
            beat:new(Front.Line,8.31f,.41f,.89f,.71f,manifest:true));
        art("call_wind",B.ShearingWind,P.Glass,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Ripple,8.23f,.37f,.91f,.43f,directional:true));
        art("call_rain",B.CloudWell,rain,Seat.Grip,K.Healed,B.FreshDew);
        art("dragon_cry",B.DragonChant,P.Jade,on:K.Arrived,response:B.SplashDrop,
            beat:new(Front.Ripple,8.61f,.73f,1.01f,.36f,directional:true,manifest:true));
        art("cloud_step",B.RidingCloud,rain,Seat.Trace,K.StatusApplied,B.SplashDrop,tail:4.19f);
        art("tide_pearl",B.FoamPearl,rain,on:K.StatusApplied,response:B.SplashDrop,tail:3.73f);
        art("seize_stream",B.WaterHarvest,rain,on:K.Pulled,response:B.SplashDrop,
            beat:new(Front.Inward,8.39f,.48f,1.01f,.71f,directional:true));
        art("drake_descent",B.TideDragon,rain,on:K.Arrived,response:B.SplashDrop);

        art("foxfire",B.VotiveFlame,fox,on:K.StatusApplied,response:B.ColdFlare,tail:2.67f);
        art("fox_charm",B.BorrowedGaze,fox,Seat.Grip,K.StatusApplied,B.CloseEyes);
        art("fox_image",B.ShedMask,fox,on:K.Arrived,response:B.ColdFlare);
        art("moon_escape",B.MoonPass,fox,Seat.Trace,K.StatusApplied,B.CloseEyes,tail:4.31f);
        art("moon_shard",B.IceMoon,P.Arc,on:K.StatusApplied,response:B.SnappedEdge,
            beat:new(Front.Ripple,8.63f,.33f,.71f,.73f,directional:true));
        art("dream_dust",B.FumeField,fox,on:K.StatusApplied,response:B.CloseEyes,
            beat:new(Front.Ripple,7.61f,.46f,1.28f,.41f));
        art("veil_fox",B.VeiledMask,fox,Seat.Wear,K.StatusApplied,B.CloseEyes);
        art("nine_tails",B.MoonCourt,fox,on:K.StatusApplied,response:B.CloseEyes);

        art("sun_fire",B.MorningPyre,light,on:K.StatusApplied,response:B.Wick,tail:3.3f);
        art("rainbow_pass",B.RibbonsOfDawn,light,Seat.Trace,K.StatusApplied,B.StarDust,tail:5.37f);
        art("scorch_plume",B.BurningMantle,light,Seat.Wear,K.ResourceDrained,B.Wick);
        art("eat_sun",B.SwallowDay,light,Seat.Wear,K.ResourceRestored,B.StarDust);
        art("dawn_call",B.DawnHorizon,light,on:K.StatusCleared,response:B.NoonRay,
            beat:new(Front.Ripple,8.31f,.44f,.85f,-.11f));
        art("solar_dart",B.SunQuill,light,on:K.StatusApplied,response:B.StarDust,tail:3.19f);
        art("gold_claw",B.CatchingClaw,light,on:K.Pulled,response:B.FurCuts,
            beat:new(Front.Thread,7.48f,.49f,.91f,.46f));
        art("solar_crow",B.DawnCrown,light,on:K.StatusApplied,response:B.Wick);
    }
}
