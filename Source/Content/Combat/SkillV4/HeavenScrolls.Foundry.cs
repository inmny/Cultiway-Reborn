using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;
using I = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using L = Cultiway.Core.Skills.Spells.SwarmLayout;
using B = Cultiway.Core.Skills.Spells.SwarmBond;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    private static void FoundryScroll(Book write)
    {
        write("smelt",I.HammerMountain,P.Rock,[
            new([A.Growth,A.Quick]),new([],Flock(L.Funnel,L.Ranks,B.Train,6,2,142,135)),
            new([A.DeepGatherForce,A.Growth],stages:[When("hundred_heat",K.Damage,253)]),
            new([A.GatherForce],Flock(L.Dome,L.Arc,B.Converge,11,2,135,169),[When("hundred_heat",K.Damage,231,2)])
        ],[new("shake_anvil",1,[A.Widen,A.Returning]),new("cast_weapon",3,[A.FlankFlight,A.Wind],"hundred_heat")]);
        write("forge",I.Arsenal,P.Steel,[
            new([A.DiveFlight,A.Growth]),new([],Flock(L.Halo,L.Funnel,B.Train,5,1,167,149)),
            new([A.GatherForce,A.DeepOrbitRelease],stages:[When("treasure_song",K.Damage,193)]),
            new([A.Growth],Flock(L.Ring,L.Wings,B.Wheel,12,3,165,189,1),[When("treasure_song",K.Damage,257,2)])
        ],[new("split_weapon",1,[A.Rake,A.Crossing]),new("chime_relic",3,[A.Answer,A.Wind],"treasure_song",K.StatusApplied)]);
        write("array",I.PolarPavilion,P.Jade,[
            new([A.DeepOrbitRelease,A.Quick]),new([],Flock(L.Ring,L.Ranks,B.Enclose,8,2,190,211)),
            new([A.FlankFlight,A.GatherForce],stages:[When("death_array",K.StatusApplied,204)]),
            new([A.Wind],Flock(L.Halo,L.Dome,B.Converge,12,4,128,213),[When("death_array",K.StatusApplied,151)])
        ],[new("tear_array",1,[A.Widen,A.GatherForce]),new("reverse_array",3,[A.FlankFlight,A.Growth],"trap_array")]);
        write("doll",I.ManyArms,P.Bronze,[
            new([A.OrbitRelease,A.Quick]),new([],Flock(L.Wings,L.Ranks,B.Enclose,8,2,132,198)),
            new([A.Growth,A.DiveFlight],stages:[Landing("combine_dolls",253,pull:true)]),
            new([A.GatherForce],Flock(L.Ranks,L.Wings,B.Converge,8,2,231,173),[When("combine_dolls",K.Damage,131,2)])
        ],[new("share_mind",1,[A.Growth,A.Wind]),new("order_doll",2,[A.Answer,A.Widen],"combine_dolls",K.StatusApplied)]);
        write("loom",I.BrocadeSky,P.Spirit,[
            new([A.FlankFlight,A.Growth]),new([],Flock(L.Ranks,L.Ring,B.Wheel,7,1,134,186,1)),
            new([A.OrbitRelease,A.Wind],stages:[When("weave_net",K.StatusApplied,211)]),
            new([A.Growth],Flock(L.Wings,L.Spiral,B.Enclose,10,2,175,226),[When("weave_net",K.StatusApplied,173)])
        ],[new("flying_shuttle",1,[A.Quick,A.FlankFlight]),new("cut_thread",3,[A.Crossing,A.GatherForce],"weave_net",K.Arrived,condition:StageCondition.Displaced)]);
    }
}
