using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void HiddenWeaponsBook(Page art)
    {
        var haze=new P("#2d1736","#41204d","#62356e","#b283bf","#f2dbff","#f3aded");
        var frost=new P("#1a2d59","#2876a3","#66abc4","#b9edff","#fffef9","#bfceff");
        var ash=new P("#35202d","#553540","#896249","#d69e61","#ffe7a9","#dbac77");
        var bough=new P("#23323d","#28513e","#5f8044","#b4d55f","#ffffd1","#abdb61");
        var ware=new P("#163853","#20556b","#347b83","#73beb6","#dcefc8","#6aa097");
        var gleam=new P("#132443","#11624c","#3fa85d","#b0ea69","#ffffc2","#9afcae");
        art("water_surge",B.AdvancingFoam,P.Glass,Seat.Rim,K.Damage,B.CrestFoam);
        art("wind_prune",B.BranchPruners,bough,Seat.Opening,K.Damage,B.WoodCurl);
        art("water_lash",B.TwinedLash,P.Jade,Seat.Rim,K.Damage,B.SurfFlukes);
        art("sear_thread",B.BurnishedEye,P.Flame,Seat.Slipstream,K.StatusApplied,B.Wick,tail:2.91f);
        art("lateral_bolt",B.StaticAntlers,P.Arc,Seat.Slipstream,K.Damage,B.ShortCircuit,tail:1.71f);
        art("lob_stone",B.OreBand,ash,Seat.Slipstream,K.Damage,B.Chips,tail:1.49f);
        art("warm_lantern",B.WarmTassels,P.Bronze,Seat.Opening,K.StatusCleared,B.RegainColour);
        art("restore_gait",B.WillowSplint,bough,Seat.Detail,K.StatusCleared,B.NewLeaf);
        art("wood_wisp",B.FireflySheath,gleam,Seat.Slipstream,K.Damage,B.FrayedLeaf,tail:1.93f);
        art("vine_snap",B.BindweedCoil,bough,Seat.Opening,K.Damage,B.WoodCurl);
        art("clear_blight",B.RueCup,gleam,Seat.Opening,K.StatusCleared,B.FrayedLeaf);
        art("nudge_feather",B.WindQuill,P.Spirit,Seat.Slipstream,K.Arrived,B.FrayedLeaf,tail:1.69f);
        art("sand_spray",B.SandFlick,ash,Seat.Opening,K.Damage,B.GroundScud);
        art("stone_wedge",B.WedgeSeam,P.Rock,Seat.Detail,K.Damage,B.Chips);
        art("swim_slap",B.SprayingFingers,P.Glass,Seat.Opening,K.WaterReached,B.CrestFoam);
        art("sand_spindle",B.AugerFlutes,ash,Seat.Slipstream,K.Damage,B.ClaspedGravel,tail:1.71f);
        art("frost_awl",B.SnowDrill,frost,Seat.Slipstream,K.Damage,B.IceShards,tail:1.61f);
        art("ice_mallet",B.MalletHoop,frost,Seat.Boundary,K.Damage,B.IceShards);
        art("fissure_ridge",B.UpturnedSeam,P.Rock,Seat.Pieces,K.Damage,B.PeakCompression);
        art("loose_bough",B.WindingKey,bough,Seat.Opening,K.StatusCleared,B.Unlace);
        art("bouncing_seed",B.SeedFluff,bough,Seat.Slipstream,K.Damage,B.FrayedLeaf,tail:1.37f);
        art("roof_pebble",B.EaveDust,ware,Seat.Slipstream,K.Damage,B.GlazeChips,tail:1.99f);
        art("cross_fall",B.HangingWeft,P.Glass,Seat.Rim,K.Damage,B.CrestFoam);
        art("forked_flame",B.TwinSpouts,P.Flame,Seat.Opening,K.Damage,B.Wick);
        art("twin_leaf",B.DoubleMidrib,gleam,Seat.Detail,K.Damage,B.FrayedLeaf);
        art("shadow_shears",B.DarkHinge,haze,Seat.Detail,K.StatusCleared,B.Unlace);
        art("rising_prism",B.MirroredFlute,frost,Seat.Detail,K.Damage,B.Chips);
        art("sky_spear",B.PointTassels,P.Bronze,Seat.Rim,K.Damage,B.PinStrike);
        art("flow_silver",B.MercuryThreads,P.Steel,Seat.Slipstream,K.Damage,B.Clang,tail:2.17f);
        art("curved_twig",B.WillowBow,bough,Seat.Slipstream,K.Damage,B.WoodCurl,tail:1.53f);
        art("ricochet_needle",B.ThreadEye,P.Steel,Seat.Rim,K.Reflected,B.StruckEye);
        art("sweep_ray",B.SunlitRadius,P.Bronze,Seat.Rim,K.Damage,B.NoonRay);
        art("tile_scatter",B.RainShingles,ware,Seat.Detail,K.Damage,B.GlazeChips);
        art("split_frost",B.FrostCleavage,frost,Seat.Detail,K.Split,B.IceShards);
        art("gleam_mend",B.MendingPair,gleam,Seat.Slipstream,K.Healed,B.ClosedStitch,tail:1.57f);
        art("fire_tornado",B.RisingBrands,P.Flame,Seat.Boundary,K.Ignited,B.Wick);
        art("homing_volley",B.FallingEscort,P.Steel,Seat.Slipstream,K.Damage,B.StarDust,tail:2.71f);
    }
}
