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
    private static void LegionsScroll(Book write)
    {
        write("vitality",I.FirstGeneral,P.Flame,[
            new([A.Quick,A.Widen]),new([A.Answer,A.GatherForce]),
            new([A.Returning,A.Wind]),new([A.Answer,A.Widen]),
            new([A.Returning,A.GatherForce],stages:[When("war_ancestor",K.Damage,251)]),
            new([A.Wind,A.Answer],stages:[When("war_ancestor",K.Damage,237)]),
            new([A.Widen,A.Returning],stages:[When("war_ancestor",K.Damage,207)]),
            new([A.Manifest,A.GatherForce],stages:[Landing("war_ancestor",286)]),
            new([A.Manifest,A.Answer],stages:[When("war_ancestor",K.Damage,271)])
        ],[new("awe",4,[A.Returning,A.Answer]),new("spark_punch",6,[A.Crossing,A.DeepGatherForce],"war_ancestor")]);
        write("company",I.WarHost,P.Steel,[
            new([A.DiveFlight,A.Quick]),new([],Flock(L.Wings,L.Ranks,B.Train,2,1,147)),
            new([A.Growth],Flock(L.Arc,L.Wings,B.Independent,3,1,169)),
            new([A.Wind],Flock(L.Ring,L.Funnel,B.Enclose,4,2,167,191)),
            new([A.GatherForce],Flock(L.Ranks,L.Arc,B.Converge,4,2,183),[When("legion",K.Damage,337)]),
            new([A.Wind],Flock(L.Dome,L.Ranks,B.Train,5,1,133,237),[When("legion",K.Damage,273)]),
            new([A.Growth],Flock(L.Wings,L.Ranks,B.Enclose,7,2,126,211),[When("legion",K.Damage,233)]),
            new([A.DeepGatherForce],Flock(L.Ring,L.Wings,B.Wheel,9,3,116,190),[When("legion",K.Damage,279)]),
            new([A.Growth],Flock(L.Ranks,L.Wings,B.Train,16,4,172,169),[When("legion",K.Damage,229)])
        ],[new("beat_drum",3,[A.Answer,A.Widen]),new("full_attack",6,[A.GatherForce,A.Answer],"legion")]);
    }
}
