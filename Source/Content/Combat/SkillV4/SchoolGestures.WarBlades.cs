using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void WarBladesBook(Page art)
    {
        var sun=new P("#241e38","#584268","#887487","#f7c063","#fff8de","#ffdfb2");
        var iron=new P("#201b28","#3c343e","#68505b","#bf7955","#ffe391","#f0a158");
        var sky=new P("#183536","#225e63","#66a987","#d0d790","#fff9cd","#9be8d5");
        art("edge_light",B.WhiteOverhand,sun,on:K.Arrived,response:B.PiercingStar,
            beat:new(Front.Ripple,8.43f,.23f,.63f,.58f,directional:true));
        art("turn_blade",B.SilverReprise,P.Steel,on:K.StatusApplied,response:B.PiercingStar,
            beat:new(Front.Thread,8.07f,.14f,.57f,.61f));
        art("falling_oath",B.OathDescent,sun,on:K.StatusApplied,response:B.HushedLips);

        art("chop",B.CrescentChop,P.Flame,on:K.StatusApplied,response:B.ShatteredPlate,
            beat:new(Front.Line,8.35f,.57f,.73f,.69f));
        art("axe_halo",B.RedWhorl,iron,on:K.Pulled,response:B.PressureWake,tail:3.87f);
        art("cleft_peak",B.MountainSplitter,iron,on:K.Arrived,response:B.UnsealEarth);

        art("bell_shock",B.HammerPeal,P.Bronze,on:K.Arrived,response:B.WeightDrop);
        art("sunder_iron",B.AnvilBreaker,iron,on:K.StatusApplied,response:B.ShatteredPlate,
            beat:new(Front.Line,8.11f,.46f,.89f,.49f));
        art("landslip",B.FaultPlain,iron,Seat.Relief,on:K.StatusApplied,response:B.UnsealEarth);

        art("wing_arrow",B.RaptorShaft,sky,on:K.StatusApplied,response:B.PiercingStar,tail:3.61f);
        art("arrowhead",B.GooseWedge,sky,on:K.StatusApplied,response:B.BudScatter,tail:2.19f);
        art("star_shower",B.StarfallVolley,sky,on:K.StatusApplied,response:B.PiercingStar);
    }
}
