using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void FirstBook(Page art)
    {
        // 腰间出刃、以身作轴、离体双刃，分别由手、过锋和两份真实飞行提供位置。
        art("draw_cut",B.Unsheathe,P.Steel,on:K.StatusApplied,response:B.PinStrike,
            beat:new(Front.Thrust,2.22f,.156f,.43f,0,sweep:true,path:new(.341f,.046f,-.16f,-1.31f,start:.21f,finish:.58f,baseReach:.17f)));
        art("ebb_cut",B.TidalEdge,P.Glass,on:K.Arrived,response:B.CrestFoam,
            beat:new(Front.Ripple,8.37f,.48f,.74f,.77f,manifest:true,linger:7,directional:true));
        art("break_ranks",B.HalberdFall,P.Bronze,on:K.StatusApplied,response:B.BurstPlate,
            beat:new(Front.Line,7.2f,.83f,.97f,.76f));
        art("full_moon",B.MoonWheel,P.Bronze,on:K.Damage,response:B.Wick,tail:2.25f);
        art("metal_sweep",B.DiamondPivot,P.Bronze,Seat.Grip,K.Damage,B.PinStrike);
        art("ember_sickle",B.InnerFire,P.Flame,Seat.Rim,K.Damage|K.Obstacle,B.Wick,tail:.37f);
        art("wing_sweep",B.SweptDust,P.Rock,Seat.Grip,K.Arrived,B.GroundScud);
        art("wind_cut",B.BentGale,P.Glass,Seat.Detail,K.Damage,B.FrayedLeaf);
        art("split_mail",B.Borer,P.Bronze,on:K.StatusApplied,response:B.BurstPlate,tail:2);
        art("sabre_might",B.BaredSteel,P.Steel,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Ripple,7.55f,.394f,.67f,.34f,directional:true));
        art("no_retreat",B.SurfKnife,P.Flame,Seat.Trace,K.StatusApplied,B.Wick,tail:3);
        art("sever_stream",B.Scissors,P.Glass,on:K.Braked,response:B.PinStrike);
        art("sheath_guard",B.CrossGuard,P.Bronze,on:K.Intercepted,response:B.Clang);
        art("part_sea",B.TwoBanks,P.Glass,on:K.Arrived,response:B.CrestFoam);
    }
}
