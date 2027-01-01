using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void MysteriesBook(Page art)
    {
        var grave=new P("#27243a","#454157","#8a827e","#d2ceae","#fff5d4","#a8ebd3");
        var quick=new P("#202946","#3d4778","#8598b9","#ccdfed","#fffce9","#e4a6ff");
        var spring=new P("#152e3e","#215257","#3f8a67","#acc47b","#ffed95","#aff9c1");
        var thought=new P("#291a44","#553869","#925f99","#d787af","#ffdcab","#b6e7f9");
        var page=new P("#241c3f","#493c68","#746ba1","#b9aae1","#fff0c3","#67e4eb");
        art("bone_spur",B.RibLance,grave,on:K.StatusApplied,response:B.SplinteredBone,tail:2.71f);
        art("raise_bones",B.TombBreak,grave,on:K.Arrived,response:B.ClovenFloor);
        art("rot",B.MouldBed,spring,on:K.StatusApplied,response:B.GnawingMoths,
            beat:new(Front.Ground,8.21f,.53f,.173f,0,beats:7,manifest:true));
        art("direct_dead",B.DreadOrder,grave,on:K.Damage,response:B.DreadSign,
            beat:new(Front.Thread,8.29f,.34f,.73f,.41f));
        art("grave_tithe",B.MarrowThread,grave,on:K.Healed,response:B.FreshDew,
            beat:new(Front.Thread,8.16f,.58f,1.21f,.73f));
        art("bone_cage",B.RibFence,grave,on:K.Intercepted,response:B.SplinteredBone);
        art("mend_spirit",B.KnitMarrow,grave,Seat.Aid);
        art("grave_winter",B.CairnSong,grave,on:K.Arrived,response:B.ClovenFloor);

        art("mercury",B.SilverPool,quick,on:K.StatusApplied,response:B.SilverClasp,tail:2.74f);
        art("turn_stone",B.PetrifyingEye,P.Rock,Seat.Grip,K.StatusApplied,B.PetrifiedEdge);
        art("change_shape",B.MoltedMail,spring,Seat.Wear,K.StatusApplied,B.FlashScale);
        art("enlarge",B.GiantSap,spring,Seat.Aid,K.StatusApplied,B.WeightDrop);
        art("shrink",B.NutShell,spring,on:K.StatusApplied,response:B.SmallPrint,
            beat:new(Front.Inward,8.43f,.47f,.84f,.68f,directional:true));
        art("brittle",B.FrostWedge,quick,on:K.StatusApplied,response:B.ShatteredPlate,
            beat:new(Front.Line,8.26f,.48f,.73f,.54f));
        art("featherweight",B.Levity,spring,Seat.Trace,K.StatusApplied,B.StartledWings,tail:3.29f);
        art("all_forms",B.MorphGrove,spring,on:K.StatusApplied,response:B.SmallPrint);

        art("whisper",B.CloseWhisper,thought,on:K.StatusApplied,response:B.EchoShell,
            beat:new(Front.Inward,8.36f,.37f,.89f,.41f,manifest:true));
        art("hypnosis",B.PendulumGaze,thought,on:K.StatusApplied,response:B.CloseEyes,
            beat:new(Front.Line,8.37f,.62f,1.16f,.56f));
        art("terror",B.Haunting,thought,on:K.Arrived,response:B.EmptyRobe,
            beat:new(Front.Ripple,8.31f,.45f,1.06f,.36f));
        art("dream_charm",B.DreamHalf,thought,Seat.Grip,K.StatusApplied,B.BentSight);
        art("mind_join",B.TwoWells,thought,Seat.Aid,K.ResourceRestored,B.FreshDew);
        art("mind_lock",B.InnerLatch,thought,on:K.StatusApplied,response:B.HushedLips,
            beat:new(Front.Thread,8.29f,.44f,.83f,.49f));
        art("wake",B.UnveilDream,thought,Seat.Aid,K.StatusCleared,B.Unlace);
        art("mindstorm",B.DreamAuditorium,thought,on:K.StatusApplied,response:B.CloseEyes);

        art("ether_probe",B.WanderingPage,page,on:K.StatusCleared,response:B.NoonRay,tail:3.21f);
        art("unweave",B.UnbindingHand,page,on:K.ObjectContact,response:B.SnappedEdge,
            beat:new(Front.Thread,8.27f,.43f,.81f,.67f));
        art("transcribe",B.MagicCopy,page,Seat.Wear,K.Grown,B.BoundVolume);
        art("mana_snare",B.WaveFork,page,on:K.ResourceDrained,response:B.CutBeads,
            beat:new(Front.Line,8.38f,.31f,.86f,.53f));
        art("counterspell",B.WhitePages,page,on:K.Intercepted,response:B.TornCorners);
        art("inhibit",B.SilentChapter,page,on:K.StatusApplied,response:B.HushedLips,tail:2.37f);
        art("fold_gate",B.SpaceFold,page,Seat.Trace,K.Arrived,B.TornCorners,tail:3.59f);
        art("sky_keep",B.FloatingTowers,page,on:K.StatusApplied,response:B.HushedLips);
    }
}
