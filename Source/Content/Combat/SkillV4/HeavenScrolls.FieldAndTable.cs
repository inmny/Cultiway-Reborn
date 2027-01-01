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
    private static void LivingScroll(Book write)
    {
        write("garden",I.WorldTree,P.Spirit,[
            new([A.GatherForce,A.Growth]),new([],Flock(L.Wings,L.Arc,B.Enclose,4,2,191,213)),
            new([A.OrbitRelease,A.Growth],stages:[When("wake_tree",K.Damage,214)]),
            new([A.Growth],Flock(L.Funnel,L.Ranks,B.Converge,9,3,152,198),[When("wake_tree",K.Damage,269,2)])
        ],[new("bind_vine",1,[A.Answer,A.Widen]),new("pollen_mist",2,[A.OrbitRelease,A.Growth],"wake_tree",K.StatusApplied)]);
        write("beasts",I.BeastTotem,P.Bronze,[
            new([A.Widen,A.Quick]),new([A.Returning,A.Answer]),
            new([A.GatherForce,A.Answer],stages:[When("drive_pack",K.StatusApplied,179)]),
            new([A.Manifest,A.DeepGatherForce],stages:[When("drive_pack",K.StatusApplied,243)])
        ],[new("borrow_strength",1,[A.Widen,A.GatherForce]),new("twin_gaze",3,[A.OrbitRelease,A.Quick],"drive_pack")]);
        write("hive",I.GoldenComb,P.Bronze,[
            new([A.FlankFlight,A.Wind]),new([],Flock(L.Wings,L.Ring,B.Wheel,6,1,123,149,1)),
            new([A.DeepOrbitRelease,A.Growth],stages:[When("gather_hive",K.Damage,163)]),
            new([A.Growth],Flock(L.Spiral,L.Dome,B.Wheel,15,3,92,147,1),[When("gather_hive",K.Damage,219)])
        ],[new("scout",1,["arc",A.Quick]),new("moult",3,[A.Growth,A.DiveFlight],"gather_hive")]);
        write("tea",I.MistPavilion,P.Glass,[
            new([A.Widen,A.Quick]),new([A.Returning,A.GatherForce]),
            new([A.Answer,A.Wind],stages:[Landing("wash_dust",221,pull:true)]),
            new([A.Manifest,A.Returning],stages:[Landing("wash_dust",251,pull:true)])
        ],[new("disperse_haze",1,[A.Widen,A.Answer]),new("snow_brew",2,[A.OrbitRelease,A.Growth],"wash_dust")]);
        write("kitchen",I.KitchenGod,P.Bronze,[
            new([A.Quick,A.Rake]),new([A.Crossing,A.Answer]),
            new([A.Rake,A.GatherForce],stages:[When("hundred_flavours",K.Damage,177)]),
            new([A.Manifest,A.Crossing],stages:[When("hundred_flavours",K.Damage,261)])
        ],[new("cooking_flame",1,[A.FlankFlight,A.Growth]),new("taste_venom",3,[A.DiveFlight,A.GatherForce],"hundred_flavours")]);
        write("wine",I.WineImmortal,P.Flame,[
            new(["arc",A.Growth]),new([],Flock(L.Arc,L.Halo,B.Train,5,1,208,176)),
            new([A.GatherForce,A.DiveFlight],stages:[When("wine_fog",K.Damage,193)]),
            new([A.Growth],Flock(L.Spiral,L.Ring,B.Wheel,10,2,162,157,1),[When("wine_fog",K.Damage,189)])
        ],[new("drunk_fist",1,[A.Crossing,A.GatherForce]),new("light_wine",3,[A.Wind,A.DiveFlight],"wine_fog")]);
    }
}
