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
    private static void ConstructionsScroll(Book write)
    {
        write("elements",I.ElementStorm,P.Flame,[
            new([A.FlankFlight,A.Quick]), new([],Flock(L.Wings,L.Ranks,B.Train,2,1,194)),
            new([A.Growth],Flock(L.Arc,L.Spiral,B.Independent,3,1,213)),
            new([A.Wind],Flock(L.Ring,L.Wings,B.Wheel,4,2,127,166,1)),
            new([A.Growth],Flock(L.Wings,L.Halo,B.Enclose,4,1,180,161),[When("crosswind",K.Damage,279)]),
            new([A.GatherForce],Flock(L.Ring,L.Spiral,B.Wheel,5,1,164,212),[When("crosswind",K.Damage,253)]),
            new([A.Growth],Flock(L.Arc,L.Ranks,B.Train,7,2,116,181),[When("crosswind",K.Damage,217)]),
            new([A.Wind],Flock(L.Dome,L.Funnel,B.Converge,9,3,123,139,1),[When("crosswind",K.Damage,319)]),
            new([A.Growth],Flock(L.Halo,L.Spiral,B.Wheel,13,2,115,177),[When("crosswind",K.Damage,253)])
        ],[new("glacier_pike",2,[A.Growth,A.GatherForce]),new("basalt_star",5,[A.DeepGatherForce,A.Growth],"crosswind")]);
        write("evocation",I.MagicFlood,P.Arc,[
            new([A.OrbitRelease,A.Quick]),new([],Flock(L.Ranks,L.Funnel,B.Train,2,1,173)),
            new([A.Wind],Flock(L.Arc,L.Wings,B.Independent,3,1,151)),
            new([A.GatherForce],Flock(L.Dome,L.Arc,B.Train,4,1,111,267)),
            new([A.GatherForce],Flock(L.Spiral,L.Ring,B.Wheel,4,2,197,143,1),[When("mana_rapids",K.Damage,196)]),
            new([A.Wind],Flock(L.Ranks,L.Arc,B.Enclose,5,1,150,198),[When("mana_rapids",K.Damage,238)]),
            new([A.GatherForce],Flock(L.Wings,L.Ranks,B.Train,7,1,129,163),[When("mana_rapids",K.Damage,277)]),
            new([A.Growth],Flock(L.Halo,L.Spiral,B.Converge,9,1,101,141),[When("mana_rapids",K.Damage,283)]),
            new([A.GatherForce],Flock(L.Ranks,L.Funnel,B.Train,17,4,90,196),[When("mana_rapids",K.Damage,127)])
        ],[new("vacuum",2,[A.Answer,A.Widen]),new("spark_burst",6,[A.Manifest,A.GatherForce],"mana_rapids",K.Arrived,condition:StageCondition.Displaced)]);
        write("defence",I.FirmamentBastion,P.Bronze,[
            new([A.Growth,A.Quick]),new([],Flock(L.Wings,L.Dome,B.Enclose,2,1,187)),
            new([A.Wind],Flock(L.Arc,L.Halo,B.Independent,3,1,174)),
            new([A.GatherForce],Flock(L.Ring,L.Wings,B.Train,4,2,162)),
            new([A.Growth],Flock(L.Ranks,L.Funnel,B.Converge,4,1,207,171),[When("firmament",K.Damage,315)]),
            new([A.GatherForce],Flock(L.Halo,L.Ring,B.Wheel,5,1,176,218),[When("firmament",K.Damage,245)]),
            new([A.DeepGatherForce],Flock(L.Arc,L.Spiral,B.Enclose,7,2,139,188),[When("firmament",K.Damage,227)]),
            new([A.Growth],Flock(L.Dome,L.Halo,B.Train,9,3,145,166),[When("firmament",K.Damage,364)]),
            new([A.Growth],Flock(L.Wings,L.Dome,B.Enclose,12,3,151,134),[When("firmament",K.Damage,176)])
        ],[new("toll_bell",2,[A.Answer,A.Widen]),new("break_sigil",6,[A.Crossing,A.GatherForce],"firmament")]);
        write("summoning",I.WorldGallery,P.Arc,[
            new([A.DiveFlight,A.Quick]),new([],Flock(L.Wings,L.Funnel,B.Converge,2,1,201)),
            new([A.Wind],Flock(L.Spiral,L.Arc,B.Wheel,3,1,166)),
            new([A.Growth],Flock(L.Ring,L.Ranks,B.Enclose,4,2,190,207)),
            new([A.GatherForce],Flock(L.Dome,L.Wings,B.Train,4,1,206,194),[When("worldgates",K.Damage,623)]),
            new([A.Growth],Flock(L.Arc,L.Halo,B.Wheel,5,1,213,153),[When("worldgates",K.Damage,496)]),
            new([A.Wind],Flock(L.Ranks,L.Ring,B.Converge,7,2,157,121),[When("worldgates",K.Damage,475)]),
            new([A.GatherForce],Flock(L.Halo,L.Dome,B.Enclose,9,3,163,192),[When("worldgates",K.Damage,313)]),
            new([A.Growth],Flock(L.Arc,L.Ring,B.Converge,12,2,155,117),[When("worldgates",K.Damage,257)])
        ],[new("ferry_light",3,[A.Growth,A.GatherForce]),new("hunting_wisp",6,[A.FlankFlight,A.GatherForce],"worldgates")]);
    }
}
