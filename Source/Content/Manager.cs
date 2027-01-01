using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.ActorComponents;
using Cultiway.Content.ActiveAbilities;
using Cultiway.Content.AIGC;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Sects;
using Cultiway.Content.SpiritVeins;
using Cultiway.Content.Systems.Logic;
using Cultiway.Content.Systems.Render;
using Cultiway.Content.Visuals.Status;
using Cultiway.Content.Territories;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;

namespace Cultiway.Content;

internal class Manager
{
    private List<ICanInit> libraries = new();
    internal static PathFinder FlyerPathFinder { get; } = new();

    public void Init()
    {
        Libraries.Manager.Init();
        SpiritVeinSettings.Load();
        Names.EasternHumanNameLibrary.Load();
        FlyerPathFinder.UseGenerator(new PassthroughPathGenerator());

        var ns = GetType().Namespace;
        var library_ts = ModClass.A.GetTypes()
            .Where(t => t.Namespace != null && t.Namespace.StartsWith(ns) &&
                        t.GetInterfaces().Contains(typeof(ICanInit))).ToList();
        library_ts = DependencyAttribute.SortManagerTypes(library_ts);
        foreach (var t in library_ts)
        {
            var library = Activator.CreateInstance(t) as ICanInit;

            if (library == null) 
            {
                ModClass.LogError($"({nameof(Content)}) failed to create instance of {t}");
                continue;
            }
            libraries.Add(library);
        }
        foreach (var library in libraries)
        {
            try
            {
                library.Init();
                ModClass.LogInfo($"({nameof(Content)}) initializes {library.GetType().Name}");
            }
            catch (Exception e)
            {
                ModClass.LogError($"({nameof(Content)}) failed to initialize {library.GetType().Name}\n{e.Message}\n{e.StackTrace}");
            }
        }

        EasternHumanBuildingSkinSprites.Load();
        ColonyService.Init();

        // Content 的语义扩展已经全部注册，此时统一解析别名、父级和蕴含关系。
        ModClass.L.SemanticLibrary.LinkAndValidate();
        Persistence.WorldSaveContent.Initialize();
        ExternalPotions.PotionWorld.Initialize();
        CombatWorldService.Initialize();
        Combat.BattleSpellScale.Initialize();
        Core.SubWorlds.SubWorldManager.PersonalClockShifted += Artifacts.ArtifactProjection.ShiftCooldowns;
        CultibookRequestService.Initialize();
        BalefulWindTribulationSkillService.Initialize();
        YuanshenTravelService.Initialize();
        YuanshenLifecycleService.Initialize();
        YuanshenNodeCastingService.Initialize();
        YuanshenAnchorNetworkService.Initialize();
        YuanshenNodeLockService.Initialize();
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(TerritoryService.Clear);

        Autonomy.PersonalPlans.Main.Attach();
        Knowledge.Inquiry.Attach();
        new Patch.Manager().Init();
        Autonomy.PopulationRegister.BindStatistics();
        ModClass.I.GeneralLogicSystems.Add(new TravelFlightSystem());
        ModClass.I.WorldSaves.WorldRestored += TravelFlightSystem.Restore;
        Core.SubWorlds.SubWorldManager.PersonalCalendarShifted += Crafting.TableArt.Shift;
        Core.SubWorlds.SubWorldManager.Arrived += TravelFlightSystem.Arrived;
        // 先提交本拍的朝向、承托帧和高度，再安放各个座位。
        ModClass.I.GeneralLogicSystems.Add(new RidingSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactVehiclePassengerSystem());
        var domains = new Domains();
        Core.Combat.Tactical.CombatWorldService.Coordinating = Concord.Occupied;
        ModClass.I.GeneralLogicSystems.Add(domains);
        ActorExtend.RegisterActionOnBeAttacked(domains.Request);
        ActorExtend.RegisterActionOnBeAttacked(Concord.Offer);
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(domains.Clear);
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(RidingSystem.Clear);
        ActorExtend.RegisterActionBeforeBeAttacked(RidingSystem.Charge);
        ActorExtend.RegisterActionBeforeBeAttacked(Vigor.Contact);
        ModClass.I.LogicRestoreStatusSystemGroup.Add(new SpiritVeinMonthlySystem());
        ModClass.I.LogicRestoreStatusSystemGroup.Add(new RestoreWakanSystem());
        ModClass.I.LogicRestoreStatusSystemGroup.Add(new RestoreMagicResourceSystem());
        ModClass.I.LogicRestoreStatusSystemGroup.Add(new KnightAcquisitionSystem());
        ModClass.I.GeneralLogicSystems.Add(new WakanSpreadSystem());
        ModClass.I.GeneralLogicSystems.Add(new WorldWakanDisplaySystem());
        ModClass.I.GeneralLogicSystems.Add(new Exploration.SightSystem());
        ModClass.I.GeneralLogicSystems.Add(new OfficialRoadSystem());
        ModClass.I.GeneralLogicSystems.Add(new CitySurfaceSystem());
        ModClass.I.GeneralLogicSystems.Add(new CityStreetSystem());
        ModClass.I.GeneralLogicSystems.Add(new TrainTrackRepairSystem());
        ModClass.I.GeneralLogicSystems.Add(new TrainTransportSystem());
        var wagons = new WagonTransportSystem();
        ModClass.I.GeneralLogicSystems.Add(wagons);
        ModClass.I.WorldSaves.WorldRestored += wagons.LoadRoutes;
        ModClass.I.GeneralLogicSystems.Add(new TeleportArraySystem());
        ActorExtend.RegisterActionOnFinalDamage(Core.Combat.FinalDamageStage.Shield, Crafting.InscribedDevices.Absorb);
        Cultiway.Patch.PatchLightning.RegisterActionBeforeSkyLightningDamage(Crafting.MineralDeposits.Charge);
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(Crafting.MineralDeposits.Mined.Clear);
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(UI.CreationInspection.ClearIcons);
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(Artifacts.ArtifactAppearanceRenderer.ClearCache);
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(Crafting.InscribedDevices.Clear);
        ActorExtend.RegisterCachedStatsBuilder(Crafting.InscribedDevices.GuardPost);
        InventoryLifecycle.RegisterBeforeItemExtracted((_, item) =>
        {
            if (Crafting.InscribedDevices.Moving(item)) return;
            Crafting.InscribedDevices.Recall(item);
            Crafting.InscribedDevices.Unlink(item);
        });
        InventoryLifecycle.RegisterBeforeItemAdded((inventory, item) =>
        {
            if (Crafting.InscribedDevices.Moving(item)) return;
            if (item.HasComponent<Crafting.DeviceAttachment>() || item.HasComponent<Crafting.InscribedDevice>())
                Crafting.InscribedDevices.Unlink(item);
            if (item.TryGetComponent(out Crafting.InscribedDevice device) && device.Owner != 0 &&
                (inventory is not ActorExtend owner || owner.Base.id != device.Owner)) Crafting.InscribedDevices.Recall(item);
        });
        ModClass.I.GeneralLogicSystems.Add(new Crafting.ElixirCourseSystem());
        ModClass.I.GeneralLogicSystems.Add(new InscribedDeviceSystem());
        ModClass.I.GeneralLogicSystems.Add(new DeviceCarrierSystem());
        ModClass.I.GeneralLogicSystems.Add(new CraftInterruptionSystem(ModClass.I.W));
        ModClass.I.GeneralLogicSystems.Add(new CityDistributeItemsSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenSoulCarrierSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenNodeMovementSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenNodeTaskSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenMindRecoverySystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenBodyRecoverySystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenAnchorValidationSystem());
        ModClass.I.GeneralLogicSystems.Add(new PotionWorkSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenAdvancedNodeSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenAnchorTransitSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenAvatarPreparationSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanshenDecisionSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactEquipmentSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactAbilityLifecycleSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactSectInstallationSystem());
        ArtifactSummonService.Init();
        ArtifactSpiritService.Init();
        ModClass.I.GeneralLogicSystems.Add(new ArtifactSummonSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactSpiritSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactSpiritAvatarCleanupSystem());
        ModClass.I.GeneralLogicSystems.Add(new ArtifactManifestationCleanupSystem());
        ModClass.I.GeneralLogicSystems.Add(new TimedCultivationSystem());
        ModClass.I.GeneralLogicSystems.Add(new BalefulWindTribulationSystem());
        ModClass.I.GeneralLogicSystems.Add(new YuanyingSoulLifetimeSystem());
        ModClass.I.GeneralLogicSystems.Add(new SectConstructionSystem());
        ActorExtend.RegisterActionOnDeath(YaoBeasts.SpiritBond.OnDeath);
        ActorExtend.RegisterActionOnDeath(Crafting.InscribedDevices.ReleaseOnDeath);
        ActorExtend.RegisterActionOnDeath(SectTreasureService.ReturnBorrowedOnDeath);
        ArtifactAbilityRuntimeBridge.Init();
        CoreFormationSkillBridge.Init();
        ActiveAbilityService.Register(new CoreFormationActiveAbilityProvider());
        var palmStrike = new Combat.PalmStrikeCombat();
        ActiveAbilityService.Register(palmStrike);
        Skills.ActionSimulation.Initialize();
        Skills.WorldMaterialService.Initialize();
        ActiveAbilityService.Register(new YuanshenTravelActiveAbilityProvider());
        ActiveAbilityService.Register(new YuanshenSoulActiveAbilityProvider());
        ActiveAbilityService.Register(new YuanshenThoughtActiveAbilityProvider());
        ActiveAbilityService.Register(new YuanshenBodyRecoveryActiveAbilityProvider());
        ActiveAbilityService.Register(new YuanshenAdvancedActiveAbilityProvider());
        ModClass.I.GeneralLogicSystems.Add(new CoreFormationEffectSystem());
        ModClass.I.GeneralLogicSystems.Add(new KnightTechniqueStatusSystem());
        ModClass.I.GeneralRenderSystems.Add(new BreakthroughVisualSystem());
        ModClass.I.GeneralRenderSystems.Add(new CloudRenderSystem());
        ModClass.I.GeneralRenderSystems.Add(new VigorArt());
        ModClass.I.GeneralRenderSystems.Add(new ResultArt());
        ModClass.I.GeneralRenderSystems.Add(new RealmDisplayRenderSystem());
        ModClass.I.GeneralRenderSystems.Add(new CultivationPulseRenderSystem());
        ModClass.I.GeneralRenderSystems.Add(new SpiritVeinWorldSignSystem());
        ModClass.I.GeneralRenderSystems.Add(new ArtifactManifestationSystem());
        ModClass.I.GeneralRenderSystems.Add(new ArtifactSectManifestationSystem());
        ModClass.I.GeneralRenderSystems.Add(new ArtifactWorldRenderSystem());
        ModClass.I.GeneralRenderSystems.Add(new PotionDropRenderSystem());
        ModClass.I.GeneralRenderSystems.Add(new ArtifactAbilityVisualSystem());
        ModClass.I.GeneralRenderSystems.Add(new RenderStatusAnimationSystem());
        ModClass.I.GeneralRenderSystems.Add(new Combat.CombatSpatialVisualSystem(ModClass.I.W));
        ModClass.I.LogicEventProcessSystemGroup.Add(new GeoRegionsReadyGenerateSpiritVeinsEventSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new StableTerrainChangesSpiritVeinEventSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new CultibookGeneratedEventSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new CultibookImprovedEventSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new MagicSpellCastCompletedEventSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new CultivationDamageResolvedEventSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new Combat.CombatIgnitionSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new Combat.CombatGroundHazardSystem());
        ModClass.I.LogicEventProcessSystemGroup.Add(new Combat.CombatGroundPullSystem());
        ModClass.I.WorldSaves.WorldCleared += Combat.CombatGroundHazards.Clear;
        ModClass.I.WorldSaves.WorldCleared += Combat.SkillV4.WetSurface.Clear;
        Combat.CombatScorches.Initialize();
        Combat.SkillV4.WorldInfluence.Initialize();
        ModClass.I.GeneralLogicSystems.Add(new Combat.SkillV4.SurfaceSystem());
        
        CultivateMethodTriggers.Init();
        PracticeShares.RegisterRescues();
        ActorExtend.RegisterActionOnFinalDamage(Core.Combat.FinalDamageStage.Shield, OpportunityWorld.WrittenGuard);
        ActorExtend.DamageSettled += PracticeResponse.Interrupt;
        ActorExtend.RegisterActionOnFinalDamage(Core.Combat.FinalDamageStage.Shield, WayInsight.Guard);
        ActorExtend.RegisterActionOnFinalDamage(Core.Combat.FinalDamageStage.Shield, Crafting.CraftTradition.Intercept);
        OracleArt.Attach();
        Cultiway.Core.SubWorlds.SubWorldManager.PersonalCalendarShifted += Crafting.TradePractice.Leave;
        ActorExtend.RegisterActionOnFinalDamage(Cultiway.Core.Combat.FinalDamageStage.Transfer, PracticeResponse.Transfer);
        Core.SubWorlds.SubWorldManager.PersonalCalendarShifted += PracticeShares.Shift;
        Core.SubWorlds.SubWorldManager.PersonalCalendarShifted += Ways.Shift;
        SkavenEvolution.Init();
        ChaosWarbandService.Init();
        VillageMilitary.VillageMilitaryService.Init();
        KnightCombatTriggers.Init();
        KnightBloodline.Init();
        Core.Progression.ProgressionLifecycle.RegisterCommitted(Extensions.MasterApprenticeTools.Graduation);
        Core.SubWorlds.SubWorldManager.Arrived += MagicWebManager.Arrived;
        Core.SubWorlds.SubWorldManager.Arrived += RidingParty.Arrived;
        Core.SubWorlds.SubWorldManager.Arrived += Lineage.Depart;
        Core.SubWorlds.SubWorldManager.VisitorDeparted += LocalRides.Leave;
        Core.SubWorlds.Runtime.SubWorldRuntime.StepCompleted += LocalRides.Step;
        ModClass.I.WorldSaves.WorldRestored += RidingParty.Restore;
        Core.SubWorlds.SubWorldManager.PersonalClockShifted += RidingPractice.Shift;
        Core.SubWorlds.SubWorldManager.PersonalClockShifted += Domains.Shift;
        KnightForge.Init();
        YuanyingPossessionService.Init();
        Train.Init();
    }

    public void OnReload()
    {
        Visuals.BookArt.Clear();
        foreach (var l in libraries)
        {
            if (l is not ICanReload lr)
                continue;
            lr.OnReload();
        }
        EasternHumanBuildingSkinSprites.Load();
    }
}
