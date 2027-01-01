using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void SenseBook(Page art)
    {
        var violet=new P("#27153a","#392965","#8243a1","#dc97de","#fff3c0","#b6efff");
        var night=new P("#1e123d","#323460","#70539a","#8e91df","#ffe3fe","#e487de");
        art("thought_pin",B.NeedleEye,P.Arc,on:K.StatusApplied,response:B.BrowLock,tail:3.4f,
            travel:Course(.74f,.72f,2,.31f,.27f));
        art("thread_pull",B.Tighten,P.Glass,on:K.Pulled,response:B.GroundScud,
            beat:new(Front.Thread,8.4f,.34f,.94f,.64f));
        art("clear_mind",B.Duster,P.Glass,Seat.Aid,K.StatusCleared,B.Unlace);
        art("soul_bell",B.Peal,P.Bronze,on:K.StatusCleared,response:B.WakeLamp);
        art("sense",B.VapourGauge,P.Jade,on:K.StatusCleared,response:B.WakeLamp);
        art("fetch",B.JadeTongs,P.Jade,Seat.Exchange);
        art("soul_snare",B.Snatch,violet,on:K.Pulled,response:B.GroundScud,
            beat:new(Front.Thread,7.89f,.49f,1.04f,.78f));
        art("spirit_erode",B.LeakingDust,night,Seat.Detail,K.ResourceDrained,B.CutBeads);
        art("reveal_gleam",B.LowTorch,P.Bronze,Seat.Grip,K.StatusCleared,B.WakeLamp);
        art("watch_sense",B.WanderEye,P.Glass,on:K.StatusCleared,response:B.WakeLamp);
        art("hands_free",B.PushingHand,P.Arc,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Line,7.94f,.394f,.71f,.91f));
        art("sense_duel",B.Clash,P.Steel,on:K.StatusApplied,response:B.BrowLock,
            beat:new(Front.Thread,8.22f,.37f,.81f,.68f));
        art("inner_wall",B.Blink,P.Arc,on:K.ResourceDrained,response:B.CutBeads);
        art("open_eyes",B.EyedPalm,P.Glass,on:K.ResourceDrained,response:B.CutBeads);

        art("butterfly_dream",B.DreamMoth,violet,on:K.StatusApplied,response:B.BentSight,tail:2.2f,
            travel:Course(1.06f,1.34f,3,.62f,.34f));
        art("false_body",B.LiftShadow,night);
        art("lost_path",B.ForkingMist,P.Spirit,on:K.Arrived,response:B.WrongWay);
        art("fog_steps",B.PetalTurn,violet,on:K.StatusApplied,response:B.DrunkPetal,tail:2.4f,
            travel:Course(1.20f,1.94f,2,.39f,.47f));
        art("veil_self",B.CloakHem,night,Seat.Grip,K.StatusApplied,B.EmptyRobe);
        art("smoke_pearl",B.GroundPearl,P.Spirit,Seat.Trace,K.StatusApplied,B.SmokeShell);
        art("bewilder",B.TwinVeils,violet,Seat.Detail,K.StatusApplied,B.BentSight);
        art("side_shade_step",B.WalkBehind,night,Seat.Trace,tail:4.6f);
        art("afterimage",B.LateShadow,night);
        art("mute_world",B.MuteCurtain,P.Steel,on:K.StatusApplied,response:B.BrokenNote);
        art("snow_blind",B.FrostMoth,P.Glass,on:K.StatusApplied,response:B.BentSight);
        art("shadow_cross",B.MothStep,violet,Seat.Trace,K.StatusApplied,B.EmptyRobe,tail:3.33f);
        art("five_haze",B.FiveCurtains,violet,on:K.StatusApplied,response:B.ClosedBloom);
        art("mirror_lake",B.SilverLake,P.Glass,on:K.Actor|K.Pulled,response:B.RecallStep);
    }
}
