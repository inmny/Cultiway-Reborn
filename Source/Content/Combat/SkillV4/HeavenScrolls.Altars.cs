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
    private static void AltarsScroll(Book write)
    {
        write("vow",I.GoldenImage,P.Bronze,[
            new([A.OrbitRelease,A.Quick]),new([],Flock(L.Halo,L.Dome,B.Converge,8,2,116,191)),
            new([A.DeepGatherForce,A.Wind],stages:[When("vajra_palm",K.StatusApplied,178)]),
            new([A.DeepGatherForce],Flock(L.Ring,L.Halo,B.Converge,8,2,105,176),[When("vajra_palm",K.StatusApplied,266)])
        ],[new("sutra",1,[A.Answer,A.Returning]),new("exorcise_demon",2,[A.Widen,A.GatherForce],"vajra_palm")]);
        write("altar",I.ManyWindows,P.Flame,[
            new([A.FlankFlight,A.OrbitRelease]),new([],Flock(L.Ranks,L.Halo,B.Enclose,10,2,91,174)),
            new([A.Growth,A.Wind],stages:[When("holy_precinct",K.Damage,316)]),
            new([A.Growth],Flock(L.Halo,L.Dome,B.Converge,11,3,78,176),[When("holy_precinct",K.Damage,160,2)])
        ],[new("ward_house",1,[A.GatherForce,A.Quick]),new("temple_gate",2,[A.Widen,A.Answer],"holy_precinct")]);
        write("mandate",I.ImperialSeal,P.Bronze,[
            new([A.DeepOrbitRelease,A.GatherForce]),new([A.Growth],Flock(L.Ranks,L.Arc,B.Train,9,3,118,171)),
            new([A.DeepGatherForce,A.DiveFlight],stages:[When("land_seal",K.Damage,165)]),
            new([A.DeepGatherForce],Flock(L.Ranks,L.Funnel,B.Converge,9,3,117,194),[When("land_seal",K.Damage,215,2)])
        ],[new("conscript",1,[A.Widen,A.Quick]),new("return_flag",2,[A.GatherForce,A.Wind],"border_flag",K.Pulled,condition:StageCondition.Displaced)]);
        write("astral",I.SevenMansions,P.Arc,[
            new([A.FlankFlight,A.Growth]),new([],Flock(L.Spiral,L.Arc,B.Train,7,1,137,101)),
            new([A.DiveFlight,A.DeepGatherForce],stages:[When("meteor_shower",K.Damage,341)]),
            new([A.Growth],Flock(L.Dome,L.Spiral,B.Wheel,12,3,105,157,1),[When("meteor_shower",K.Damage,270)])
        ],[new("fire_star",1,[A.Growth,A.Wind]),new("shooting_star",3,[A.DiveFlight,A.Growth],"orbit_well")]);
    }
}
