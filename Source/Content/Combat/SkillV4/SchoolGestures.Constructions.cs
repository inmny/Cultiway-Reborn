using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void ConstructionsBook(Page art)
    {
        var ember=new P("#371b32","#842935","#d5521f","#ffb64e","#fff4bb","#ffda91");
        var frost=new P("#283554","#37638b","#47afc8","#b2ecf3","#fffffc","#cffffe");
        var force=new P("#28254f","#343a8b","#6965cf","#99ccfe","#fbf8ff","#90fdf2");
        var gold=new P("#322c48","#67494b","#b07742","#f5cd70","#fffde4","#ffe89f");
        var gate=new P("#261737","#443071","#8058a9","#dfa5f2","#fff0c7","#7fefcb");
        art("ember_arrow",B.CoalArrow,ember,on:K.StatusApplied,response:B.Wick,tail:2.93f);
        art("glacier_pike",B.IceLance,frost,on:K.StatusApplied,response:B.IceLock,tail:3.1f);
        art("arc_chain",B.StormFork,force,Seat.Grip,K.Damage,B.ShortCircuit);
        art("slicing_gust",B.CurlingGust,P.Glass,Seat.Grip,K.Damage,B.FurCuts);
        art("basalt_star",B.ObsidianFall,P.Rock,on:K.StatusApplied,response:B.UnsealEarth,tail:3.36f);
        art("hail_ward",B.PackedHail,frost,on:K.Intercepted,response:B.SnappedEdge);
        art("fire_gems",B.OrbitCoal,ember,on:K.StatusApplied,response:B.Wick,tail:1.73f);
        art("crosswind",B.PolarEye,frost,on:K.Arrived,response:B.SplashDrop);

        art("mana_bullet",B.ChargedCore,force,on:K.Arrived,response:B.ShortCircuit,tail:2.89f);
        art("straight_ray",B.LensStack,force,Seat.Grip,K.Damage,B.RefractedLight);
        art("spark_burst",B.BurstWave,force,on:K.Arrived,response:B.ShortCircuit,
            beat:new(Front.Ripple,8.27f,.45f,.81f,.69f,manifest:true,directional:true));
        art("pressure_field",B.WeightedPanels,force,on:K.Arrived,response:B.WeightDrop);
        art("vacuum",B.InvertedSink,force,on:K.Pulled,response:B.PressureWake,
            beat:new(Front.Inward,8.39f,.57f,1.03f,.31f));
        art("levitate",B.ColdFountain,force,on:K.Arrived,response:B.LiftingBands,
            beat:new(Front.Line,8.42f,.41f,.93f,.41f));
        art("boost_jump",B.TwinJets,force,Seat.Trace,K.StatusApplied,B.WeightDrop,tail:3.1f);
        art("mana_rapids",B.StarChannels,force,on:K.Pulled,response:B.ShortCircuit);

        art("keeper_mark",B.KeeperKey,gold,on:K.StatusApplied,response:B.LockFlash,tail:1.86f);
        art("glass_shield",B.ShrineShield,gold,Seat.Grip,K.StatusApplied,B.RefractedLight);
        art("refract",B.PrismaticGlass,P.Glass,Seat.Native,K.Reflected,B.RefractedLight);
        art("cleanse",B.OpenLock,gold,Seat.Aid,K.StatusCleared,B.Unlace);
        art("threshold",B.MarblePosts,gold,on:K.Intercepted,response:B.SnappedEdge);
        art("toll_bell",B.Belfry,gold,on:K.StatusApplied,response:B.HushedLips,
            beat:new(Front.Ripple,8.51f,.65f,1.27f,.19f,directional:true));
        art("break_sigil",B.SignaturePress,gold,on:K.StatusApplied,response:B.LockFlash,
            beat:new(Front.Thrust,2.67f,.46f,.76f,0,path:new(.41f,.12f,.06f,start:.36f)));
        art("protect_ally",B.CarryWall,gold,Seat.Aid,K.StatusApplied,B.LockFlash);
        art("firmament",B.TowerFort,gold,on:K.StatusApplied,response:B.LockFlash);

        art("gate_hook",B.SummonerCrook,gate,on:K.Pulled,response:B.HookPoint,tail:5.12f);
        art("conjure",B.TearCurtain,gate,Seat.Grip,K.Arrived,B.ClovenFloor);
        art("translocate",B.DualKey,gate,Seat.Grip);
        art("pact",B.DoubleCovenant,gate,Seat.Aid);
        art("banish",B.DismissingGate,gate,Seat.Aid);
        art("ferry_light",B.GuidingLamp,gate,on:K.StatusApplied,response:B.HookPoint,tail:2.37f);
        art("hunting_wisp",B.SearchFlame,gate,on:K.StatusCleared,response:B.NoonRay,tail:3.66f);
        art("gate_stride",B.ThroughSeam,gate,Seat.Trace,K.StatusCleared,B.NoonRay,tail:3.93f);
        art("worldgates",B.GateCourt,gate,on:K.Arrived,response:B.ClovenFloor);
    }
}
