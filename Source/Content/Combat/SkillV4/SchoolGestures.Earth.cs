using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void EarthBook(Page art)
    {
        var silt=new P("#261b23","#51303b","#704738","#b2764e","#e6ab69","#c0a16f");
        art("peak_seal",B.BearingPeak,P.Rock,Seat.Opening,K.StatusApplied,B.PeakCompression);
        art("earth_spike",B.LeverUp,P.Rock,Seat.Opening,K.Damage,B.PeakCompression);
        art("stone_hop",B.RockSpring,P.Rock,Seat.Opening,K.Arrived,B.GroundScud);
        art("smother_tile",B.ClayLid,silt,Seat.Opening,K.Extinguished,B.SteamOff);
        art("plane_slope",B.ScreePlane,P.Rock,Seat.Opening,K.TileChanged,B.UnsealEarth);
        art("rolling_stone",B.ScreeTread,P.Rock,Seat.Slipstream,K.Damage,B.WeightDrop,tail:2.88f);
        art("earth_pass",B.BurrowPlough,P.Rock,Seat.Trace,K.StatusApplied,B.Clang,tail:5.41f);
        art("move_rock",B.CarriedLedge,P.Rock,Seat.Exchange,K.TileChanged,B.UnsealEarth);
        art("sinkhole",B.TerracedPit,silt,Seat.Relief,on:K.Pulled,response:B.UnsealEarth);
        art("restore_land",B.LevelStaff,P.Rock,Seat.Opening,K.TileChanged,B.UnsealEarth);
        art("mud_pool",B.SiltBlister,silt,Seat.Soil,K.StatusApplied,B.WeightDrop);
    }
}
