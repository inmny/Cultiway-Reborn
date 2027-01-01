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
    private static void SpiritKindScroll(Book write)
    {
        write("flood",I.SeaLord,P.Jade,[
            new([A.Widen,A.Quick]),new([A.GatherForce,A.Answer]),
            new([A.Answer,A.Wind],stages:[When("drake_descent",K.Damage,177)]),
            new([A.Manifest,A.DeepGatherForce],stages:[Landing("drake_descent",141)])
        ],[new("call_wind",1,[A.Widen,A.Returning]),new("tide_pearl",3,[A.OrbitRelease,A.Growth],"drake_descent")]);
        write("moonfox",I.HeavenFox,P.Arc,[
            new([A.Growth,A.Wind]),new([],Flock(L.Halo,L.Arc,B.Wheel,3,1,144,193,1)),
            new([A.DeepOrbitRelease,A.GatherForce],stages:[When("nine_tails",K.Damage,152)]),
            new([A.Growth],Flock(L.Ring,L.Dome,B.Converge,9,3,139,187),[When("nine_tails",K.Damage,231)])
        ],[new("moon_shard",1,[A.Answer,A.Returning]),new("dream_dust",3,[A.Widen,A.GatherForce],"nine_tails")]);
        write("sunbird",I.ThreeLeggedSun,P.Bronze,[
            new([A.Growth,A.Quick]),new([A.GatherForce],Flock(L.Wings,L.Funnel,B.Train,2,1,149)),
            new([A.OrbitRelease,A.Growth],stages:[When("solar_crow",K.Damage,216)]),
            new([A.Growth],Flock(L.Wings,L.Halo,B.Train,9,3,109,219),[When("solar_crow",K.Damage,176)])
        ],[new("solar_dart",1,[A.FlankFlight,A.Quick]),new("gold_claw",3,[A.Widen,A.Answer],"solar_crow")]);
    }
}
