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
    private static void AlchemyScroll(Book write)
    {
        write("elixir",I.PillHeaven,P.Bronze,[
            new([A.OrbitRelease,A.Growth]),new([],Flock(L.Spiral,L.Funnel,B.Wheel,3,1,288,213,1)),
            new([A.DeepGatherForce,A.DiveFlight],stages:[When("seal_kiln",K.Damage,194)]),
            new([A.GatherForce],Flock(L.Dome,L.Spiral,B.Converge,9,3,157,171),[When("seal_kiln",K.Damage,237,2)])
        ],[new("lead_herb",1,[A.Answer,A.Widen]),new("burst_pill",3,["sky_fall",A.Wind],"elixir_flame")]);
        write("healer",I.HerbalGuardian,P.Spirit,[
            new([A.FlankFlight,A.Quick]),new([],Flock(L.Ranks,L.Funnel,B.Train,6,2,103,165)),
            new([A.OrbitRelease,A.Wind],stages:[When("rekindle",K.StatusApplied,211)]),
            new([A.GatherForce],Flock(L.Wings,L.Arc,B.Enclose,10,2,138,180),[When("rekindle",K.StatusApplied,182)])
        ],[new("silver_needle",1,["arc",A.OrbitRelease]),new("close_pulse",2,[A.Answer,A.GatherForce],"rekindle",K.ResourceDrained)]);
        write("sap",I.WaterMother,P.Glass,[
            new([A.GatherForce,A.DiveFlight]),new([],Flock(L.Halo,L.Funnel,B.Converge,4,1,184,198)),
            new([A.Growth,A.FlankFlight],stages:[Landing("marrow",158,pull:true)]),
            new([A.Wind],Flock(L.Ring,L.Spiral,B.Wheel,8,2,164,162,1),[When("marrow",K.Damage,276)])
        ],[new("separate_venom",1,[A.Widen,A.Answer]),new("corrode",2,[A.GatherForce,A.Growth],"marrow")]);
    }
}
