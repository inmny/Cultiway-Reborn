using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void FoundryBook(Page art)
    {
        var iron=new P("#261f32","#483745","#806863","#c49365","#ffe2a1","#ff8027");
        var cold=new P("#251c3f","#313451","#637290","#cddadd","#fffcec","#87e5df");
        var scarlet=new P("#3e1931","#69213c","#b83435","#f3913a","#fff5aa","#ffd463");
        var gears=new P("#281e30","#68392c","#ab6833","#eeb461","#ffefc9","#78e7cf");
        var silk=new P("#31223c","#513763","#9061a8","#e4a6bf","#ffeed8","#62d5d1");
        art("iron_sand",B.GritCrawl,iron,on:K.StatusApplied,response:B.GroundScud,tail:3.99f);
        art("melt_ore",B.MoltenRun,iron,Seat.Exchange);
        art("temper_ore",B.QuenchLine,cold,Seat.Exchange,K.Grown,B.SteamOff);
        art("forge_ward",B.RaiseScales,iron,Seat.Aid,K.StatusApplied,B.Clang);
        art("gather_ore",B.AttractedIngot,cold,Seat.Exchange,K.Arrived,B.WeightDrop);
        art("shake_anvil",B.AnvilPeal,iron,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Ripple,8.22f,.54f,.74f,.59f,directional:true));
        art("cast_weapon",B.HotSpear,P.Flame,on:K.StatusApplied,response:B.Clang,tail:2.41f);
        art("hundred_heat",B.HammerKiln,iron,on:K.StatusApplied,response:B.Wick);

        art("drive_relic",B.TurningVessel,cold,on:K.StatusApplied,response:B.Clang,tail:2.81f);
        art("quench_steel",B.AwakeSpirit,iron,Seat.Exchange);
        art("draw_iron",B.MagneticPull,cold,on:K.Pulled,response:B.WeightDrop,
            beat:new(Front.Thread,8.53f,.39f,.72f,.76f));
        art("mend_relic",B.PatchCrack,gears,Seat.Exchange,K.Repaired,B.FlareKnot);
        art("chime_relic",B.ChimingRings,gears,on:K.StatusApplied,response:B.BrokenNote,
            beat:new(Front.Ripple,8.31f,.49f,.86f,.49f));
        art("split_weapon",B.CleaveArmour,cold,on:K.StatusApplied,response:B.PittedIron,
            beat:new(Front.Thrust,2.98f,.53f,.76f,0,path:new(.48f,.076f,-.09f,.19f,start:.36f,finish:.66f,baseReach:.12f)));
        art("mail_relic",B.Gorget,cold,Seat.Wear,K.StatusApplied,B.Clang);
        art("treasure_song",B.FloodOfSteel,cold,on:K.Pulled,response:B.WrongWay);

        art("link_vein",B.BuriedPennon,scarlet,on:K.StatusApplied,response:B.GroundScud,tail:4.83f);
        art("set_flag",B.PitchStandard,gears,Seat.Exchange,K.Repaired,B.WeightDrop);
        art("move_array",B.MoveCentre,scarlet,Seat.Exchange,K.Arrived,B.WeightDrop);
        art("trap_array",B.ClosedRanks,P.Jade,on:K.StatusApplied,response:B.Shackle);
        art("guard_array",B.Rampart,gears,on:K.Intercepted,response:B.Clang);
        art("tear_array",B.StakeHammer,cold,on:K.ObjectContact,response:B.SnappedEdge,
            beat:new(Front.Line,8.56f,.41f,.78f,.74f));
        art("reverse_array",B.TurningStandard,scarlet,on:K.Repaired,response:B.FlagTurns,tail:2.97f);
        art("death_array",B.ExecutingFlags,scarlet,on:K.StatusApplied,response:B.PinStrike);

        art("puppet_thread",B.CatchingBobbin,gears,on:K.Pulled,response:B.Shackle,tail:11.71f);
        art("order_doll",B.SteelJaws,gears,on:K.StatusApplied,response:B.Clang,
            beat:new(Front.Thread,8.39f,.37f,.82f,.71f));
        art("puppet_swap",B.CrossedBodies,gears,Seat.Exchange);
        art("sew_doll",B.Restring,gears,Seat.Exchange,K.Repaired,B.FlareKnot);
        art("share_mind",B.DividedLight,P.Jade,on:K.StatusApplied,response:B.BentSight,tail:3.21f);
        art("leave_doll",B.FoldServant,gears,Seat.Exchange);
        art("burst_doll",B.SplinterHeart,scarlet,on:K.Damage,response:B.ScorchedKernel);
        art("combine_dolls",B.Assemble,gears,on:K.Intercepted,response:B.SnappedEdge);

        art("draw_silk",B.WarpReel,silk,on:K.StatusApplied,response:B.Shackle,tail:7.18f);
        art("entwine",B.DoubleStrand,silk,on:K.StatusApplied,response:B.SilkWrap,
            beat:new(Front.Thread,8.42f,.47f,.89f,.62f));
        art("weave_shield",B.WovenScreen,silk,on:K.Intercepted,response:B.TornWeft);
        art("mend_robe",B.Darning,silk,Seat.Exchange,K.Repaired,B.FlareKnot);
        art("flying_shuttle",B.Shuttle,silk,on:K.StatusApplied,response:B.PinStrike,tail:5.31f);
        art("cut_thread",B.ThreadKnife,cold,on:K.ObjectContact,response:B.TornWeft,
            beat:new(Front.Thrust,2.84f,.32f,.62f,0,sweep:true,path:new(.41f,.034f,.16f,1.14f,start:.29f,finish:.64f)));
        art("heaven_robe",B.RainCape,silk,Seat.Wear,K.StatusApplied,B.SilkWrap);
        art("weave_net",B.FlyingLoom,silk,on:K.StatusApplied,response:B.SilkWrap);
    }
}
