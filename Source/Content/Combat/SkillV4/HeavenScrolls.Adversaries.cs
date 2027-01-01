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
    private static void AdversariesScroll(Book write)
    {
        write("hostility",I.RedBattalion,P.Flame,[
            new([A.DiveFlight,A.GatherForce]),new([A.Growth],Flock(L.Ranks,L.Wings,B.Train,6,2,157,200)),
            new([A.Growth,A.DeepGatherForce],stages:[Wound("seven_cuts",260)]),
            new([A.DeepGatherForce],Flock(L.Halo,L.Funnel,B.Converge,7,1,144,111),[When("seven_cuts",K.Damage,122,2)])
        ],[new("forge_edge",1,[A.DeepGatherForce,A.Wind]),new("war_charge",2,[A.Growth,A.Quick],"war_roar",K.Arrived,condition:StageCondition.Displaced)]);
        write("tempter",I.FalseThrone,P.Steel,[
            new([A.Quick,A.Returning]),new([A.Widen,A.Answer]),
            new([A.Returning,A.GatherForce],stages:[When("false_heaven",K.StatusApplied,392)]),
            new([A.Manifest,A.Answer],stages:[When("false_heaven",K.StatusApplied,227)])
        ],[new("move_thought",1,[A.DiveFlight,A.Quick]),new("demon_seed",2,[A.OrbitRelease,A.Growth],"heart_lure",K.StatusApplied)]);
        write("weal",I.HeavenScale,P.Bronze,[
            new(["arc",A.Quick]),new([A.Intake],Flock(L.Ring,L.Arc,B.Wheel,4,2,235,152)),
            new([A.Growth,A.DiveFlight],stages:[When("call_calamity",K.StatusApplied,166)]),
            new([A.Growth],Flock(L.Halo,L.Ring,B.Enclose,12,3,81,174),[When("call_calamity",K.StatusApplied,357)])
        ],[new("take_luck",1,[A.Widen,A.Wind]),new("pass_doom",3,[A.Widen,A.Answer],"call_calamity",K.ResourceDrained)]);
    }
}
