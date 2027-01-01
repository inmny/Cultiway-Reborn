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
    private static void MemoryScroll(Book write)
    {
        write("reverie",I.WalledDream,P.Arc,[
            new([A.Growth],Flock(L.Wings,L.Arc,B.Enclose,2,2,198)),
            new([],Flock(L.Spiral,L.Ring,B.Wheel,8,2,113,183,1)),
            new([A.GatherForce,A.FlankFlight],stages:[When("nightmare",K.StatusApplied,274)]),
            new([A.Growth],Flock(L.Dome,L.Spiral,B.Wheel,10,2,111,169,1),[When("nightmare",K.StatusApplied,346)])
        ],[new("sleep_sand",1,[A.Widen,A.Wind]),new("night_parade",3,[A.Growth,A.Quick],"nightmare")]);
        write("causes",I.SpinningWheel,P.Flame,[
            new([A.Widen,A.Quick]),new([A.Answer,A.Wind]),
            new([A.GatherForce,A.Answer],stages:[When("debt_net",K.StatusApplied,354)]),
            new([A.Manifest,A.Widen],stages:[When("debt_net",K.StatusApplied,224)])
        ],[new("cause_nail",1,[A.Growth,A.Wind]),new("retribution",3,["sky_fall",A.Quick],"debt_net")]);
        write("rebirth",I.CycleLamp,P.Glass,[
            new(["arc",A.Wind]),new([],Flock(L.Halo,L.Ranks,B.Train,3,1,217,180)),
            new([A.Growth,A.OrbitRelease],stages:[When("six_paths",K.Damage,264)]),
            new([A.Growth],Flock(L.Halo,L.Funnel,B.Converge,6,2,121,187),[When("six_paths",K.Damage,219,2)])
        ],[new("turn_wheel",1,[A.Quick,A.DiveFlight]),new("forget_river",3,[A.Returning,A.Answer],"six_paths")]);
        write("footpath",I.ReturningPeak,P.Rock,[
            new([A.Widen,A.GatherForce]),new([A.Answer,A.Quick]),
            new([A.Widen,A.Wind],stages:[When("leave_mark",K.Damage,412)]),
            new([A.Manifest,A.Answer],stages:[When("leave_mark",K.Damage,237)])
        ],[new("track",1,[A.DeepGatherForce,A.Quick]),new("borrow_ridge",3,["sky_fall",A.GatherForce],"leave_mark")]);
        write("balance",I.GardenGate,P.Bronze,[
            new([A.FlankFlight,A.OrbitRelease]),new([A.Intake],Flock(L.Wings,L.Funnel,B.Train,4,1,116,172)),
            new([A.Growth,A.Wind],stages:[When("survival",K.Damage,343)]),
            new([A.GatherForce],Flock(L.Spiral,L.Funnel,B.Converge,8,2,122,171),[When("survival",K.Damage,281,2)])
        ],[new("prune",1,[A.Crossing,A.Quick]),new("renounce",3,[A.Answer,A.Widen],"survival")]);
    }
}
