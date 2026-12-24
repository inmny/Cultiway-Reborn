namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    /// <summary>构造和部位工厂一一对应。只登记结构，不在这里创建施放实例。</summary>
    private static void RegisterParts(FormResourceGeneration registry)
    {
        registry.Define(BalefulWindColumn(), BalefulWindColumnSurface());
        registry.Define(BalefulWindShear(), BalefulWindShearSurface());
        registry.Define(EarthWall(), EarthWallSurface());
        registry.Define(EarthWallStrataRubble(), EarthWallStrataRubbleSurface());
        registry.Define(Fireball(), FireballSurface());
        registry.Define(FoxBreath(), FoxBreathSurface());
        registry.Define(FractureSlab(), FractureSlabSurface());
        registry.Define(Hand(), HandSurface());
        registry.Define(IronShortSword(), IronShortSwordSurface());
        registry.Define(LightningStrike0(), LightningStrike0Surface());
        registry.Define(Limb(), LimbSurface());
        registry.Define(MaterialHandoff(), MaterialHandoffSurface());
        registry.Define(PurificationSurge(), PurificationSurgeSurface());
        registry.Define(RiftBurst(), RiftBurstSurface());
        registry.Define(RitualMirror(), RitualMirrorSurface());
        registry.Define(Shield(), ShieldSurface());
        registry.Define(SolarAegis(), SolarAegisSurface());
        registry.Define(SolarRayLuminous(), SolarRayLuminousSurface());
        registry.Define(SpaceFoldGate(), SpaceFoldGateSurface());
        registry.Define(Spear(), SpearSurface());
        registry.Define(StoneShortSword(), StoneShortSwordSurface());
        registry.Define(Sword(), SwordSurface());
        registry.Define(TerrainLoweredSteps(), TerrainLoweredStepsSurface());
        registry.Define(TerrainRaisedSlab(), TerrainRaisedSlabSurface());
        registry.Define(WarAxe(), WarAxeSurface());
        registry.Define(Warhammer(), WarhammerSurface());
        registry.Define(WindWall(), WindWallSurface());
        registry.Define(YaoTribulationGround(), YaoTribulationGroundSurface());
    }
}
