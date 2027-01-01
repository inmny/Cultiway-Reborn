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
    private static void PactsScroll(Book write)
    {
        write("spectre",I.DarkTribunal,P.Spirit,[
            new([A.DeepOrbitRelease,A.FlankFlight]),new([],Flock(L.Ring,L.Halo,B.Enclose,8,2,125,132)),
            new([A.GatherForce,A.Wind],stages:[When("nether_gate",K.StatusApplied,318)]),
            new([A.GatherForce],Flock(L.Spiral,L.Funnel,B.Train,12,3,83,137),[When("nether_gate",K.StatusApplied,206)])
        ],[new("soul_claw",1,[A.Widen,A.Answer]),new("soul_rope",2,[A.Widen,A.Quick],"soul_lamp",K.StatusApplied)]);
        write("ossuary",I.WhiteCitadel,P.Rock,[
            new(["sky_fall",A.Wind]),new([A.Growth],Flock(L.Ranks,L.Wings,B.Independent,5,1,188,139)),
            new([A.DiveFlight,A.DeepGatherForce],stages:[When("grave_fog",K.Damage,217)]),
            new([A.DeepGatherForce],Flock(L.Wings,L.Funnel,B.Converge,8,4,106,190),[When("grave_fog",K.Damage,222,2)])
        ],[new("corpse_order",1,[A.OrbitRelease,A.GatherForce]),new("grave_hand",2,[A.Crossing,A.Rake],"grave_fog",K.StatusApplied)]);
        write("brood",I.SwarmQueen,P.Jade,[
            new([A.FlankFlight,A.Quick]),new([],Flock(L.Arc,L.Spiral,B.Wheel,6,2,122,128,1)),
            new([A.DeepOrbitRelease,A.Growth],stages:[When("gu_cloud",K.StatusApplied,341)]),
            new([A.Growth],Flock(L.Dome,L.Funnel,B.Enclose,14,3,78,163),[When("gu_cloud",K.StatusApplied,190)])
        ],[new("spirit_gu",1,["low_arc",A.Growth]),new("charm_gu",3,[A.DeepOrbitRelease,A.Wind],"hive_call",K.StatusApplied)]);
    }
}
