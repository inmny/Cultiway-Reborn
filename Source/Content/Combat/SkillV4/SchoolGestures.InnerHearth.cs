using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void InnerHearthBook(Page art)
    {
        var moss=new P("#23323d","#27543d","#6d9649","#bed75a","#fff8b1","#b6ed6b");
        var petal=new P("#391232","#7c2b4c","#c94878","#f786b0","#ffefd1","#ffb4e7");
        var dusk=new P("#251837","#302656","#674979","#bc90d5","#faf3fc","#ce88e1");
        var clay=new P("#3e242b","#6c3d39","#aa5d44","#da9559","#ffeca8","#f7c596");
        art("wood_stitch",B.SpringWeaving,moss,Seat.Slipstream,K.Healed,B.ClosedStitch,tail:1.61f);
        art("dampen_ray",B.BentSlip,P.Steel,Seat.Detail,K.StatusApplied,B.SnappedEdge);
        art("frost_ground",B.IcyFerns,P.Glass,Seat.Boundary,K.StatusApplied,B.IceRoots);
        art("dusk_lull",B.DuskCocoon,dusk,Seat.Opening,K.StatusApplied,B.ClosingLids);
        art("daze_shade",B.SwayingShade,dusk,Seat.Detail,K.StatusApplied,B.Wisp);
        art("unbind_vigor",B.DrawTwoLimbs,P.Bronze,Seat.Opening,K.StatusCleared,B.Unlace);
        art("mud_snare",B.TarryClod,clay,Seat.Detail,K.StatusApplied,B.SunkHeel);
        art("quench_ally",B.PouringCup,P.Jade,Seat.Opening,K.Extinguished,B.SteamOff);
        art("steady_step",B.Chocks,P.Rock,Seat.Detail,K.Arrived,B.GroundScud);
        art("rouse_stance",B.RaisingRest,P.Spirit,Seat.Opening,K.StatusCleared,B.RegainColour);
        art("loosen_wind",B.LetOutSilk,P.Spirit,Seat.Opening,K.StatusCleared,B.Unlace);
        art("brush_step",B.HeelBrush,moss,Seat.Slipstream,K.StatusCleared,B.FrayedLeaf,tail:1.29f);
        art("clay_guard",B.CrazedGlaze,clay,Seat.Pieces,K.Blocked,B.Chips);
        art("rebuff_tide",B.PushingComb,P.Glass,Seat.Rim,K.Arrived,B.PartedSurf);
        art("wake_spark",B.WakeFork,P.Arc,Seat.Opening,K.StatusCleared,B.ShortCircuit);
        art("petrify",B.LithicSleeve,P.Rock,Seat.Boundary,K.StatusApplied,B.PetrifiedSeam);
        art("charm",B.PeachGlance,petal,Seat.Slipstream,K.StatusApplied,B.Wisp,tail:1.69f);
    }
}
