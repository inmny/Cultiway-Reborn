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
    private static void WildLimbsScroll(Book write)
    {
        write("talon",I.RendingSky,P.Steel,[
            new([A.FlankFlight,A.Quick]),new([],Flock(L.Wings,L.Arc,B.Enclose,4,2,141,204)),
            new([A.GatherForce],Flock(L.Funnel,L.Ranks,B.Train,3,1,224),[When("rend_heavens",K.Damage,212)]),
            new([A.Growth],Flock(L.Dome,L.Funnel,B.Converge,8,2,122,198),[When("rend_heavens",K.Damage,233)])
        ],[new("tear_hide",1,[A.Rake,A.Wind]),new("back_rake",3,[A.Crossing,A.DeepGatherForce],"rend_heavens",K.Arrived,condition:StageCondition.Displaced)]);
        write("fang",I.MountainEater,P.Rock,[
            new([A.Quick,A.GatherForce]),new([A.Crossing,A.Rake]),
            new([A.Answer,A.GatherForce],stages:[When("mountain_maw",K.Damage,197)]),
            new([A.Manifest,A.Wind],stages:[When("mountain_maw",K.Damage,281)])
        ],[new("throat_lock",1,[A.Crossing,A.Quick]),new("jaw_crush",3,[A.Answer,A.GatherForce],"mountain_maw")]);
        write("plume",I.SkyMantle,P.Glass,[
            new([A.OrbitRelease,A.Growth]),new([],Flock(L.Wings,L.Ranks,B.Train,6,2,132,171)),
            new([A.FlankFlight,A.Wind],stages:[When("wing_storm",K.Damage,149)]),
            new([A.Growth],Flock(L.Wings,L.Halo,B.Enclose,12,3,129,222),[When("wing_storm",K.Damage,211)])
        ],[new("cyclone_cut",1,[A.Answer,A.Widen]),new("wing_talon",3,[A.Crossing,A.GatherForce],"wing_storm")]);
        write("hide",I.ScaleKing,P.Jade,[
            new([A.GatherForce,A.Growth]),new([],Flock(L.Halo,L.Funnel,B.Wheel,6,1,134,121,1)),
            new([A.DeepOrbitRelease,A.Wind],stages:[When("dragon_wall",K.Damage,213)]),
            new([A.Growth],Flock(L.Ring,L.Ranks,B.Enclose,9,3,142,161),[When("dragon_wall",K.Damage,192)])
        ],[new("quill",1,[A.Crossing,A.Quick]),new("reverse_scale",3,[A.Rake,A.GatherForce],"dragon_wall")]);
        write("tails",I.TailPeak,P.Arc,[
            new([A.Quick,A.GatherForce]),new([A.Crossing,A.Answer]),
            new([A.Wind,A.Crossing],stages:[Landing("coiling_hill",236)]),
            new([A.Manifest,A.DeepGatherForce],stages:[Landing("coiling_hill",212)])
        ],[new("constrict",1,[A.Answer,A.GatherForce]),new("tail_sting",2,[A.Crossing,A.Wind],"coiling_hill")]);
        write("antler",I.TwinSummits,P.Bronze,[
            new([A.Widen,A.Quick]),new([A.Answer,A.GatherForce]),
            new([A.Answer,A.Wind],stages:[When("sky_horn",K.Damage,249)]),
            new([A.Manifest,A.GatherForce],stages:[When("sky_horn",K.Damage,191)])
        ],[new("horn_hook",1,[A.Crossing,A.Quick]),new("lift_horn",3,[A.GatherForce,A.Answer],"sky_horn")]);
    }
}
