using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void PactsBook(Page art)
    {
        var soul=new P("#210d30","#3c2062","#7357aa","#9bcae1","#dffffa","#91f0dd");
        var bone=new P("#2c2031","#5e3541","#ab8063","#e1c893","#ffffda","#c7aa83");
        var venom=new P("#201e2f","#224336","#38944a","#a4d852","#fffda3","#c1ef8a");
        art("shade_arrow",B.ShadowFletch,soul,on:K.StatusApplied,response:B.BrowLock,tail:4,
            travel:Course(.83f,1.01f,1,.96f,.24f));
        art("call_echo",B.HauntStandard,P.Spirit,on:K.Pulled,response:B.GroundScud,tail:3.5f,
            travel:Course(1.06f,1.28f,2,.85f,.38f));
        art("soul_claw",B.SoulTalon,soul,on:K.Pulled,response:B.WrongWay,
            beat:new(Front.Thread,7.97f,.55f,.98f,.91f));
        art("soul_rope",B.OathChain,P.Steel,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Line,8.59f,.41f,.85f,.58f));
        art("soul_lamp",B.LanternMarch,P.Spirit,on:K.StatusCleared,response:B.WakeLamp);
        art("borrow_soul",B.LoanFlame,soul,tail:3.2f);
        art("hungry_host",B.UnfurlFlags,soul,on:K.Arrived,response:B.LeaveFlag);
        art("nether_gate",B.YinGate,P.Spirit,on:K.Arrived,response:B.LeaveFlag);

        art("bone_lance",B.Vertebrae,bone,on:K.StatusApplied,response:B.BurstPlate);
        art("grave_hand",B.GravePress,bone,on:K.StatusApplied,response:B.FrayedLeaf,
            beat:new(Front.Thrust,2.85f,.43f,.64f,0,path:new(.49f,.154f,-.26f,.25f,start:.36f,finish:.77f,baseReach:.22f)));
        art("bone_vest",B.Ribs,bone,Seat.Wear,K.StatusApplied,B.KnitRibs);
        art("corpse_order",B.EditedWrit,P.Flame,on:K.StatusApplied,response:B.CommandSeal,tail:1.93f);
        art("stitch_dead",B.Suture,bone,Seat.Aid,K.Healed,B.ClosedStitch);
        art("corpse_burst",B.TombRupture,bone,on:K.Arrived,response:B.GroundScud);
        art("raise_dead",B.Unearth,bone,Seat.Aid,K.Arrived,B.UnsealEarth);
        art("grave_fog",B.BoneParapet,bone,on:K.StatusApplied,response:B.TaintedBreath);

        art("gu_flight",B.Stinger,venom,on:K.StatusApplied,response:B.VenomBead,tail:2.1f,
            travel:Course(1.13f,1.58f,4,.49f,.39f));
        art("spirit_gu",B.Weevil,P.Steel,on:K.ResourceDrained,response:B.CutBeads,tail:2.92f,
            travel:Course(.78f,.71f,3,.14f,.23f));
        art("charm_gu",B.PoisonMoth,soul,on:K.StatusApplied,response:B.BentSight);
        art("life_gu",B.TwinHeart,P.Flame,Seat.Aid,K.Healed,B.BloodPulse);
        art("gu_vest",B.Carpet,venom,Seat.Wear,K.StatusApplied,B.ShieldBack);
        art("feed_gu",B.Hatch,venom,Seat.Aid,K.Arrived,B.CrackShell);
        art("hive_call",B.Nest,venom,on:K.Pulled,response:B.WrongWay);
        art("gu_cloud",B.DancingGnats,venom,on:K.ResourceDrained,response:B.CutBeads);
    }
}
