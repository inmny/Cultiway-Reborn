using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void StormWindsBook(Page art)
    {
        var cloud=new P("#192946","#363871","#645bbc","#a4c2ff","#f3fbff","#fff7a6");
        var wind=new P("#203754","#31657b","#42998d","#8ad7bb","#edffdc","#e7f29d");
        art("thunder_writ",B.ThunderTablet,cloud,on:K.StatusApplied,response:B.BrowLock,tail:3.19f);
        art("thunder_palm",B.PalmMeridians,P.Arc,Seat.Opening,K.Damage,B.ShortCircuit);
        art("lightning",B.HeavenNeedle,cloud,Seat.Opening,K.TileBatch,B.ScorchedKernel);
        art("thunder_cloud",B.ChargedCloud,cloud,Seat.Opening,K.Damage,B.ShortCircuit);
        art("lightning_link",B.ArcLeash,P.Arc,Seat.Opening,K.Blocked,B.Clang);
        art("storm_pass",B.Stormstep,P.Arc,Seat.Trace,K.StatusApplied,B.ShortCircuit,tail:6.11f);
        art("thunder_finger",B.HeavenTrace,P.Arc,on:K.StatusApplied,response:B.ShortCircuit,
            beat:new(Front.Line,11.83f,.21f,.51f,.39f));
        art("fulgur_net",B.StormMesh,cloud,on:K.StatusApplied,response:B.BrowLock);
        art("bent_volt",B.CopperCrook,P.Arc,Seat.Opening,K.Damage,B.ShortCircuit);
        art("spark_mine",B.CopperBell,P.Bronze,Seat.Opening,K.Damage,B.ScorchedKernel);
        art("lightning_lane",B.Fulgurite,P.Arc,Seat.Soil,K.Damage,B.ShortCircuit);

        art("unseen_wind",B.InvisibleShears,wind,on:K.Arrived,response:B.FrayedLeaf,tail:4.17f);
        art("wind_curtain",B.BellowsScreen,wind,on:K.Intercepted,response:B.SweptDust);
        art("tailwind",B.ShoulderSail,wind,Seat.Opening,K.StatusApplied,B.FrayedLeaf);
        art("ride_gale",B.CloudSkiff,P.Glass,Seat.Trace,K.Arrived,B.GroundScud,tail:5.63f);
        art("wind_eye",B.StillEye,wind,on:K.Arrived,response:B.SweptDust);
        art("downdraft",B.CloudWeight,P.Glass,Seat.Opening,K.Ground,B.GroundScud);
        art("updraft",B.SpringWind,wind,Seat.Opening,K.Ground,B.SweptDust);
        art("wind_spiral",B.WhiskFan,wind,Seat.Opening,K.Damage,B.FrayedLeaf);
        art("wind_retreat",B.EmptySandals,wind,Seat.Trace,K.Arrived,B.GroundScud,tail:4.88f);
        art("feather_brake",B.PinchFeather,P.Glass,Seat.Opening,K.Ground,B.FrayedLeaf);
        art("sky_spiral",B.LashOfCloud,wind,on:K.Arrived,response:B.SweptDust);
    }
}
