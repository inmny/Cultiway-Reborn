using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void MemoryBook(Page art)
    {
        var dream=new P("#1f173c","#42275f","#7165ae","#a3c1eb","#ffeed9","#e694c5");
        var thread=new P("#341536","#6f1932","#b63335","#f67e4e","#ffeab0","#eac97c");
        var ashen=new P("#23192e","#323154","#327184","#8ccbc1","#ffffd6","#ecb36c");
        var road=new P("#37222c","#64483d","#8c7136","#d6ad57","#fbffd5","#93ce67");
        var branch=new P("#251d31","#533237","#817046","#a7cc54","#fff5b3","#ffd7bc");
        art("dream_entry",B.SleepMoth,dream,on:K.StatusApplied,response:B.BentSight,
            travel:Course(1.03f,1.15f,2,.82f,.17f));
        art("dream_message",B.PillowSmoke,dream,Seat.Aid,K.StatusApplied,B.DreamLetter);
        art("dream_double",B.SleepingShell,dream,on:K.Arrived,response:B.SmokeShell);
        art("dream_step",B.SatinSurf,dream,Seat.Trace,K.StatusApplied,B.EmptyRobe,tail:4.6f);
        art("sleep_sand",B.SandBreath,dream,on:K.StatusApplied,response:B.Eyelids,
            beat:new(Front.Ripple,7.25f,.48f,1.03f,.73f));
        art("wake_dream",B.Clappers,P.Bronze,Seat.Aid,K.StatusCleared,B.WakeLamp);
        art("night_parade",B.NightTroupe,dream,on:K.Actor|K.Pulled,response:B.RecallStep,tail:4.81f);
        art("nightmare",B.CanopiedFerry,dream,on:K.StatusApplied,response:B.BrokenNote);

        art("seek_origin",B.OldKnot,thread,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Thread,8.72f,.38f,.93f,.79f,manifest:true));
        art("retribution",B.ReturnSpike,thread,on:K.StatusApplied,response:B.Shackle,tail:2.43f);
        art("shift_debt",B.TwoDebtors,thread,on:K.ResourceDrained,response:B.DebtTransfer,
            beat:new(Front.Thread,8.73f,.43f,1.07f,.71f));
        art("cut_tie",B.KinShears,thread,Seat.Wear,K.StatusCleared,B.Unlace);
        art("cause_nail",B.CopperNail,thread,on:K.StatusApplied,response:B.PinStrike);
        art("mirror_law",B.MirrorCord,thread,on:K.Pulled,response:B.WrongWay);
        art("cause_bridge",B.SilkBridge,thread,Seat.Trace,K.Arrived,B.FlareKnot,tail:5.31f);
        art("debt_net",B.KnotField,thread,on:K.Pulled,response:B.GroundScud);

        art("last_breath",B.WaningLight,ashen,on:K.Healed,response:B.BloodPulse,tail:2.9f);
        art("past_life",B.OldReflection,ashen,Seat.Wear,K.Healed,B.SmokeShell);
        art("turn_wheel",B.TwinFish,ashen,on:K.Pulled,response:B.WrongWay);
        art("new_life",B.TwelveYears,ashen,Seat.Grip,K.Arrived,B.Youth);
        art("white_ford",B.WhiteReeds,ashen,Seat.Trace,K.StatusCleared,B.Unlace,tail:3.72f);
        art("forget_river",B.MilkyWave,ashen,on:K.StatusApplied,response:B.DrunkPetal,
            beat:new(Front.Ripple,7.51f,.47f,1.27f,.41f));
        art("spirit_lantern",B.LastLamp,ashen,Seat.Aid,K.StatusCleared,B.Unlace);
        art("six_paths",B.SixDoors,ashen,on:K.StatusApplied,response:B.Shackle);

        art("seek_vein",B.TerrainSound,road,on:K.Pulled,response:B.WrongWay,
            beat:new(Front.Line,8.56f,.31f,.915f,.74f,manifest:true));
        art("shorten_land",B.FoldPath,road,Seat.Trace,K.Arrived,B.GroundScud,tail:4.6f);
        art("water_step",B.PondSteps,P.Glass,Seat.Detail,K.StatusCleared,B.WakeLamp);
        art("borrow_ridge",B.RidgeSlip,P.Rock,Seat.Detail,K.Arrived,B.UnsealEarth);
        art("track",B.ReedHat,road,on:K.StatusCleared,response:B.WakeLamp,tail:1.69f);
        art("cross_sea",B.FerryWind,P.Glass,Seat.Detail,K.Arrived,B.CrestFoam);
        art("return_way",B.BackToCamp,road,Seat.Exchange);
        art("leave_mark",B.Milestones,road,on:K.StatusApplied,response:B.Shackle);

        art("let_go",B.SpareFruit,branch,on:K.Healed,response:B.BloodPulse,tail:1.9f);
        art("take_hurt",B.TwoWounds,thread,Seat.Aid,K.Healed,B.ClosedStitch);
        art("prune",B.PruningHook,branch,on:K.Arrived,response:B.FrayedLeaf,
            beat:new(Front.Thrust,2.48f,.31f,.54f,0,sweep:true,path:new(.45f,.097f,.28f,-1.06f,start:.37f,finish:.82f)));
        art("fill_gap",B.Graft,branch,Seat.Aid,K.Healed,B.NewLeaf);
        art("renounce",B.LostLimb,thread,on:K.StatusApplied,response:B.FrayedLeaf,
            beat:new(Front.Line,7.68f,.54f,.88f,.74f));
        art("give_self",B.LastSpark,thread,Seat.Aid,K.Healed,B.BloodPulse);
        art("save_one",B.HeldFruit,branch,Seat.Aid,K.StatusApplied,B.ShieldBack);
        art("survival",B.HalfDead,branch,on:K.Healed,response:B.NewLeaf);
    }
}
