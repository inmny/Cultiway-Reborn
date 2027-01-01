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
    private static void MysteriesScroll(Book write)
    {
        write("necromancy",I.MarchOfDust,P.Rock,[
            new([A.Growth,A.Wind]),new([],Flock(L.Ring,L.Arc,B.Wheel,2,1,231)),
            new([A.Growth],Flock(L.Wings,L.Spiral,B.Train,3,1,177)),
            new([A.GatherForce],Flock(L.Ranks,L.Ring,B.Enclose,4,2,171)),
            new([A.Wind],Flock(L.Halo,L.Funnel,B.Converge,4,1,189),[When("grave_winter",K.Damage,341)]),
            new([A.Growth],Flock(L.Arc,L.Wings,B.Enclose,5,1,166,211),[When("grave_winter",K.Damage,310)]),
            new([A.GatherForce],Flock(L.Ranks,L.Ranks,B.Train,7,1,123,173),[When("grave_winter",K.Damage,304)]),
            new([A.DeepGatherForce],Flock(L.Dome,L.Arc,B.Wheel,9,3,139,158),[When("grave_winter",K.Damage,277)]),
            new([A.Growth],Flock(L.Dome,L.Ranks,B.Train,13,3,138,241),[When("grave_winter",K.Damage,351)])
        ],[new("rot",3,[A.Manifest,A.Widen]),new("grave_tithe",6,[A.Answer,A.GatherForce],"grave_winter")]);
        write("alteration",I.ThousandSkins,P.Jade,[
            new([A.DiveFlight,A.Growth]),new([],Flock(L.Halo,L.Funnel,B.Converge,2,1,143)),
            new([A.Wind],Flock(L.Wings,L.Spiral,B.Wheel,3,1,131,154)),
            new([A.Growth],Flock(L.Arc,L.Ring,B.Enclose,4,1,163,186,1)),
            new([A.GatherForce],Flock(L.Wings,L.Funnel,B.Train,4,2,217),[When("all_forms",K.Damage,151)]),
            new([A.Wind],Flock(L.Ring,L.Dome,B.Enclose,5,1,187),[When("all_forms",K.Damage,221)]),
            new([A.Growth],Flock(L.Spiral,L.Arc,B.Converge,7,2,131),[When("all_forms",K.Damage,232)]),
            new([A.DeepGatherForce],Flock(L.Dome,L.Wings,B.Train,9,2,108,128),[When("all_forms",K.Damage,187)]),
            new([A.Growth],Flock(L.Halo,L.Spiral,B.Wheel,11,2,146,171,1),[When("all_forms",K.Damage,301)])
        ],[new("shrink",3,[A.Returning,A.Quick]),new("brittle",5,[A.Answer,A.GatherForce],"all_forms",K.StatusApplied)]);
        write("telepathy",I.DreamTempest,P.Arc,[
            new([A.Quick]),new([A.Answer]),new([A.Returning,A.Wind]),new([A.Widen,A.Answer]),
            new([A.GatherForce,A.Returning],stages:[When("mindstorm",K.Damage,247)]),
            new([A.Widen,A.Wind],stages:[When("mindstorm",K.Damage,191)]),
            new([A.Answer,A.Returning],stages:[When("mindstorm",K.Damage,229)]),
            new([A.Manifest,A.GatherForce],stages:[When("mindstorm",K.Damage,317)]),
            new([A.Manifest,A.Answer],stages:[When("mindstorm",K.Damage,202)])
        ],[new("hypnosis",3,[A.Answer,A.Wind]),new("mind_lock",6,[A.GatherForce,A.Widen],"mindstorm",K.StatusApplied)]);
        write("arcana",I.FloatingCity,P.Steel,[
            new([A.OrbitRelease,A.Growth]),new([],Flock(L.Wings,L.Halo,B.Wheel,2,1,201)),
            new([A.Wind],Flock(L.Arc,L.Funnel,B.Train,3,1,191)),
            new([A.Growth],Flock(L.Ranks,L.Dome,B.Enclose,4,1,176)),
            new([A.GatherForce],Flock(L.Halo,L.Arc,B.Train,4,2,169),[When("sky_keep",K.Damage,371)]),
            new([A.Growth],Flock(L.Funnel,L.Ring,B.Wheel,5,1,191),[When("sky_keep",K.Damage,252)]),
            new([A.Wind],Flock(L.Spiral,L.Wings,B.Enclose,7,2,137),[When("sky_keep",K.Damage,327)]),
            new([A.Growth],Flock(L.Ranks,L.Arc,B.Train,9,1,114,163),[When("sky_keep",K.Damage,289)]),
            new([A.DeepGatherForce],Flock(L.Dome,L.Halo,B.Wheel,12,3,130,149),[When("sky_keep",K.Damage,242)])
        ],[new("mana_snare",3,[A.Answer,A.Quick]),new("inhibit",6,[A.DiveFlight,A.Growth],"sky_keep")]);
    }
}
