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
    private static void SenseScroll(Book write)
    {
        write("mind",I.ThousandHands,P.Arc,[
            new([A.FlankFlight,A.Quick]),new([A.Growth],Flock(L.Halo,L.Wings,B.Enclose,5,2,134)),
            new([A.GatherForce,A.Wind],stages:[When("open_eyes",K.StatusApplied,304)]),
            new([A.GatherForce],Flock(L.Dome,L.Halo,B.Wheel,10,2,92,115,1),[When("open_eyes",K.StatusApplied,154)])
        ],[new("thread_pull",1,[A.Answer,A.Widen]),new("sense_duel",2,[A.Quick,A.Widen],"soul_bell",K.StatusApplied)]);
        write("mirage",I.DreamPavilion,P.Spirit,[
            new(["arc",A.OrbitRelease]),new([],Flock(L.Wings,L.Ring,B.Wheel,8,2,124,159,1)),
            new([A.DeepOrbitRelease,A.Growth],stages:[When("mirror_lake",K.StatusApplied,151)]),
            new([A.Growth],Flock(L.Spiral,L.Dome,B.Enclose,12,3,87,125),[When("mirror_lake",K.StatusApplied,276)])
        ],[new("snow_blind",1,[A.Quick,A.OrbitRelease]),
            new("fog_steps",3,[A.GatherForce,A.Wind],"five_haze",K.StatusApplied)]);
    }
}
