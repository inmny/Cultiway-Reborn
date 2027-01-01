using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using P=Cultiway.Content.Visuals.PixelFx.Pigment;
using B=Cultiway.Content.Visuals.PixelFx.Brushwork;

namespace Cultiway.Content.KnightCombat;

public sealed partial class KnightTechniques
{
    /// <summary>每个原生动作从自己的运动资料取样。同一招的节拍和接法直接继承行笔。</summary>
    private static void ArrangeAccents()
    {
        static void Mark(KnightTechniqueAsset entry,InkPattern motion,Pigment ink,InkPattern contact=null,
            InkPattern blocked=null,InkPattern flight=null) => entry.Accent=new WeaponAccent(motion,ink,contact,blocked,flight);

        Mark(ArmorPiercingThrust,B.NarrowBore,P.Jade,B.PiercingStar,B.RefractedLight);
        Mark(FormationCharge,B.BreakLine,P.Glass,B.SlitPennon);
        Mark(SpearDeflect,B.GuardShaft,P.Glass,blocked:B.RefractedLight);
        Mark(SpearSweep,B.LeverStroke,P.Jade,B.SweptDust);
        Mark(SpearTrip,B.EarthSerpent,P.Rock,B.WeightDrop);
        Mark(SpearWithdraw,B.SwallowFlight,P.Glass);
        Mark(SkyfallStrike,B.HeavenPlunge,P.Steel,B.PiercingStar);
        Mark(SpearBlossom,B.PearBlossoms,P.Glass,B.BudScatter);
        Mark(SpearBreach,B.AcrossLines,P.Jade,B.PiercingStar);
        Mark(SpearGroundbreak,B.RingingStone,P.Rock,B.SweptDust);
        Mark(SpearPursuit,B.CatchingStar,P.Steel,B.LiftingBands);
        Mark(SpearRidingReturn,B.TurnedPike,P.Bronze,B.SlitPennon);
        Mark(SpearSet,B.HaltCharge,P.Steel,B.PiercingStar,B.RefractedLight);
        Mark(SpearWheel,B.WindmillPike,P.Glass,B.SweptDust);

        Mark(ShieldBrace,B.SetShield,P.Bronze,blocked:B.DeflectArc);
        Mark(ShieldButt,B.BucklerRam,P.Bronze,B.FistBlow,B.DeflectArc);
        Mark(ShieldLean,B.BentKnee,P.Glass,B.GroundScud,B.DeflectArc);
        Mark(ShieldCover,B.CoverStep,P.Steel,blocked:B.SplitRing);
        Mark(ShieldRiposte,B.ReturnForce,P.Bronze,B.FistBlow,B.SplitRing);
        Mark(ShieldWithdraw,B.ShieldedExit,P.Steel,blocked:B.DeflectArc);
        Mark(ShieldCast,B.ReleasedDisc,P.Flame,B.DeflectArc);
        Mark(ShieldAdvance,B.StormDoor,P.Bronze,B.WeightDrop,B.DeflectArc);
        Mark(ShieldDrop,B.FallingGate,P.Bronze,B.SweptDust);
        Mark(ShieldSweep,B.Roundhouse,P.Flame,B.FistBlow);
        Mark(CommittedStrike,B.CometSteel,P.Steel,B.PiercingStar);
        Mark(SwordGapThrust,B.NeedleGap,P.Glass,B.PiercingStar);
        Mark(CounterStance,B.Quillons,P.Steel,B.PiercingStar,B.SplitRing);
        Mark(SwordLowCheck,B.KneeCut,P.Steel,B.SweptDust);
        Mark(SwordSideRiposte,B.SidestepThrust,P.Glass,B.PiercingStar);
        Mark(SwordTurnCut,B.RearCut,P.Steel,B.PiercingStar);
        Mark(SwordWithdraw,B.GuardedExit,P.Glass,blocked:B.DeflectArc);
        Mark(LegendaryFlurry,B.RapidCrown,P.Bronze,B.BudScatter);
        Mark(SwordCrosscut,B.DividingLine,P.Steel,B.SlitPennon);
        Mark(SwordDoubleCut,B.BrokenCross,P.Glass,B.SplitRing);

        Mark(AxeChase,B.LongStride,P.Bronze,B.WeightDrop);
        Mark(AxeReturn,B.BackhandArc,P.Flame,B.SlitPennon);
        Mark(AxeCast,B.HurlingWeight,P.Flame,B.PiercingStar);
        Mark(AxeHook,B.HookedBeard,P.Bronze,B.PressureWake);
        Mark(AxeParry,B.HorizontalGrip,P.Steel,blocked:B.DeflectArc);
        Mark(AxeRise,B.RisingChip,P.Flame,B.LiftingBands);
        Mark(AxeWithdraw,B.LowDrag,P.Bronze,B.SweptDust);
        Mark(AxeCleave,B.CleavingForce,P.Flame,B.ShatteredPlate);
        Mark(AxeThreeSteps,B.ThreeBeats,P.Bronze,B.PiercingStar);
        Mark(AxeWhirl,B.Dervish,P.Flame,B.SlitPennon);

        Mark(GuardStance,B.GuardFooting,P.Bronze,blocked:B.DeflectArc);
        Mark(HammerChase,B.MovingAnvil,P.Bronze,B.WeightDrop);
        Mark(HammerShove,B.FlatThump,P.Rock,B.FistBlow);
        Mark(HammerCrush,B.SuspendedWeight,P.Rock,B.ShatteredPlate);
        Mark(HammerIntercept,B.RisingMallet,P.Bronze,B.LiftingBands,B.DeflectArc);
        Mark(HammerSweep,B.DraggingWeight,P.Rock,B.SweptDust);
        Mark(HammerWithdraw,B.FallingHandle,P.Bronze,B.WeightDrop);
        Mark(Repulse,B.RearwardPressure,P.Steel,B.GroundScud);
        Mark(GuardianBulwark,B.BraceGuard,P.Bronze,blocked:B.SplitRing);
        Mark(HammerDive,B.RainOfIron,P.Rock,B.UnsealEarth);
        Mark(HammerDouble,B.AlternateWeight,P.Bronze,B.WeightDrop);
        Mark(HammerQuake,B.ShatteredSoil,P.Rock,B.UnsealEarth);
        Mark(HammerWhirl,B.IronCyclone,P.Bronze,B.FistBlow);

        Mark(BowQuick,B.QuickNock,P.Glass,B.PiercingStar,flight:B.NeedleFlight);
        Mark(BowCharged,B.BentBow,P.Bronze,B.PiercingStar,flight:B.CloudPiercer);
        Mark(BowPursuit,B.StridingBow,P.Glass,B.PiercingStar,flight:B.ChaseArrow);
        Mark(BowRetreat,B.PartingShot,P.Steel,B.PiercingStar,flight:B.FallingBack);
        Mark(BowSide,B.FlankShot,P.Glass,B.PiercingStar,flight:B.CrosswindShot);
        Mark(BowThree,B.ThreeFlights,P.Steel,B.PiercingStar,flight:B.TripletFlight);
        Mark(BowPierce,B.PiercingDraw,P.Bronze,B.PiercingStar,flight:B.ShaftDrill);
        Mark(BowRain,B.ArrowCloud,P.Glass,B.BudScatter,flight:B.RainShaft);
        Mark(BowVault,B.JumpingDraw,P.Steel,B.BudScatter,flight:B.DivingFeather);
        Mark(BowVolley,B.BowFan,P.Glass,B.PiercingStar,flight:B.ScatteredQuills);
    }
}
