using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void MetalWoodBook(Page art)
    {
        var gold=new P("#342135","#7d4430","#c08c42","#ffe097","#fff9da","#cae9f8");
        var green=new P("#1e2731","#194935","#438051","#9fd964","#fcffbb","#c3dc80");

        art("metal_needles",B.NeedleReel,gold,Seat.Opening,K.Damage,B.PinStrike);
        art("orbit_plate",B.InsetMail,P.Bronze,Seat.Opening,K.Blocked,B.Clang);
        art("copper_hook",B.ChainRelease,P.Bronze,Seat.Opening,K.Pulled,B.Shackle);
        art("armor_fade",B.RustCast,P.Rock,Seat.Opening,K.StatusApplied,B.PittedIron);
        art("mend_armor",B.ColdForge,gold,Seat.Opening,K.StatusCleared,B.Clang);
        art("returning_disc",B.DiscFlick,gold,Seat.Opening,K.Damage,B.SnappedEdge);
        art("iron_hammer",B.LeadTassel,P.Rock,Seat.Opening,K.TileBatch,B.UnsealEarth);
        art("heavy_nail",B.NailEye,P.Steel,Seat.Opening,K.ResourceDrained,B.DrySpring);
        art("draw_metal",B.Filings,gold,Seat.Exchange);
        art("gold_mail",B.GoldenHarness,gold,Seat.Aid,K.StatusApplied,B.Clang);

        art("thorn_pod",B.ThornKernel,green,on:K.StatusApplied,response:B.ThornLock,tail:3.49f);
        art("thorn_pierce",B.SwitchBend,green,Seat.Opening,K.Damage,B.FrayedLeaf);
        art("bough_cage",B.BudTrap,green,Seat.Opening,K.StatusApplied,B.ThornLock);
        art("spring_heal",B.HerbFlower,green,Seat.Opening,K.Healed,B.RegainColour);
        art("wind_step",B.WillowWake,P.Jade,Seat.Trace,K.Arrived,B.GroundScud,tail:5.67f);
        art("guide_branch",B.GraftTip,green,Seat.Opening,K.Extinguished,B.SteamOff);
        art("transplant",B.RootBall,green,Seat.Exchange);
        art("leaf_cover",B.LeafFan,green,Seat.Opening,K.TileChanged,B.LaidLeaf);
        art("ripen_berries",B.PollenPouch,green,Seat.Opening,K.Grown,B.RedBerries);
        art("vine_tether",B.CoiledCane,green,Seat.Opening,K.Pulled,B.ThornLock);
        art("nourish_dew",B.ReedPearl,green,Seat.Opening,K.ResourceRestored,B.CrestFoam);
        art("bark_shelter",B.CorkBracer,green,Seat.Opening,K.StatusApplied,B.NewLeaf);
        art("bramble_grove",B.HedgeThicket,green,on:K.StatusApplied,response:B.ThornLock);
    }
}
