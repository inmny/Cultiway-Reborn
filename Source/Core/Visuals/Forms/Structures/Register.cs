namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部尺寸声明握持和接触部位，实例尺寸在编译动作时确定。</summary>
internal static partial class ActionStructures
{
    /// <summary>构造和部位工厂一一对应。只登记结构，不在这里创建施放实例。</summary>
    private static void RegisterParts(FormResourceGeneration registry)
    {

        // RemainingFieldsStructures
        registry.Define(BalefulWindColumn(), BalefulWindColumnSurface());
        registry.Define(BalefulWindMark(), BalefulWindMarkSurface());
        registry.Define(BalefulWindShear(), BalefulWindShearSurface());
        registry.Define(WindVortex(), WindVortexSurface());
        registry.Define(WindVortexDust(), WindVortexDustSurface());
        registry.Define(WindVortexLean(), WindVortexLeanSurface());
        registry.Define(WindVortexOpen(), WindVortexOpenSurface());
        registry.Define(WindVortexSweep(), WindVortexSweepSurface());
        registry.Define(YinField(), YinFieldSurface());
        registry.Define(YinFieldBasin(), YinFieldBasinSurface());
        registry.Define(YinTransferFlow(), YinTransferFlowSurface());
        registry.Define(YinTransferWrap(), YinTransferWrapSurface());

        // SupportStructures
        registry.Define(BattleKnot(), BattleKnotSurface());
        registry.Define(GuardSeal(), GuardSealSurface());
        registry.Define(HasteVanes(), HasteVanesSurface());
        registry.Define(HealingSeed(), HealingSeedSurface());
        registry.Define(LifeTissueJoin(), LifeTissueJoinSurface());
        registry.Define(LifeWoodGraft(), LifeWoodGraftSurface());
        registry.Define(PurificationSurge(), PurificationSurgeSurface());
        registry.Define(PurificationWave(), PurificationWaveSurface());
        registry.Define(RejuvenationBloom(), RejuvenationBloomSurface());
        registry.Define(RejuvenationGround(), RejuvenationGroundSurface());

        // BowingMountainsStructures
        registry.Define(BowingMountainSlab(), BowingMountainSlabSurface());

        // FormsStructures
        registry.Define(Branch(), BranchSurface());
        registry.Define(Hand(), HandSurface());
        registry.Define(Limb(), LimbSurface());

        // ImpactsStructures
        registry.Define(ChaosOrb(), ChaosOrbSurface());
        registry.Define(EarthBurst(), EarthBurstSurface());
        registry.Define(EntropyBurst(), EntropyBurstSurface());
        registry.Define(FallingRock(), FallingRockSurface());
        registry.Define(FallingTimber(), FallingTimberSurface());
        registry.Define(FireBurst(), FireBurstSurface());
        registry.Define(Fireball(), FireballSurface());
        registry.Define(FlameMeteor(), FlameMeteorSurface());
        registry.Define(FlameMeteor0(), FlameMeteor0Surface());
        registry.Define(FlameMeteorImpact(), FlameMeteorImpactSurface());
        registry.Define(FlameMeteorImpactMotion(), FlameMeteorImpactMotionSurface());
        registry.Define(Icefall(), IcefallSurface());
        registry.Define(LightningBurst(), LightningBurstSurface());
        registry.Define(LightningCharge(), LightningChargeSurface());
        registry.Define(LightningContact(), LightningContactSurface());
        registry.Define(LightningStrike(), LightningStrikeSurface());
        registry.Define(LightningStrikeFocused(), LightningStrikeFocusedSurface());
        registry.Define(ThunderOrb(), ThunderOrbSurface());
        registry.Define(ThunderOrb1(), ThunderOrb1Surface());
        registry.Define(ThunderOrb2(), ThunderOrb2Surface());
        registry.Define(ThunderOrb3(), ThunderOrb3Surface());
        registry.Define(ThunderOrbImpact(), ThunderOrbImpactSurface());
        registry.Define(WoodBurst(), WoodBurstSurface());

        // EnergyBoltsStructures
        registry.Define(ChaosOrb0(), ChaosOrb0Surface());
        registry.Define(ChaosOrbImpact(), ChaosOrbImpactSurface());
        registry.Define(SpiritBolt0(), SpiritBolt0Surface());
        registry.Define(YangBolt0(), YangBolt0Surface());
        registry.Define(YinBolt0(), YinBolt0Surface());

        // GroundWavesStructures
        registry.Define(CreepingVine(), CreepingVineSurface());
        registry.Define(CreepingVine0(), CreepingVine0Surface());
        registry.Define(EarthRidge(), EarthRidgeSurface());
        registry.Define(EarthRidge0(), EarthRidge0Surface());
        registry.Define(TidalWave(), TidalWaveSurface());
        registry.Define(TidalWave0(), TidalWave0Surface());

        // EarthStructures
        registry.Define(EarthSpikes(), EarthSpikesSurface());
        registry.Define(EarthWall(), EarthWallSurface());
        registry.Define(EarthWallStrata(), EarthWallStrataSurface());
        registry.Define(EarthWallStrataMotion(), EarthWallStrataMotionSurface());
        registry.Define(EarthWallStrataRubble(), EarthWallStrataRubbleSurface());

        // RayStructures
        registry.Define(EnergyRay(), EnergyRaySurface());
        registry.Define(SolarRay(), SolarRaySurface());
        registry.Define(SolarRayLuminous(), SolarRayLuminousSurface());
        registry.Define(SpiritRay(), SpiritRaySurface());
        registry.Define(SpiritRayLuminous(), SpiritRayLuminousSurface());
        registry.Define(ThunderChannel(), ThunderChannelSurface());

        // EntropyStructures
        registry.Define(EntropyField(), EntropyFieldSurface());
        registry.Define(EntropyGuard(), EntropyGuardSurface());
        registry.Define(EntropyWedge(), EntropyWedgeSurface());

        // FallingRocksStructures
        registry.Define(FallingRock0(), FallingRock0Surface());
        registry.Define(FallingRock1(), FallingRock1Surface());
        registry.Define(FallingRock2(), FallingRock2Surface());
        registry.Define(FallingRockImpact(), FallingRockImpactSurface());

        // WoodProjectilesStructures
        registry.Define(FallingTimber0(), FallingTimber0Surface());
        registry.Define(FallingTimber1(), FallingTimber1Surface());
        registry.Define(FallingTimberImpact(), FallingTimberImpactSurface());
        registry.Define(WoodSpear1(), WoodSpear1Surface());

        // BladesStructures
        registry.Define(FireBlade(), FireBladeSurface());
        registry.Define(FireBladeBright(), FireBladeBrightSurface());
        registry.Define(FireBladeFork(), FireBladeForkSurface());
        registry.Define(FireBladeHook(), FireBladeHookSurface());
        registry.Define(SwordQi(), SwordQiSurface());
        registry.Define(SwordQi1(), SwordQi1Surface());
        registry.Define(WindBlade(), WindBladeSurface());
        registry.Define(WindBlade1(), WindBlade1Surface());
        registry.Define(YinBlade(), YinBladeSurface());
        registry.Define(YinBlade0(), YinBlade0Surface());

        // SharedShapesStructures
        registry.Define(FireSharedSword(), FireSharedSwordSurface());
        registry.Define(GoldSharedSword(), GoldSharedSwordSurface());
        registry.Define(IceSharedShard(), IceSharedShardSurface());
        registry.Define(IceSharedSword(), IceSharedSwordSurface());
        registry.Define(RockSharedShard(), RockSharedShardSurface());

        // ContactWallsStructures
        registry.Define(FireWall(), FireWallSurface());
        registry.Define(SwordCurtain(), SwordCurtainSurface());
        registry.Define(WindWall(), WindWallSurface());

        // FivePhasesStructures
        registry.Define(FivePhaseKiln(), FivePhaseKilnSurface());
        registry.Define(FivePhaseMantle(), FivePhaseMantleSurface());
        registry.Define(FivePhasePress(), FivePhasePressSurface());
        registry.Define(FivePhaseRoots(), FivePhaseRootsSurface());
        registry.Define(MaterialHandoff(), MaterialHandoffSurface());

        // AegisesStructures
        registry.Define(FlameAegis(), FlameAegisSurface());
        registry.Define(FlameAegis1(), FlameAegis1Surface());
        registry.Define(LightningAegis(), LightningAegisSurface());
        registry.Define(LightningAegis1(), LightningAegis1Surface());
        registry.Define(SolarAegis(), SolarAegisSurface());
        registry.Define(SolarScaleRelease(), SolarScaleReleaseSurface());
        registry.Define(SpiritAegis(), SpiritAegisSurface());
        registry.Define(WindAegis(), WindAegisSurface());
        registry.Define(WindAegis1(), WindAegis1Surface());

        // FlyingSwordsStructures
        registry.Define(FlyingSword(), FlyingSwordSurface());
        registry.Define(FlyingSword1(), FlyingSword1Surface());

        // FoldingGroundStructures
        registry.Define(FoldingGroundSlab(), FoldingGroundSlabSurface());

        // FoxBreathStructures
        registry.Define(FoxBreath(), FoxBreathSurface());

        // ChangesStructures
        registry.Define(FractureSlab(), FractureSlabSurface());

        // IceShellStructures
        registry.Define(FrostFlower(), FrostFlowerSurface());
        registry.Define(IceShell(), IceShellSurface());

        // PiercingStructures
        registry.Define(GoldenNeedle(), GoldenNeedleSurface());
        registry.Define(IceLance(), IceLanceSurface());
        registry.Define(LightningSpear(), LightningSpearSurface());
        registry.Define(PoisonNeedle(), PoisonNeedleSurface());
        registry.Define(PoisonNeedle0(), PoisonNeedle0Surface());
        registry.Define(StoneCone(), StoneConeSurface());
        registry.Define(WoodSpear(), WoodSpearSurface());

        // HangingTreeStructures
        registry.Define(HangingGrip(), HangingGripSurface());
        registry.Define(HangingLateralRoot(), HangingLateralRootSurface());
        registry.Define(HangingRoot(), HangingRootSurface());
        registry.Define(HangingTree(), HangingTreeSurface());

        // OrgansStructures
        registry.Define(HornEvilspotter(), HornEvilspotterSurface());
        registry.Define(ShellBlack(), ShellBlackSurface());
        registry.Define(Tails1(), Tails1Surface());
        registry.Define(Tails3(), Tails3Surface());
        registry.Define(Tails6(), Tails6Surface());
        registry.Define(WingFierce(), WingFierceSurface());
        registry.Define(WingFupeng(), WingFupengSurface());

        // HornStructures
        registry.Define(HornThunder(), HornThunderSurface());

        // ProjectilesStructures
        registry.Define(IceShard(), IceShardSurface());
        registry.Define(RockProjectile(), RockProjectileSurface());
        registry.Define(SpiritBolt(), SpiritBoltSurface());
        registry.Define(WindBullet(), WindBulletSurface());
        registry.Define(WindBullet1(), WindBullet1Surface());
        registry.Define(YangBolt(), YangBoltSurface());
        registry.Define(YinBolt(), YinBoltSurface());

        // SolidWallsStructures
        registry.Define(IceWall(), IceWallSurface());
        registry.Define(IceWallClear(), IceWallClearSurface());
        registry.Define(WoodWall(), WoodWallSurface());

        // IcefallStructures
        registry.Define(IcefallImpact(), IcefallImpactSurface());
        registry.Define(IcefallRain(), IcefallRainSurface());

        // HeldStructures
        registry.Define(IronShortSword(), IronShortSwordSurface());
        registry.Define(RitualMirror(), RitualMirrorSurface());
        registry.Define(RitualVessel(), RitualVesselSurface());
        registry.Define(Shield(), ShieldSurface());
        registry.Define(Spear(), SpearSurface());
        registry.Define(StoneShortSword(), StoneShortSwordSurface());
        registry.Define(Sword(), SwordSurface());
        registry.Define(WarAxe(), WarAxeSurface());
        registry.Define(Warhammer(), WarhammerSurface());

        // LightningStrikesStructures
        registry.Define(LightningStrike0(), LightningStrike0Surface());
        registry.Define(LightningStrikeImpact(), LightningStrikeImpactSurface());

        // FieldsStructures
        registry.Define(PoisonMist(), PoisonMistSurface());
        registry.Define(PoisonPit(), PoisonPitSurface());
        registry.Define(PoisonPool(), PoisonPoolSurface());

        // PolarityStructures
        registry.Define(PolarityPacket(), PolarityPacketSurface());
        registry.Define(PolarityReceiver(), PolarityReceiverSurface());
        registry.Define(PolaritySeal(), PolaritySealSurface());
        registry.Define(PolaritySender(), PolaritySenderSurface());

        // RiftStructures
        registry.Define(RiftBurst(), RiftBurstSurface());
        registry.Define(RiftOpening(), RiftOpeningSurface());

        // GrowthStructures
        registry.Define(RootNetwork(), RootNetworkSurface());
        registry.Define(SpiritVine(), SpiritVineSurface());

        // ObservedSignalStructures
        registry.Define(SignalSightTablet(), SignalSightTabletSurface());

        // SkyFurnaceStructures
        registry.Define(SkyFurnace(), SkyFurnaceSurface());
        registry.Define(SkyFurnaceStream(), SkyFurnaceStreamSurface());

        // SoulPactStructures
        registry.Define(SoulPactSeal(), SoulPactSealSurface());

        // SpatialGateStructures
        registry.Define(SpaceFoldGate(), SpaceFoldGateSurface());

        // BodiesStructures
        registry.Define(SpiritArm(), SpiritArmSurface());

        // SwordGraveStructures
        registry.Define(SwordGraveLeft(), SwordGraveLeftSurface());
        registry.Define(SwordGraveRight(), SwordGraveRightSurface());
        registry.Define(SwordGraveSpine(), SwordGraveSpineSurface());

        // TalismanStructures
        registry.Define(TalismanContactSeal(), TalismanContactSealSurface());
        registry.Define(TalismanFoldedLeaf(), TalismanFoldedLeafSurface());

        // TerrainChangesStructures
        registry.Define(TerrainLoweredSteps(), TerrainLoweredStepsSurface());
        registry.Define(TerrainRaisedSlab(), TerrainRaisedSlabSurface());

        // TimeImprintStructures
        registry.Define(TimeFoldImprint(), TimeFoldImprintSurface());

        // TimeWeatheringStampStructures
        registry.Define(TimeWeatheringStamp(), TimeWeatheringStampSurface());

        // WaterProjectilesStructures
        registry.Define(WaterArrow(), WaterArrowSurface());
        registry.Define(WaterBlade(), WaterBladeSurface());
        registry.Define(WaterOrb(), WaterOrbSurface());

        // WaterCurtainStructures
        registry.Define(WaterCurtain(), WaterCurtainSurface());

        // FlowStructures
        registry.Define(WaterFlow(), WaterFlowSurface());

        // WaveStructures
        registry.Define(WaterWave(), WaterWaveSurface());

        // WhaleStructures
        registry.Define(WaterWhale(), WaterWhaleSurface());
        registry.Define(WaterWhaleSpill(), WaterWhaleSpillSurface());

        // YaoTribulationGroundStructures
        registry.Define(YaoTribulationGround(), YaoTribulationGroundSurface());
    }
}
