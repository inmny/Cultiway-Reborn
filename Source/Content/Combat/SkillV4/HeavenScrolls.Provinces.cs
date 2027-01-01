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
    private static void ProvincesScroll(Book write)
    {
        write("lots",I.RiverNumbers,P.Bronze,[
            new([],Flock(L.Ranks,L.Arc,B.Train,3,1,157,173)),new([A.Growth],Flock(L.Wings,L.Halo,B.Wheel,6,2,121,141,1)),
            new([A.DeepGatherForce,A.OrbitRelease],stages:[When("proclaim",K.Damage,271)]),
            new([A.GatherForce],Flock(L.Spiral,L.Dome,B.Enclose,9,3,152,198),[When("proclaim",K.Damage,237)])
        ],[new("crack_shell",1,[A.Widen,A.Quick]),new("hexagram",3,[A.Answer,A.GatherForce],"proclaim")]);
        write("compass",I.SleepingRidge,P.Jade,[
            new([A.FlankFlight,A.Growth]),new([],Flock(L.Funnel,L.Arc,B.Enclose,5,1,176,239)),
            new([A.DiveFlight,A.Wind],stages:[When("bind_site",K.Damage,173)]),
            new([A.Growth],Flock(L.Ranks,L.Funnel,B.Converge,9,3,135,197),[When("bind_site",K.Damage,229)])
        ],[new("stem_vein",1,[A.DiveFlight,A.GatherForce]),new("still_hill",3,["sky_fall",A.Growth],"bind_site")]);
        write("sky",I.Planetarium,P.Arc,[
            new(["arc",A.Quick]),new([],Flock(L.Dome,L.Wings,B.Train,6,2,176,153)),
            new([A.DeepOrbitRelease,A.GatherForce],stages:[Landing("wheel_sky",191)]),
            new([A.Wind],Flock(L.Halo,L.Ring,B.Wheel,14,2,97,189,1),[When("wheel_sky",K.Damage,182)])
        ],[new("chart_star",1,[A.Answer,A.Widen]),new("starfall",3,["sky_fall",A.DeepGatherForce],"wheel_sky")]);
        write("market",I.MerchantHall,P.Bronze,[
            new([A.OrbitRelease,A.Quick]),new([],Flock(L.Ranks,L.Funnel,B.Converge,5,1,107,144)),
            new([A.GatherForce,A.Growth],stages:[When("gather_wealth",K.Damage,176)]),
            new([A.Growth],Flock(L.Halo,L.Dome,B.Converge,11,3,102,161),[When("gather_wealth",K.Damage,217,2)])
        ],[new("money_line",1,[A.Answer,A.Widen]),new("weigh_fate",3,[A.GatherForce,A.DiveFlight],"gather_wealth")]);
        write("convoy",I.LongCaravan,P.Rock,[
            new([A.Growth,A.FlankFlight]),new([],Flock(L.Wings,L.Ranks,B.Train,4,2,193,194)),
            new([A.DeepGatherForce,A.Growth],stages:[When("guard_cart",K.Damage,226)]),
            new([A.GatherForce],Flock(L.Funnel,L.Arc,B.Enclose,12,2,113,219),[When("guard_cart",K.Damage,173)])
        ],[new("follow_track",1,[A.Quick,A.OrbitRelease]),new("rear_guard",3,[A.Crossing,A.Wind],"guard_cart")]);
        write("pledge",I.HeavenCovenant,P.Bronze,[
            new([A.Quick,A.Widen]),new([A.Answer,A.Wind]),
            new([A.Answer,A.GatherForce],stages:[When("bond_law",K.Damage,284)]),
            new([A.Manifest,A.DeepGatherForce],stages:[When("bond_law",K.Damage,255)])
        ],[new("pledge_arrow",1,[A.FlankFlight,A.Quick]),new("ink_clamp",3,[A.Answer,A.Widen],"bond_law")]);
    }
}
