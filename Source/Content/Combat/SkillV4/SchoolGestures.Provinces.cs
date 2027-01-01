using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void ProvincesBook(Page art)
    {
        var coin=new P("#331f30","#795033","#aa8238","#e5c15e","#fffadd","#8fe1bc");
        var jade=new P("#172934","#246457","#508069","#a7ce72","#fff6b8","#85edb6");
        var nights=new P("#24203b","#323262","#596fa6","#99c6ec","#fffadd","#f3d57d");
        var red=new P("#431938","#821a32","#ba3434","#f48339","#ffe493","#efd9be");
        var road=new P("#2d2132","#643d38","#a26c3c","#efba64","#fff2c9","#d05636");

        art("foresee",B.BadPenny,coin,on:K.StatusApplied,response:B.FetterCoin,tail:1.83f);
        art("ask_sign",B.ShellCast,coin,Seat.Exchange);
        art("avoid_peril",B.FleeDoor,jade,Seat.Trace,K.Arrived,B.GroundScud,tail:3.77f);
        art("trace_item",B.QuestNeedle,coin,Seat.Exchange);
        art("bear_omen",B.HalfShell,red,Seat.Exchange,K.StatusApplied,B.FlareKnot);
        art("change_lot",B.FlipLine,red,Seat.Exchange);
        art("lamp_vow",B.WardedLamp,coin,Seat.Exchange,K.StatusApplied,B.Wick);
        art("crack_shell",B.DivinationCrack,coin,on:K.StatusApplied,response:B.PittedIron,
            beat:new(Front.Line,8.48f,.49f,.723f,.61f));
        art("hexagram",B.MovingLine,coin,on:K.StatusApplied,response:B.BrowLock,
            beat:new(Front.Thread,8.29f,.45f,1.02f,.74f));
        art("proclaim",B.DividedTurtle,coin,on:K.Healed,response:B.RegainColour);

        art("dragon_line",B.HillBack,jade,on:K.Pulled,response:B.UnsealEarth,tail:5.81f);
        art("survey",B.SurveyBowl,coin,Seat.Exchange);
        art("move_breath",B.OpenVein,jade,Seat.Exchange);
        art("stem_vein",B.EarthStiletto,coin,on:K.ResourceDrained,response:B.DrySpring,tail:1.66f);
        art("still_hill",B.FoldPeak,P.Rock,on:K.Repaired,response:B.NewLeaf);
        art("call_spring",B.Runlet,P.Glass,Seat.Exchange,K.TileChanged,B.CrestFoam);
        art("turn_soil",B.TwinClods,P.Rock,Seat.Exchange,K.TileChanged,B.UnsealEarth);
        art("bind_site",B.FourBearings,coin,on:K.Intercepted,response:B.SnappedEdge);

        art("starbeck",B.Starlance,nights,on:K.Arrived,response:B.StarDust,tail:4.11f);
        art("chart_star",B.FixedStar,nights,on:K.StatusCleared,response:B.WakeLamp,
            beat:new(Front.Line,8.23f,.35f,.97f,.67f));
        art("dipper_step",B.SevenSteps,nights,Seat.Trace,K.StatusApplied,B.StarDust,tail:7.13f);
        art("starlit",B.FittedSky,nights,Seat.Exchange);
        art("starfall",B.MeteorCore,P.Steel,on:K.Damage,response:B.ScorchedKernel,tail:3.79f);
        art("shift_star",B.PassStarlight,nights,Seat.Exchange,K.StatusApplied,B.FlareKnot);
        art("borrow_hours",B.BrassClock,coin,Seat.Exchange);
        art("wheel_sky",B.RotatingSphere,nights,on:K.Pulled,response:B.StarDust);

        art("abacus_bead",B.Reckoning,coin,on:K.StatusApplied,response:B.Clang,tail:2.73f);
        art("assay",B.Appraise,coin,Seat.Exchange);
        art("price_lot",B.PriceScale,coin,Seat.Exchange);
        art("swap_stock",B.TradeCrates,road,Seat.Exchange);
        art("borrow_gold",B.Advance,coin,Seat.Exchange);
        art("share_gold",B.GiveCoin,coin,Seat.Exchange);
        art("money_line",B.StrungCash,coin,on:K.Pulled,response:B.FetterCoin,
            beat:new(Front.Thread,8.36f,.43f,.93f,.63f));
        art("weigh_fate",B.BronzeWeight,coin,on:K.StatusApplied,response:B.WeightDrop);
        art("gather_wealth",B.EavesOfGold,coin,on:K.Pulled,response:B.WrongWay);

        art("clear_pass",B.CourierDart,road,on:K.StatusCleared,response:B.WakeLamp,tail:3.26f);
        art("guard_patron",B.ShoulderShield,road,Seat.Aid,K.StatusApplied,B.Clang);
        art("lock_goods",B.SealedCase,road,Seat.Exchange);
        art("follow_track",B.HomingSpike,road,on:K.StatusApplied,response:B.PinStrike,tail:4.79f);
        art("rear_guard",B.ReturningSabre,road,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Thrust,2.69f,.41f,.69f,0,sweep:true,path:new(.5f,.031f,-.31f,1.46f,start:.29f,finish:.81f)));
        art("rush_pass",B.OpenRoute,road,Seat.Trace,K.Arrived,B.GroundScud,tail:4.6f);
        art("call_flag",B.EscortCurtain,red,on:K.Intercepted,response:B.TornWeft);
        art("guard_cart",B.WagonRing,road,on:K.Healed,response:B.RegainColour);

        art("vermillion",B.RedStamp,red,on:K.StatusApplied,response:B.BrowLock,
            beat:new(Front.Line,8.39f,.43f,.87f,.53f,manifest:true));
        art("sign_note",B.TwoSeals,red,Seat.Exchange);
        art("test_seal",B.MatchProof,jade,Seat.Exchange);
        art("reclaim_gold",B.Refund,coin,Seat.Exchange);
        art("seal_bond",B.WaxProof,red,Seat.Exchange);
        art("stand_surety",B.Earnest,coin,Seat.Exchange);
        art("broken_word",B.BrokenPromise,red,Seat.Exchange);
        art("ink_clamp",B.PairedDeeds,red,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Thread,8.37f,.39f,.93f,.71f));
        art("pledge_arrow",B.OathSpike,red,on:K.StatusApplied,response:B.BrokenNote,tail:2.69f);
        art("bond_law",B.DeedCorners,red,on:K.Intercepted,response:B.PaperShreds);
    }
}
