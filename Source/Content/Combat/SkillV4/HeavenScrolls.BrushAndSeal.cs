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
    private static void BrushAndSealScroll(Book write)
    {
        write("script",I.StoneCanon,P.Rock,[
            new([A.DiveFlight,A.Growth]),new([],Flock(L.Arc,L.Funnel,B.Train,3,1,157,198)),
            new([A.DeepGatherForce,A.Wind],stages:[When("edict",K.Damage,136)]),
            new([A.Growth],Flock(L.Ranks,L.Arc,B.Converge,8,2,121,166),[When("edict",K.Damage,260,2)])
        ],[new("ink_cut",1,[A.Returning,A.Widen]),new("lock_word",3,[A.Answer,A.GatherForce],"edict",K.StatusApplied)]);
        write("landscape",I.LongScroll,P.Jade,[
            new([A.GatherForce,A.FlankFlight]),new([],Flock(L.Arc,L.Ranks,B.Train,4,1,169,251)),
            new([A.Growth,A.Wind],stages:[When("unroll",K.StatusApplied,179)]),
            new([A.Growth],Flock(L.Wings,L.Arc,B.Enclose,7,3,153,194),[When("unroll",K.StatusApplied,303)])
        ],[new("splash_ink",1,[A.FlankFlight,A.Quick]),new("fill_eyes",3,[A.Answer,A.Widen],"unroll")]);
        write("seal",I.HeavenRegister,P.Bronze,[
            new([A.FlankFlight,A.Growth]),new([],Flock(L.Dome,L.Arc,B.Enclose,7,1,121,126)),
            new([A.GatherForce,A.DeepOrbitRelease],stages:[When("chain_seal",K.Damage,198)]),
            new([A.GatherForce],Flock(L.Halo,L.Dome,B.Converge,12,3,95,164),[When("chain_seal",K.Damage,168,2)])
        ],[new("call_paper",1,[A.Widen,A.Answer]),new("burn_seal",3,[A.Widen,A.Wind],"chain_seal")]);
        write("pulp",I.OrigamiCity,P.Glass,[
            new([A.DiveFlight,A.Quick]),new([],Flock(L.Wings,L.Halo,B.Wheel,5,1,167,153,1)),
            new([A.Growth,A.Wind],stages:[When("paper_sky",K.Damage,292)]),
            new([A.Growth],Flock(L.Spiral,L.Wings,B.Enclose,11,2,107,157),[When("paper_sky",K.Damage,314)])
        ],[new("paper_crane",1,[A.OrbitRelease,A.Quick]),new("close_scroll",3,[A.Widen,A.Wind],"paper_sky")]);
    }
}
