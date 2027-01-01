using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void WaysideBook(Page art)
    {
        var grain=new P("#473023","#855427","#bc8e37","#ebc75e","#fff6af","#ffe987");
        var clay=new P("#331e28","#61393b","#a46545","#e69a51","#fce5a1","#eeb465");
        var bark=new P("#263235","#345334","#718338","#bad64c","#fff59a","#d1ec77");
        var surf=new P("#14264b","#16588d","#357db2","#4bd3d6","#eaffec","#aceff9");
        art("falling_bough",B.SeveredBough,bark,Seat.Slipstream,K.Damage,B.WoodCurl,tail:2.2f);
        art("clean_earth",B.EarthSieve,grain,Seat.Opening,K.TileChanged,B.UnsealEarth);
        art("loam_press",B.SoilRammer,clay,Seat.Opening,K.TileChanged,B.UnsealEarth);
        art("thaw_tile",B.WinterThread,P.Flame,Seat.Slipstream,K.TileChanged,B.SteamOff,tail:1.7f);
        art("chill_lava",B.DousingLadle,P.Glass,Seat.Opening,K.TileChanged,B.CooledShell);
        art("heavy_dew",B.LeadDrop,surf,Seat.Detail,K.StatusApplied,B.CrestFoam);
        art("ember_snare",B.AshSeal,P.Flame,Seat.Opening,K.Damage,B.ScorchedKernel);
        art("grain_breath",B.Winnow,grain,Seat.Opening,K.Grown,B.GoldHarvest);
        art("reed_spark",B.ReedPipe,P.Flame,Seat.Opening,K.StatusApplied,B.Wick);
        art("copper_rivet",B.RivetPliers,P.Bronze,Seat.Opening,K.Repaired,B.Clang);
        art("frost_fold",B.HingedIce,P.Glass,Seat.Detail,K.StatusApplied,B.IceRoots);
        art("snowball",B.PowderTrail,P.Glass,Seat.Slipstream,K.StatusApplied,B.IceShards,tail:2.91f);
        art("flare_crack",B.FlintStrike,P.Flame,Seat.Opening,K.Ignited,B.Wick);
        art("pillar_flake",B.GravelLift,clay,Seat.Opening,K.Damage,B.ClaspedGravel);
        art("shore_ring",B.Oars,surf,Seat.Opening,K.Damage,B.SurfFlukes);
        art("dropped_bell",B.BellRibbon,P.Bronze,Seat.Detail,K.StatusApplied,B.ShortCircuit);
        art("rinse_timber",B.DrenchedCloth,P.Glass,Seat.Opening,K.Extinguished,B.SteamOff);
        art("scour_grit",B.GrindingDust,grain,Seat.Detail,K.StatusApplied,B.PittedIron);
        art("flare_lift",B.EmberFlick,P.Flame,Seat.Opening,K.Ignited,B.Wick);
        art("bark_scale",B.BarkVeins,bark,Seat.Boundary,K.Intercepted,B.FrayedLeaf);
        art("fan_ember",B.BrazierFan,P.Flame,Seat.Opening,K.Ignited,B.Wick);
        art("branch_snap",B.SnappedTwig,bark,Seat.Detail,K.Damage,B.WoodCurl);

        art("sea_skim",B.TideParting,surf,Seat.Pieces,K.Ground,B.CrestFoam);
        art("foam_tide",B.BreakerFoam,P.Glass,Seat.Pieces,K.Damage,B.SurfFlukes);
        art("return_current",B.TurningVolt,P.Arc,Seat.Pieces,K.Damage,B.ShortCircuit);
        art("rolling_cobble",B.SkippingGrit,clay,Seat.Slipstream,K.Arrived,B.GroundScud,tail:2.3f);
        art("sand_jaws",B.RockHinge,grain,Seat.Pieces,K.Damage,B.ClaspedGravel);
        art("crawling_bolt",B.SnakeKey,P.Arc,Seat.Opening,K.Damage,B.ShortCircuit);
        art("thunder_knock",B.BronzeKnocker,P.Arc,Seat.Opening,K.StatusApplied,B.ShortCircuit);
        art("prism_burst",B.SplitSpectrum,P.Glass,Seat.Opening,K.Damage,B.NoonRay);
        art("geyser_lift",B.WellLip,P.Glass,Seat.Boundary,K.Ground,B.SurfFlukes);
        art("fold_sail",B.ClewLine,P.Spirit,Seat.Opening,K.Braked,B.FrayedLeaf);
        art("fish_leap",B.WaterFins,surf,Seat.Slipstream,K.WaterReached,B.CrestFoam,tail:2.07f);
        art("dune_fan",B.PourSand,grain,Seat.Opening,K.Damage,B.ClaspedGravel);
        art("ember_star",B.CoalOrbit,P.Flame,Seat.Boundary,K.Pulled,B.ScorchedKernel);
        art("verdant_balm",B.OiledBud,bark,Seat.Opening,K.Healed,B.NewLeaf);
        art("hopping_coal",B.CinderSkip,P.Flame,Seat.Slipstream,K.Ignited,B.Wick,tail:1.33f);
        art("water_press",B.TidalRam,surf,Seat.Boundary,K.Arrived,B.PartedSurf);
        art("wall_spark",B.BronzeClash,P.Arc,Seat.Opening,K.Damage,B.ShortCircuit);

        art("nurture",B.SeedlingLadder,bark,Seat.Delivery);
        art("break_cast",B.PinchedWords,P.Steel,Seat.Delivery);
        art("stoke",B.ForgeBellows,P.Flame,Seat.Delivery);
        art("spring_well",B.RisingBrooks,P.Glass,Seat.Soil,K.Healed,B.NewLeaf);
        art("spring_ring",B.TurningEddies,surf,Seat.Soil,K.Healed,B.RegainColour);
        art("spirit_summon",B.SpiritLure,P.Spirit,Seat.Opening,K.Arrived,B.BrokenEgg);
    }
}
