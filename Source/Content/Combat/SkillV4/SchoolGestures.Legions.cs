using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void LegionsBook(Page art)
    {
        var flame=new P("#33182b","#7f2534","#c34128","#ff993f","#ffe9ac","#fcdc7d");
        var war=new P("#182337","#363959","#727f9a","#c99b61","#fff4bf","#e55448");
        art("vigor_burst",B.VanguardBreath,flame,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Ripple,7.73f,.29f,.57f,.49f,directional:true,manifest:true));
        art("vigor_coat",B.BreathCarapace,flame,Seat.Wear,K.StatusApplied,B.FlashScale);
        art("awe",B.RoaringLion,P.Bronze,on:K.StatusApplied,response:B.StarDust,
            beat:new(Front.Ripple,7.91f,.45f,.86f,.31f));
        art("vigor_wing",B.MantleFlight,flame,Seat.Trace,K.StatusApplied,B.WeightDrop,tail:4.26f);
        art("spark_punch",B.BlazingKnuckles,flame,on:K.StatusApplied,response:B.FistBlow,
            beat:new(Front.Thrust,2.03f,.25f,.59f,0,path:new(.41f,.09f,.11f,start:.29f)));
        art("vigor_shout",B.ThreeHowls,flame,on:K.Intercepted,response:B.GroundScud,tail:2.39f);
        art("steady_breath",B.CoolingArmour,war,Seat.Wear,K.StatusCleared,B.Unlace);
        art("blood_dash",B.RedStride,flame,Seat.Trace,K.Arrived,B.WeightDrop,tail:3.51f);
        art("war_ancestor",B.CrushingAncestor,flame,on:K.StatusApplied,response:B.FistBlow);

        art("flag_thrust",B.LancerBanner,war,on:K.StatusApplied,response:B.SlitPennon,tail:3.37f);
        art("mass_charge",B.StandardRush,war,Seat.Trace,K.Arrived,B.GroundScud,tail:3.6f);
        art("cover_line",B.ShieldRelay,war,Seat.Aid,K.StatusApplied,B.FlashScale);
        art("battle_order",B.FieldCall,P.Bronze,Seat.Aid,K.StatusApplied,B.Salute);
        art("full_attack",B.SignalRush,war,on:K.Damage,response:B.AssemblyPoint,
            beat:new(Front.Thread,8.3f,.51f,.88f,.69f));
        art("bow_screen",B.Caltrops,war,on:K.Intercepted,response:B.SnappedEdge);
        art("wind_banner",B.SpeedStandard,P.Glass,Seat.Aid,K.StatusApplied,B.GroundScud);
        art("beat_drum",B.MusterDrum,P.Bronze,on:K.StatusApplied,response:B.WeightDrop,
            beat:new(Front.Ripple,7.81f,.54f,.71f,.63f,directional:true));
        art("legion",B.Phalanx,war,on:K.Damage,response:B.AssemblyPoint);

        art("lance_point",B.FlyingSpearhead,P.Glass,on:K.StatusApplied,response:B.ShatteredPlate,tail:4.17f);
        art("pike_ranks",B.VolleyPikes,P.Glass,on:K.Arrived,response:B.SlitPennon,
            beat:new(Front.Ripple,8.34f,.55f,.81f,.51f,directional:true));
        art("sky_lance",B.SkyHarpoon,P.Glass,on:K.Arrived,response:B.LiftingBands);
        art("rebound",B.BossRush,P.Bronze,on:K.Arrived,response:B.GroundScud);
        art("ward_line",B.RankedShields,war,on:K.StatusApplied,response:B.WeightDrop);
        art("hold_wall",B.IronRamparts,war,on:K.StatusApplied,response:B.FlashScale);
    }
}
