using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void RimeBileBook(Page art)
    {
        var frost=new P("#23314d","#305990","#739dd2","#bfe7f6","#fffffd","#87eaf3");
        var toxin=new P("#271933","#442954","#824680","#d085b6","#fff7d3","#c5f06a");
        var bile=new P("#202036","#354345","#607938","#a5c853","#fcf3ba","#dfed59");
        art("ice_lance",B.CrystalNock,frost,Seat.Opening,K.Damage,B.IceShards);
        art("ice_lock",B.WinterHasp,frost,Seat.Opening,K.StatusApplied,B.IceRoots);
        art("frost_soil",B.SnowBud,frost,Seat.Opening,K.TileChanged,B.IceRoots);
        art("ice_screen",B.HoarfrostWall,frost,on:K.Intercepted,response:B.IceShards);
        art("shatter_frost",B.BrokenCrystal,frost,Seat.Opening,K.Damage,B.IceShards);
        art("frost_footing",B.IceStairs,P.Glass,Seat.Opening,K.TileChanged,B.IceRoots);
        art("frost_fan",B.GlacialHand,frost,Seat.Opening,K.Damage,B.IceShards);
        art("cold_mirror",B.RimeInlay,frost,Seat.Native,K.Reflected,B.IceRoots);
        art("ice_cell",B.CrystalGaol,frost,on:K.StatusApplied,response:B.IceRoots);
        art("blizzard_vortex",B.BlizzardEye,frost,Seat.Opening,K.StatusApplied,B.IceRoots);
        art("frost_bank",B.CrustedBank,frost,Seat.Soil,K.TileBatch,B.IceRoots);

        art("venom_moth",B.DustMoth,toxin,on:K.StatusApplied,response:B.BitterStain,tail:4.36f);
        art("venom_dart",B.TaintedTip,bile,Seat.Opening,K.StatusApplied,B.BitterStain);
        art("venom_mist",B.MiasmaPress,toxin,Seat.Opening,K.Damage,B.SteamOff);
        art("fume_pod",B.DormantPod,toxin,Seat.Opening,K.StatusApplied,B.BitterStain);
        art("venom_pouch",B.SlungVenom,bile,Seat.Opening,K.StatusApplied,B.BitterStain);
        art("leach",B.DrawVenom,toxin,Seat.Aid,K.StatusCleared,B.FreshDew);
        art("venom_brew",B.BitterElixir,bile,Seat.Aid,K.StatusApplied,B.BitterStain);
        art("caustic",B.CausticShroud,toxin,on:K.StatusApplied,response:B.PittedIron);
        art("poison_pool",B.BogEyes,bile,Seat.Soil,K.StatusApplied,B.BitterStain);
        art("miasma_nest",B.HangingPods,toxin,on:K.StatusApplied,response:B.BitterStain);
    }
}
