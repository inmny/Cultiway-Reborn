using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void SunMoonBook(Page art)
    {
        var moon=P.Moon;
        var gold=new P("#3c1824","#913335","#df5a1f","#f5b43b","#fffbbe","#ffda76");
        art("moon_eclipse",B.Penumbra,moon,on:K.StatusApplied,response:B.CloseEyes,tail:2.79f);
        art("shadow_siphon",B.PinchedShade,moon,Seat.Opening,K.Damage,B.Wisp);
        art("ground_shade",B.LaidSilhouette,moon,Seat.Opening,K.Damage,B.CloseEyes);
        art("shadow_pounce",B.HandShadow,moon,Seat.Opening,K.Damage,B.Wisp);
        art("snuff_gleam",B.SnuffShears,moon,Seat.Opening,K.StatusCleared,B.Unlace);
        art("grave_wind",B.FuneralDraft,moon,on:K.StatusApplied,response:B.Wisp,tail:3.72f);
        art("black_tide",B.DarkEstuary,moon,on:K.StatusApplied,response:B.CloseEyes);

        art("sun_crow",B.SunlitCrow,gold,on:K.StatusCleared,response:B.NoonRay,tail:2.49f);
        art("uncurse_touch",B.UndoKnot,gold,Seat.Opening,K.StatusCleared,B.Unlace);
        art("dawn_line",B.SunriseShutter,gold,Seat.Opening,K.Healed,B.NoonRay);
        art("cleanse_poison",B.PurgingTuft,gold,Seat.Opening,K.StatusCleared,B.FreshDew);
        art("clear_corruption",B.CorrosionBrush,gold,Seat.Opening,K.TileChanged,B.NoonRay);
        art("spirit_guard",B.YangCasings,gold,Seat.Opening,K.Blocked,B.FlashScale);
        art("return_mirror",B.BrassBack,gold,Seat.Native,K.Reflected,B.NoonRay);
        art("exorcise",B.FourLamps,gold,on:K.StatusCleared,response:B.Unlace);
        art("purify",B.BurnDross,gold,Seat.Exchange);
        art("solar_flare",B.Prominence,gold,on:K.StatusApplied,response:B.Wick);
        art("day_break",B.FirstSunrise,gold,on:K.StatusCleared,response:B.NoonRay);
    }
}
