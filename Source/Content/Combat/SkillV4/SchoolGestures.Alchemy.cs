using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void AlchemyBook(Page art)
    {
        var brass=new P("#461f37","#733037","#b45326","#ffac38","#fff9ac","#fd6332");
        var pulse=new P("#1e3343","#286586","#42a69b","#b0db72","#fffbcc","#a3ebd5");
        var oil=new P("#211c3b","#543863","#a9678e","#efab7b","#fff4c0","#acd277");
        var venom=new P("#261c37","#3d2257","#6e389a","#be7bce","#ffdfab","#ccfa7b");

        art("tame_flame",B.TongueFire,brass,on:K.StatusApplied,response:B.Wick,tail:3.82f);
        art("elixir_flame",B.ThreeHeats,P.Flame,on:K.Damage,response:B.FireRind);
        art("warm_kiln",B.TendCauldron,brass,Seat.Exchange);
        art("herbal_fog",B.PowderMists,pulse,on:K.Healed,response:B.RegainColour);
        art("melt_pill",B.PearlDown,brass,Seat.Exchange);
        art("lead_herb",B.GrappleSprig,pulse,on:K.Pulled,response:B.Shackle,beat:new(Front.Thread,8.41f,.32f,.93f,.68f));
        art("burst_pill",B.SplitPearl,P.Flame,on:K.Damage,response:B.ScorchedKernel,tail:2.19f);
        art("seal_kiln",B.CapKiln,brass,on:K.StatusApplied,response:B.SmokeShell);

        art("silver_needle",B.PassingGold,pulse,on:K.StatusApplied|K.Healed,response:B.Acupoint,tail:2.33f);
        art("diagnose",B.TakePulse,pulse,Seat.Exchange);
        art("stop_blood",B.Gauze,pulse,Seat.Aid,K.Healed,B.RegainColour);
        art("set_bone",B.Splints,P.Bronze,Seat.Aid,K.StatusCleared,B.Unlace);
        art("expel_poison",B.Lancet,venom,Seat.Aid,K.StatusCleared,B.ExtractThorn);
        art("lend_qi",B.BreathPassing,pulse,Seat.Aid,K.ResourceRestored,B.FlareKnot);
        art("close_pulse",B.SeverPulse,oil,on:K.ResourceDrained,response:B.DebtTransfer,
            beat:new(Front.Line,8.51f,.47f,.69f,.66f));
        art("rekindle",B.SpringDraught,pulse,on:K.Healed,response:B.RegainColour);

        art("gather_dew",B.DewPetiole,P.Glass,on:K.Pulled,response:B.SplashDrop,tail:3.14f);
        art("distil",B.Alembic,P.Jade,Seat.Exchange);
        art("separate_venom",B.PoisonTwist,venom,on:K.StatusApplied,response:B.BentSight,
            beat:new(Front.Thread,8.49f,.44f,1.05f,.59f));
        art("condense_juice",B.HandMill,oil,Seat.Exchange);
        art("separate",B.CrystalCleft,venom,Seat.Exchange);
        art("corrode",B.Pockmark,oil,on:K.StatusApplied,response:B.PittedIron,tail:3.88f);
        art("restore_form",B.PureDrops,P.Glass,Seat.Aid,K.StatusCleared,B.Unlace);
        art("marrow",B.GemSpring,P.Jade,on:K.ResourceDrained,response:B.WrongWay);
    }
}
