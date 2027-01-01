using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void AdversariesBook(Page art)
    {
        var rust=new P("#321927","#65302d","#963b26","#d76526","#ffe6a6","#ffc76b");
        var theatre=new P("#241435","#4b1658","#962b66","#ed7892","#ffdcc0","#b2befd");
        var old=new P("#291840","#514150","#9c6732","#e2ad43","#fff2b6","#dda67e");
        art("war_edge",B.RustScimitar,rust,on:K.StatusApplied,response:B.BurstPlate,
            travel:Course(.69f,.56f,1,.36f,.26f));
        art("war_roar",B.TornBanner,rust,on:K.StatusApplied,response:B.GroundScud);
        art("war_mail",B.MaliceCoat,rust,Seat.Wear,K.StatusApplied,B.ShieldBack);
        art("gather_malice",B.RecallSpoils,rust,on:K.ResourceRestored,response:B.FlareKnot,
            beat:new(Front.Thread,7.83f,.47f,1.06f,.79f));
        art("war_charge",B.Vanguard,rust,on:K.Arrived,response:B.GroundScud,tail:1.71f);
        art("forge_edge",B.Weld,P.Bronze,on:K.StatusApplied,response:B.Clang,tail:3.1f);
        art("asura",B.WarAspect,rust,Seat.Wear,K.StatusApplied,B.KnitRibs);
        art("seven_cuts",B.SevenAxes,rust,on:K.Arrived,response:B.GroundScud);

        art("demon_song",B.Murmur,theatre,on:K.StatusApplied,response:B.BentSight,
            beat:new(Front.Ripple,8.34f,.41f,.93f,.62f,manifest:true));
        art("bewitch",B.GazeVeil,theatre,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Line,7.62f,.59f,.61f,.67f));
        art("demon_shadow",B.PutOnMask,theatre,on:K.Arrived,response:B.LeaveFlag);
        art("move_thought",B.TossCare,theatre,on:K.StatusCleared,response:B.Unlace,tail:2.1f);
        art("heart_lure",B.Lure,theatre,on:K.StatusCleared,response:B.DrunkPetal,
            beat:new(Front.Thread,7.94f,.42f,.884f,.87f));
        art("demon_seed",B.BarbSeed,theatre,on:K.StatusApplied,response:B.MalignBud,tail:2.16f);
        art("possess_form",B.StolenFace,theatre,Seat.Wear,K.StatusApplied,B.EmptyRobe);
        art("false_heaven",B.Masks,theatre,on:K.StatusApplied,response:B.BrokenNote);

        art("ill_seal",B.KnotCash,old,on:K.ResourceDrained,response:B.DebtInk,tail:2.4f);
        art("read_weal",B.Sounding,P.Glass,on:K.StatusCleared,response:B.WakeLamp,
            beat:new(Front.Line,8.61f,.31f,.76f,.76f));
        art("take_luck",B.CutLuck,old,on:K.ResourceRestored,response:B.DebtTransfer,
            beat:new(Front.Thread,8.4f,.56f,.95f,.74f));
        art("pledge_luck",B.FloatingDebt,old,Seat.Wear,K.ResourceRestored,B.DebtInk);
        art("carry_doom",B.Parasol,old,Seat.Wear,K.ResourceDrained,B.DebtTransfer);
        art("pass_doom",B.ArrowFortune,old,on:K.ResourceDrained,response:B.DebtTransfer,
            beat:new(Front.Thread,8.81f,.48f,1.06f,.68f));
        art("reverse_lot",B.RewindDial,old,Seat.Wear,K.ResourceRestored,B.Unlace);
        art("call_calamity",B.TwelveHours,old,on:K.StatusApplied,response:B.PinStrike);
    }
}
