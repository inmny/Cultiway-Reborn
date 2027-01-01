using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void PlainBook(Page art)
    {
        var night=new P("#1d1531","#3e254c","#604088","#c398eb","#fff8c4","#8bded5");
        var pearl=new P("#132e3f","#286d66","#57a081","#addd91","#fffee3","#fbdb95");
        var blood=new P("#331736","#732442","#c44458","#ff8364","#ffe2b9","#db777d");
        art("return_origin",B.UncutJade,night,on:K.StatusCleared,response:B.Unlace,tail:3.21f);
        art("break_screen",B.WedgeGrip,night,Seat.Opening,K.Blocked,B.SnappedEdge);
        art("fivefold_ray",B.ElementPlume,night,Seat.Nodes,K.ResourceDrained,B.DrySpring);
        art("chaos_ring",B.RingClappers,night,Seat.Opening,K.Damage,B.ShortCircuit);
        art("dissolve",B.SownLight,P.Bronze,Seat.Exchange);
        art("meld",B.FusingStream,night,Seat.Exchange);
        art("sever",B.WardCutter,night,on:K.StatusCleared,response:B.Unlace,tail:4.21f);
        art("chaos_splinters",B.FirstShatter,night,Seat.Opening,K.Damage,B.IceShards);
        art("inward_crystal",B.ClosingGeode,night,Seat.Opening,K.Blocked,B.IceShards);
        art("fray_ward",B.TangledWard,night,Seat.Opening,K.StatusCleared,B.Unlace);
        art("hungry_void",B.VoidMill,night,Seat.Relief,on:K.StatusCleared,response:B.Wisp);

        art("mana_dew",B.SlenderDew,pearl,Seat.Opening,K.ResourceRestored,B.FreshDew);
        art("spirit_pearl",B.PearlOyster,P.Glass,Seat.Opening,K.ResourceRestored,B.StarDust);
        art("mend_timber",B.Mortise,P.Rock,Seat.Opening,K.Repaired,B.WoodCurl);
        art("wash_circle",B.InflowTide,P.Glass,Seat.Opening,K.StatusCleared,B.CrestFoam);
        art("unseal_voice",B.OpenThroat,P.Bronze,Seat.Opening,K.StatusCleared,B.FirstVoice);
        art("blood_oath",B.LifeTithe,blood,Seat.Aid,K.ResourceDrained,B.BloodPulse);
        art("breath",B.InwardSigh,pearl,Seat.Exchange);
        art("first_aid",B.LinenCross,pearl,Seat.Opening,K.Healed,B.ClosedStitch);
        art("spirit_intake",B.ReedTap,P.Jade,Seat.Nodes,K.ResourceRestored,B.FreshDew);
        art("revive_ally",B.LifelineLamp,pearl,Seat.Opening,K.Arrived,B.ReturnPetals);
    }
}
