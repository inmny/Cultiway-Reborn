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
    private static void FirstScroll(Book write)
    {
        write("sabre",I.SkyCleaver,P.Glass,[
            new([A.Widen,A.Wind]),new([A.Bide]),
            new([A.Returning,A.GatherForce],stages:[When("part_sea",K.Damage,232)]),
            new([A.Manifest,A.DeepGatherForce],stages:[Landing("part_sea",166)])
        ],[new("draw_cut",1,[A.Crossing,A.Quick]),new("sabre_might",2,[A.Returning,A.Widen],"sever_stream")]);
    }
}
