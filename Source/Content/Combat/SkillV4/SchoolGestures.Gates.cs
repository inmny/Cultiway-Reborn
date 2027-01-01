using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void GatesBook(Page art)
    {
        var space=new P("#1e1835","#3a2f67","#5b5b9f","#8fc6e7","#eeffff","#f1dd98");
        var time=new P("#2b2240","#16425e","#3b7e87","#7eccc2","#ffefae","#f1c476");
        art("fold_space",B.PleatedSpace,space,on:K.Arrived,response:B.SpaceSeam,tail:3.31f);
        art("void_step",B.FoldingStep,space,Seat.Opening,K.Arrived,B.SpaceSeam);
        art("exchange",B.ExchangeSteps,space,Seat.Exchange);
        art("rift",B.MisalignedBanks,space,on:K.Arrived,response:B.SpaceSeam);
        art("ally_portal",B.GateKey,P.Jade,Seat.Opening);
        art("black_hole",B.Accretion,space,Seat.Boundary,K.Pulled,B.SpaceSeam);
        art("sky_fence",B.EmptyCorridor,space,on:K.StatusApplied,response:B.LockFlash);

        art("turn_sand",B.HourTrail,time,on:K.StatusApplied,response:B.LeakingDust,tail:4.21f);
        art("borrow_hour",B.BorrowedHours,time,Seat.Aid,K.StatusApplied,B.StarDust);
        art("time_stop",B.NoonLock,time,Seat.Boundary);
        art("yesterday",B.YesterdayFord,time,on:K.Pulled,response:B.Rewound);
    }
}
