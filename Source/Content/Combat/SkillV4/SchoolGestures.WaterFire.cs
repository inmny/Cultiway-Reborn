using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void WaterFireBook(Page art)
    {
        var rain=P.Rain;
        var gold=new P("#49212c","#8d3028","#da5421","#f49029","#fff296","#ffbc5c");
        art("tide_arrow",B.SilverFry,rain,on:K.Arrived,response:B.SurfFlukes,tail:4.7f);
        art("wave_stride",B.RippleHeel,rain,Seat.Opening,K.WaterReached,B.SurfFlukes);
        art("water_veil",B.Spillway,rain,on:K.Intercepted,response:B.CrestFoam);
        art("channel_ripple",B.RillFork,rain,Seat.Opening,K.Damage,B.CrestFoam);
        art("douse_mist",B.SprayFan,P.Glass,Seat.Opening,K.Extinguished,B.SteamOff);
        art("divert",B.WaterRace,rain,Seat.Exchange,K.TileChanged,B.CrestFoam);
        art("veil_mist",B.MistMantle,P.Glass,Seat.Aid);
        art("water_orb",B.GatherDrops,P.Glass,Seat.Opening,K.Damage,B.SurfFlukes);
        art("healing_rain",B.CloudSprinkler,rain,Seat.Opening,K.Healed,B.RegainColour);
        art("cleanse_miasma",B.FilterReeds,P.Spirit,Seat.Opening,K.ResourceDrained,B.DrySpring);
        art("undertow",B.CounterCurrent,rain,Seat.Opening,K.Pulled|K.Blocked,B.TowWake);
        art("stamina_spring",B.CuppedRill,P.Glass,Seat.Opening,K.ResourceRestored,B.CrestFoam);
        art("well_prison",B.InvertedWell,rain,on:K.StatusApplied,response:B.SurfFlukes);

        art("fireball",B.CinderPalm,gold,Seat.Opening,K.Ignited,B.ScorchedKernel);
        art("fire_serpent",B.CoalAdder,P.Flame,on:K.StatusApplied,response:B.Wick,tail:3.9f);
        art("fire_curtain",B.Braziers,P.Flame,on:K.Intercepted,response:B.ScorchedKernel);
        art("ember_trail",B.BoneCoals,gold,Seat.Soil,K.Ignited,B.Wick);
        art("fire_pass",B.CinderMarch,P.Flame,Seat.Trace,K.StatusApplied,B.Wick,tail:4.76f);
        art("heart_fire",B.BurningVeins,gold,Seat.Aid,K.ResourceDrained,B.ScorchedKernel);
        art("kindle_spark",B.SteelAndFlint,gold,Seat.Opening,K.Ignited,B.Wick);
        art("dry_shore",B.SearingFan,gold,Seat.Opening,K.TileChanged,B.SteamOff);
        art("thaw_aid",B.CuppedFlame,gold,Seat.Opening,K.StatusCleared,B.SteamOff);
        art("flame_breath",B.BreathValve,P.Flame,Seat.Opening,K.Damage,B.Wick);
        art("flame_ring",B.DoubleSash,gold,Seat.Opening,K.Blocked,B.ScorchedKernel);
        art("fire_pillar",B.RedPestle,P.Flame,Seat.Opening,K.Ignited,B.ScorchedKernel);
    }
}
