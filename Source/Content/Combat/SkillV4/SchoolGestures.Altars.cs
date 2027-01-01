using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void AltarsBook(Page art)
    {
        var red=new P("#3a1e32","#7b252e","#b33a1e","#e89639","#fff6af","#ffdc77");
        var dusk=new P("#231438","#382b60","#534eac","#90ace8","#fffcdc","#b2e7ff");
        art("grace_ray",B.Mani,P.Bronze,on:K.StatusApplied,response:B.FlareKnot);
        art("precept",B.Repent,P.Bronze,Seat.Wear,K.StatusCleared,B.Unlace);
        art("sutra",B.Chant,P.Bronze,on:K.StatusApplied,response:B.BrokenNote,
            beat:new(Front.Ripple,8.29f,.63f,.91f,.34f));
        art("exorcise_demon",B.Vajra,P.Bronze,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Line,7.47f,.72f,.93f,.84f));
        art("redeem",B.ShrineFlower,P.Glass,on:K.StatusApplied,response:B.WakeLamp);
        art("monk_beads",B.StringBead,P.Bronze,on:K.Intercepted,response:B.Clang,tail:2.1f);
        art("mercy_step",B.LotusSteps,P.Jade,Seat.Trace,K.Arrived,B.LotusToe,tail:4.54f);
        art("vajra_palm",B.JudgementPalm,P.Bronze,on:K.Arrived,response:B.GroundScud);

        art("votive",B.VotiveLantern,red,on:K.StatusCleared,response:B.WakeLamp,tail:2.81f);
        art("give_incense",B.Joss,P.Bronze,Seat.Aid,K.ResourceRestored,B.FlareKnot);
        art("bless",B.OilDrop,red,Seat.Aid,K.Healed,B.BloodPulse);
        art("invoke_guardian",B.RiseFromFire,red,on:K.Arrived,response:B.LeaveFlag);
        art("divine_form",B.RadiantSilk,red,Seat.Wear,K.StatusApplied,B.ShieldBack);
        art("ward_house",B.DoorTablet,red,on:K.StatusApplied,response:B.PinStrike);
        art("temple_gate",B.RamGate,red,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Line,7.9f,.62f,.94f,.98f));
        art("holy_precinct",B.LampTerrace,red,on:K.StatusApplied,response:B.Shackle);

        art("royal_writ",B.Patent,red,on:K.StatusApplied,response:B.CommandSeal);
        art("drum_order",B.DrumSignal,red,Seat.Aid,K.StatusApplied,B.FlareKnot);
        art("citadel",B.JacketWall,P.Rock,Seat.Aid,K.StatusApplied,B.KnitRibs);
        art("border_flag",B.FourFlags,red,on:K.StatusApplied,response:B.Shackle);
        art("stone_wall",B.BraceStone,P.Rock,Seat.Grip,K.Intercepted,B.UnsealEarth);
        art("spirit_screen",B.ShuttleShield,P.Glass,Seat.Detail,K.Intercepted,B.CrestFoam);
        art("message",B.MatchingToken,P.Bronze,Seat.Aid,K.StatusApplied,B.WakeLamp);
        art("dawn_chime",B.AwakeQuill,red,Seat.Detail,K.StatusCleared,B.WakeLamp);
        art("thunder_might",B.RollingDrum,dusk,Seat.Grip,K.StatusApplied,B.Clang);
        art("oath_guard",B.GoldCincture,P.Bronze,Seat.Wear,K.StatusApplied,B.ShieldBack);
        art("ordered_ranks",B.TwoColumns,red,on:K.Arrived,response:B.GroundScud);
        art("conscript",B.GeneralOrder,red,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Line,8.78f,.51f,.88f,.59f));
        art("return_flag",B.RecallPennon,red,on:K.Pulled,response:B.WrongWay,
            travel:Course(.73f,1.29f,1,.51f,.62f));
        art("land_seal",B.CornerKeeps,red,on:K.StatusApplied,response:B.Shackle);

        art("star_hook",B.DipperTail,dusk,on:K.Pulled,response:B.WrongWay,tail:4.74f,
            travel:Course(.98f,1.48f,1,1.04f,.42f));
        art("north_star",B.PolarThread,P.Glass,on:K.Pulled,response:B.WrongWay,
            beat:new(Front.Thread,8.97f,.368f,.93f,.67f));
        art("fire_star",B.RedTwin,P.Flame,on:K.StatusApplied,response:B.Wick,tail:2.93f);
        art("orbit_well",B.StarSwirl,dusk,on:K.Pulled,response:B.GroundScud);
        art("star_drop",B.StarOmen,dusk,Seat.Grip,K.Ground,B.MeteorBurst);
        art("moon_crescent",B.MoonTilt,dusk,Seat.Grip,K.Damage,B.PinStrike);
        art("sunbeam",B.MorningGate,P.Bronze,Seat.Grip,K.Damage,B.FlareKnot);
        art("sand_meteor",B.Abrasive,P.Rock,Seat.Detail,K.Ground,B.UnsealEarth);
        art("hail_fall",B.ColdFlake,P.Glass,Seat.Detail,K.Ground,B.IceShards);
        art("starlight",B.ColdChord,dusk,on:K.StatusCleared,response:B.WakeLamp,
            beat:new(Front.Line,9.93f,.29f,.53f,.41f));
        art("pale_orbit",B.Venus,P.Steel,on:K.Pulled,response:B.WrongWay,tail:3.19f);
        art("shooting_star",B.FallingEmber,P.Flame,on:K.StatusApplied,response:B.MeteorBurst,tail:4.06f);
        art("sidereal",B.StepOnStars,dusk,Seat.Trace,K.Arrived,B.StarFoot,tail:5.31f);
        art("meteor_shower",B.StarsOnEarth,P.Flame,on:K.StatusApplied,response:B.Wick);
    }
}
