using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Cultiway.AbstractGame.AbstractEngine;
using Cultiway.Const;
using Cultiway.Content;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.Content.Components;
using Cultiway.Content.SpiritVeins;
using Cultiway.Content.SubWorlds;
using Cultiway.Core;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Components;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.Localization;
using Cultiway.Core.Logging;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.Systems;
using Cultiway.Core.Skills.Wanfa;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.Systems.Logic;
using Cultiway.Core.Systems.Render;
using Cultiway.Debug;
using Cultiway.LocaleKeys;
using Cultiway.Utils;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using HarmonyLib;
using NeoModLoader.api;
using NeoModLoader.api.attributes;
using NeoModLoader.General;
using NeoModLoader.services;
using NeoModLoader.utils;
using UnityEngine;
using SystemUtils = Cultiway.Utils.SystemUtils;

namespace Cultiway
{
    public class ModClass : BasicMod<ModClass>, IReloadable
    {
        private Manager _content;
        private Patch.Manager _patch;

        private UI.Manager _ui;
        public static Assembly A { get; private set; }
        public static Core.Libraries.Manager L { get; private set; }
        public ActorExtendManager ActorExtendManager { get; private set; }
        public BookExtendManager BookExtendManager { get; private set; }
        public CityExtendManager CityExtendManager { get; private set; }
        public TileExtendManager TileExtendManager { get; private set; }
        public CustomMapModeManager CustomMapModeManager { get; private set; }
        public WorldboxGame Game { get; private set; }
        public AEngine Engine { get; }
        public SystemRoot GeneralLogicSystems { get; private set; }
        public SystemRoot GeneralRenderSystems { get; private set; }
        public SystemGroup LogicPrepareRecycleSystemGroup { get; private set; }
        public SystemGroup LogicRestoreStatusSystemGroup { get; private set; }
        public SystemGroup LogicEventProcessSystemGroup { get; private set; }
        public SystemRoot TileLogicSystems { get; private set; }
        public SystemRoot TileRenderSystems { get; private set; }
        public EntityStore W { get; private set; }
        public CommandBuffer CommandBuffer { get; private set; }
        public WorldRecord WorldRecord { get; private set; }
        public ModSaveManager Persistence { get; private set; }

        /// <summary>随原版世界保存、按玩法分别升级的数据协调器。</summary>
        public WorldSaveCoordinator WorldSaves { get; private set; }

        public Core.Skills.SkillRuntime SkillServices { get; private set; }
        public WanfaPavilionService Wanfa { get; private set; }
        public BaibaoPavilionService Baibao { get; private set; }
        public Core.GeoLib.Manager Geo { get; private set; }

        /// <summary>当前主世界会话的小世界实例管理器。</summary>
        internal SubWorldManager SubWorldManager { get; private set; }

        private void Start()
        {
            L.PostInit();
        }

        private float time_for_log_perf = 0;
        private float time_for_save_loggers = 0;
        private float time_for_scheduler_diagnostics = 0;
        private readonly CultiwayLogicScheduler logicScheduler = new();
        /// <summary>小世界中的自主差事在原版模拟步之间交接。</summary>
        internal readonly SubWorldSimulation SubWorldStories = new();
        private bool schedulerHookFailureReported;
        private bool autoCreateDeveloperSubWorld;
        private int developerSubWorldWorldId = -1;
        internal CultiwayLogicScheduler LogicScheduler => logicScheduler;

        private void Update()
        {
            if (!Game.IsLoaded()) return;
            if (SmoothLoader.isLoading())
            {
                logicScheduler.Abort();
                return;
            }

            CombatBatchDispatch.Bind(World.world.units.getJobManager().active_batches);
            CultivationAchievementUnlockService.UpdatePresentation();

            if (autoCreateDeveloperSubWorld && developerSubWorldWorldId != MapBox.current_world_seed_id)
            {
                long naturalWorldInstanceId = -1;
                try
                {
                    // 读档已经恢复小世界时，不额外叠加开发模式演示地图。
                    if (SubWorldManager.Count == 0)
                    {
                        long worldIdentity = World.world.map_stats.life_dna;
                        int generationSeed = unchecked((int)(worldIdentity ^ (worldIdentity >> 32)));
                        naturalWorldInstanceId = SubWorldManager.Create(
                            SubWorldTemplates.NaturalWorld.id,
                            new SubWorldAnchor(MapBox.width / 2, MapBox.height / 2),
                            generationSeed);
                        SubWorldManager.Focus(naturalWorldInstanceId);
                    }

                    developerSubWorldWorldId = MapBox.current_world_seed_id;
                }
                catch
                {
                    if (naturalWorldInstanceId > 0) SubWorldManager.Destroy(naturalWorldInstanceId);
                    throw;
                }
            }

            long hostMeasurement = FramePriorityGovernor.StartHostMeasurement();
            try
            {
                if (PerformanceSettings.EnableFramePriorityScheduler &&
                    !FramePriorityGovernor.CriticalHookInstalled)
                {
                    if (!schedulerHookFailureReported)
                    {
                        schedulerHookFailureReported = true;
                        LogError("帧优先调度器未能接管原版模拟入口，已暂停游戏。");
                    }

                    Game.Pause();
                    return;
                }

                SubWorldManager.Update(Time.unscaledDeltaTime, Game.IsPaused());

                var render_update_tick = new UpdateTick(Time.unscaledDeltaTime, Game.GetGameTime());
                using (FrameWorkTrace.Measure("world", "mod.render"))
                {
                    GeneralRenderSystems.Update(render_update_tick);
                    TileRenderSystems.Update(render_update_tick);
                }

                time_for_save_loggers += Time.deltaTime;
                if (time_for_save_loggers > 60)
                {
                    time_for_save_loggers = 0;
                    PersistentLogger.Save();
                }

                bool initializationPending =
                    TileExtendManager.IsWorldInitializationPending ||
                    WorldGeneratedPartitionGeoRegionsEventSystem.BlocksSimulation ||
                    GeoRegionsReadyGenerateSpiritVeinsEventSystem.BlocksSimulation;
                if (!Game.IsPaused())
                {
                    time_for_log_perf += Time.deltaTime;
                    if (time_for_log_perf > 600)
                    {
                        time_for_log_perf = 0;
                        LogPerf();
                    }
                }

                CooperativeSimulationRunner simulationRunner = CooperativeSimulationRunner.Instance;
                bool runnerControlsLogic =
                    PerformanceSettings.EnableFramePriorityScheduler ||
                    simulationRunner.Active ||
                    simulationRunner.ControlledThisFrame ||
                    logicScheduler.Active;
                if (initializationPending)
                {
                    if (!simulationRunner.Active)
                    {
                        var initializationTick = new UpdateTick(0f, SimulationTime.NowFloat);
                        logicScheduler.RunFrame(initializationTick, true);
                    }
                }
                else if (runnerControlsLogic)
                {
                    if (logicScheduler.Active && !simulationRunner.OwnsCultiwayCycle)
                    {
                        logicScheduler.RunFrame(default, false);
                    }
                }
                // 读档后一帧的暂停缓存可能尚未刷新，先确认玩家暂停，避免残留步长推进逻辑。
                else if (!Config.paused && !Game.IsPaused())
                {
                    using var observation = FrameWorkTrace.Measure("world", "mod.logic");
                    float logicDeltaTime = Game.GetLogicDeltaTime();
                    SimulationTime.SynchronizeFromWorld(World.world);
                    UpdateSubWorldStories();
                    var logicUpdateTick = new UpdateTick(logicDeltaTime, SimulationTime.NowFloat);
                    GeneralLogicSystems.Update(logicUpdateTick);
                    TileLogicSystems.Update(logicUpdateTick);
                    Geo.UpdateLogic(logicUpdateTick);
                    Core.Testing.ExperimentSession.Current?.Step();
                }

                if (PerformanceSettings.EnableSchedulerDiagnostics)
                {
                    time_for_scheduler_diagnostics += Time.unscaledDeltaTime;
                    if (time_for_scheduler_diagnostics >= 10f)
                    {
                        time_for_scheduler_diagnostics = 0f;
                        var diagnostics = new StringBuilder();
                        diagnostics.Append("[FramePriority] ")
                            .Append(FramePriorityGovernor.GetDiagnostics())
                            .AppendLine()
                            .Append("  [SimulationWorkerPool] ")
                            .Append(SimulationWorkerPool.Instance.GetDiagnostics())
                            .AppendLine()
                            .Append("  [PathFinder] ")
                            .Append(PathFinder.Instance.GetDiagnostics());
                        SimulationTickBenchmark.AppendReport(diagnostics);
                        LogInfo(diagnostics.ToString());
                    }
                }
            }
            catch (Exception e)
            {
                LogError(SystemUtils.GetFullExceptionMessage(e));
                logicScheduler.Abort();
                FramePriorityGovernor.MarkFault(e);
                Game.Pause();
            }
            finally
            {
                FramePriorityGovernor.EndHostMeasurement(hostMeasurement, "mod.update");
            }
        }

        /// <summary>主世界逻辑步结束后处理已到场的修士与新的小世界事务。</summary>
        internal void UpdateSubWorldStories()
        {
            if (SubWorldManager != null && !Config.paused && !SmoothLoader.isLoading() &&
                !TileExtendManager.IsWorldInitializationPending)
                SubWorldStories.Update(SubWorldManager);
        }

        internal void AbortPerformanceSchedulers()
        {
            logicScheduler.Abort();
        }

        internal void DrainPerformanceSchedulers()
        {
            logicScheduler.DrainToBoundary();
        }

        public void LogPerf(bool force = false)
        {
            if (!SystemUtils.IsUnderDeveloper() && !force) return;
            StringBuilder sb = new();
            sb.Append('\n');
            GeneralLogicSystems.AppendPerfLog(sb);
            sb.Append('\n');
            GeneralRenderSystems.AppendPerfLog(sb);
            sb.Append('\n');
            Geo.AppendPerfLog(sb);
            LogInfo($"{sb}");
        }

        public void SyncCultiLogFromPlayerConfig(bool resetDiskToday = false)
        {
            CultiLog.SetEnabled(IsCultiLogPlayerOptionEnabled(CultiLogPlayerOptions.Enabled));

            CultiLogCategory mask = CultiLogCategory.None;
            CultiLogCategory[] categories = CultiLogPlayerOptions.Categories;
            for (int i = 0; i < categories.Length; i++)
            {
                CultiLogCategory category = categories[i];
                if (IsCultiLogPlayerOptionEnabled(CultiLogPlayerOptions.GetCategoryOptionId(category)))
                {
                    mask |= category;
                }
            }

            CultiLog.SetCategoryMask(mask);

            bool diskEnabled = IsCultiLogPlayerOptionEnabled(CultiLogPlayerOptions.DiskEnabled);
            CultiLog.SetDiskEnabled(diskEnabled, diskEnabled && resetDiskToday);
        }

        public void OnCultiLogEnabledToggled()
        {
            SyncCultiLogFromPlayerConfig();
            ShowCultiLogTip($"玩法日志{(CultiLog.Enabled ? "已启用" : "已禁用")}");
        }

        public void OnCultiLogDiskToggled()
        {
            SyncCultiLogFromPlayerConfig(true);
            if (CultiLog.DiskEnabled)
            {
                string path = CultiLog.GetDiskFilePath();
                CultiLog.General.Info($"日志落盘已重新开始: {path}");
                ShowCultiLogTip($"日志落盘已重新开始: {path}", 5f);
            }
            else
            {
                ShowCultiLogTip("日志落盘已禁用");
            }
        }

        public void CycleCultiLogMinLevel()
        {
            CultiLogLevel level = CultiLog.MinLevel switch
            {
                CultiLogLevel.Trace => CultiLogLevel.Debug,
                CultiLogLevel.Debug => CultiLogLevel.Info,
                CultiLogLevel.Info => CultiLogLevel.Warning,
                CultiLogLevel.Warning => CultiLogLevel.Error,
                _ => CultiLogLevel.Trace
            };
            CultiLog.SetMinLevel(level);
            ShowCultiLogTip($"日志最低等级: {level}");
        }

        public void OnCultiLogCategoryToggled(CultiLogCategory category)
        {
            SyncCultiLogFromPlayerConfig();
            ShowCultiLogTip(
                $"{GetCultiLogCategoryLabel(category)}日志{(CultiLog.IsCategoryEnabled(category) ? "已启用" : "已禁用")}");
        }

        public void ExportCultiLog()
        {
            string path = CultiLog.ExportRecentToJsonl();
            ShowCultiLogTip($"已导出最近日志: {path}", 5f);
        }

        public void ClearCultiLog()
        {
            CultiLog.ClearRecent();
            ShowCultiLogTip("已清空最近日志缓存");
        }

        public void LogCultiLogStats()
        {
            CultiLogStats stats = CultiLog.GetStats();
            ShowCultiLogTip(
                $"日志: {(stats.Enabled ? "开" : "关")} 落盘:{(stats.DiskEnabled ? "开" : "关")} 等级:{stats.MinLevel} 最近:{stats.RecentCount}/{stats.RecentCapacity} 队列:{stats.QueuedCount} 丢弃:{stats.DroppedCount}",
                5f);
        }

        private static void ShowCultiLogTip(string message, float time = 3f)
        {
            WorldTip.showNow(message, false, "top", time);
        }

        private static bool IsCultiLogPlayerOptionEnabled(string optionId)
        {
            return PlayerConfig.dict != null &&
                   PlayerConfig.dict.TryGetValue(optionId, out PlayerOptionData data) &&
                   data.boolVal;
        }

        private static string GetCultiLogCategoryLabel(CultiLogCategory category)
        {
            return category switch
            {
                CultiLogCategory.General => "通用",
                CultiLogCategory.Combat => "战斗",
                CultiLogCategory.Sect => "宗门",
                CultiLogCategory.Cultivation => "修炼",
                CultiLogCategory.Book => "书籍",
                CultiLogCategory.Skill => "技能",
                CultiLogCategory.Pathfinding => "寻路",
                CultiLogCategory.Item => "物品",
                CultiLogCategory.Train => "列车",
                CultiLogCategory.Geo => "地理",
                CultiLogCategory.AI => "AI",
                CultiLogCategory.UI => "UI",
                CultiLogCategory.Perf => "性能",
                CultiLogCategory.AIGC => "AIGC",
                CultiLogCategory.Error => "错误",
                _ => category.ToString()
            };
        }

        public static void LogInfoConcurrent(string message)
        {
            LogService.LogInfoConcurrent("[" + Instance.GetDeclaration().Name + "]: " + message);
        }

        public static void LogWarningConcurrent(string message)
        {
            LogService.LogWarningConcurrent("[" + Instance.GetDeclaration().Name + "]: " + message);
        }

        public static void LogErrorConcurrent(string message)
        {
            LogService.LogErrorConcurrent("[" + Instance.GetDeclaration().Name + "]: " + message);
        }

        [Hotfixable]
        public void Reload()
        {
            Core.Visuals.Forms.FormResources.Reload();
            SubWorldStories.Clear();
            SubWorldManager.Clear();
            developerSubWorldWorldId = -1;
            LoadLocales();
            // 重载服务已在本回调之前重载图片；旧反射调用向双参数方法只传一个参数，会直接报错。
            _content.OnReload();
            ActorExtendManager.AllStatsDirty();

            foreach (var actor in World.world.units)
            {
                if (actor.kingdom == null)
                {
                    LogError($"Actor {actor.data.id} has null kingdom");
                }
                else if (actor.kingdom.asset == null)
                {
                    LogError($"Actor {actor.data.id} has null kingdom({actor.kingdom.id}) asset");
                }
            }

            foreach (var city in World.world.cities.list)
            {
                if (city.units.Any(x => x == null))
                {
                    LogError($"City {city.name} has null units");
                }
            }

            LogPerf();
        }

        public static GameObject NewPrefabPreview(string name, params Type[] types)
        {
            var obj = new GameObject(name, types);
            obj.transform.SetParent(Instance.PrefabLibrary);
            return obj;
        }

        protected override void OnModLoad()
        {
            Harmony.CreateAndPatchAll(typeof(FinalizerPatch));
            Try.Start(() => { _ = LK.Root; });
            A = Assembly.GetExecutingAssembly();
            CultiLog.Initialize(GetDeclaration().FolderPath);
            PrefabLibrary.gameObject.SetActive(false);

            _ui = new UI.Manager();
            _ui.Init();
            SyncCultiLogFromPlayerConfig(true);

            Game = new WorldboxGame();
            FramePriorityGovernor.Initialize();
            Try.Start(() =>
            {
                L = new Core.Libraries.Manager();
                L.Init();
            });
            Game.Init();
            Persistence = new ModSaveManager(new GlobalFileSaveStorage(
                Path.Combine(Application.persistentDataPath, "Cultiway")));
            WorldSaves = new WorldSaveCoordinator();
            Core.Combat.SourcelessDamageLevels.Initialize(Persistence);
            Content.YuanshenOriginBannerStore.Initialize();
            Try.Start(() =>
            {
                W = new EntityStore()
                {
                    JobRunner = new ParallelJobRunner(PerformanceSettings.ForegroundParallelism)
                };
                CommandBuffer = W.GetCommandBuffer();
                CommandBuffer.ReuseBuffer = true;
            });

            WorldRecord = new(W);

            LoadLocales();
            ModifiableLocalizationManager.Initialize(GetDeclaration().FolderPath);

            ActorExtendManager = new ActorExtendManager(W);
            BookExtendManager = new BookExtendManager(W);
            CityExtendManager = new CityExtendManager(W);
            TileExtendManager = new();

            GeneralLogicSystems = new SystemRoot(nameof(GeneralLogicSystems));
            GeneralRenderSystems = new SystemRoot(nameof(GeneralRenderSystems));
            LogicPrepareRecycleSystemGroup = new SystemGroup(nameof(LogicPrepareRecycleSystemGroup));
            LogicRestoreStatusSystemGroup = new SystemGroup(nameof(LogicRestoreStatusSystemGroup));
            LogicEventProcessSystemGroup = new SystemGroup(nameof(LogicEventProcessSystemGroup));

            TileLogicSystems = new SystemRoot(nameof(TileLogicSystems));
            TileRenderSystems = new SystemRoot(nameof(TileRenderSystems));

            GeneralLogicSystems.AddStore(W);
            GeneralRenderSystems.AddStore(W);
            TileLogicSystems.AddStore(TileExtendManager.World);
            TileRenderSystems.AddStore(TileExtendManager.World);

            GeneralLogicSystems.Add(new AnimFrameUpdateSystem(W));

            GeneralLogicSystems.Add(new AliveTimerSystem());
            GeneralLogicSystems.Add(new StatusTickSystem());
            GeneralLogicSystems.Add(new AliveTimerCheckSystem());
            GeneralLogicSystems.Add(new DelayActiveCheckSystem());

            GeneralLogicSystems.Add(LogicRestoreStatusSystemGroup);
            LogicRestoreStatusSystemGroup.Add(new RestoreHealthSystem());
            LogicRestoreStatusSystemGroup.Add(new RestoreQiyunSystem());

            GeneralLogicSystems.Add(LogicEventProcessSystemGroup);
            LogicEventProcessSystemGroup.Add(new ActorNameGeneratedEventSystem());
            LogicEventProcessSystemGroup.Add(new EntityNameGeneratedEventSystem());
            LogicEventProcessSystemGroup.Add(new WorldGeneratedPartitionGeoRegionsEventSystem());
            LogicEventProcessSystemGroup.Add(new GetHitEventSystem());

            GeneralLogicSystems.Add(new WaterConnectivitySystem());
            GeneralLogicSystems.Add(PortalManager.Instance);
            GeneralLogicSystems.Add(Core.ActorAI.MainWorldActorTasks.Instance);

            GeneralRenderSystems.Add(new RenderAnimFrameSystem(W));
            GeneralRenderSystems.Add(new RenderMotionRibbonTrailSystem());

            CustomMapModeManager = new();
            CustomMapModeManager.Initialize();

            SkillServices = new Core.Skills.SkillRuntime(Game);
            Geo = new Core.GeoLib.Manager(Game);
            _patch = new Patch.Manager();
            _content = new Manager();

            _patch.Init();
            SkillServices.Init();
            _content.Init();
#if CHINESENAME
            Core.AIGCLib.ChineseNameIntegration.Register(GetDeclaration().FolderPath);
#endif
            SubWorldManager = new SubWorldManager(W.JobRunner, Content.SubWorlds.SubWorldContent.Populate,
                Content.SubWorlds.SubWorldContent.GiveResource, SubWorldSimulation.Cultivate);
            SimulationTickBenchmark.Initialize();
            Wanfa = new WanfaPavilionService();
            Wanfa.Init();
            Content.UI.Manager.Instance.InitWanfa();
            Baibao = new BaibaoPavilionService();
            Baibao.Init();
            Content.UI.Manager.Instance.InitBaibao(Baibao);
            Content.UI.Manager.Instance.InitUpgradeRain();
            Content.UI.Manager.Instance.InitElementRootRain();
            Content.UI.Manager.Instance.InitYaoAwakeningRain();

            GeneralLogicSystems.Add(new StructuralChangeSystem());
            GeneralLogicSystems.Add(LogicPrepareRecycleSystemGroup);
            //LogicPrepareRecycleSystemGroup.Add(new DisposeActorExtendSystem());
            //LogicPrepareRecycleSystemGroup.Add(new DisposeCityExtendSystem());
            LogicPrepareRecycleSystemGroup.Add(new RecycleAnimRendererSystem());
            LogicPrepareRecycleSystemGroup.Add(new RecycleStatusEffectSystem());
            LogicPrepareRecycleSystemGroup.Add(new RecycleUnknownAssetsSystem());
            GeneralLogicSystems.Add(new RecycleDefaultEntitySystem());
            GeneralLogicSystems.Add(new RemoveDirtyTagSystem());

            if (SystemUtils.IsUnderDeveloper())
            {
                autoCreateDeveloperSubWorld = true;
                Config.isEditor = true;
                DebugConfig.setOption(DebugOption.FastCultures, true);
                DebugConfig.setOption(DebugOption.CityInfiniteResources, true);
                DebugConfig.setOption(DebugOption.CityFastConstruction, true);
                DebugConfig.setOption(DebugOption.CityFastUpgrades, true);
                CombatDamageDebug.EnableForFavoriteUnits();

                GeneralLogicSystems.SetMonitorPerf(true);
                GeneralRenderSystems.SetMonitorPerf(true);
                Geo.SetMonitorPerf(true);
            }

            PerformanceBenchmarkRunner.Install(gameObject);
            PathFinder.Instance.UseGenerator(new PortalAwarePathGenerator(PortalRegistry.Instance,
                PathfindingConfig.Default));
            PathFinder.Instance.Initialize();
            if (Config.game_loaded && !SmoothLoader.isLoading() && World.world?.map_stats != null)
            {
                PerformanceSettings.ApplyParallelBudget(World.world);
                SimulationTime.BindWorld(World.world);
                PathNavigationGridService.BuildForCurrentWorld();
            }
        }

        private void OnApplicationQuit()
        {
            SubWorldManager?.Clear();
            PathFinder.Instance.Shutdown();
            PersistentLogger.Save();
            CultiLog.Shutdown();
            Core.Visuals.Forms.FormResources.Shutdown();
        }

        public override void PostInit()
        {
            base.PostInit();
            _ui.PostInit();
            Content.Compatibility.GodTools.CultiwayRankings.Register();
        }

        private void LoadLocales()
        {
            var folder = GetLocaleFilesDirectory(GetDeclaration());

            if (!Directory.Exists(folder))
                return;

            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            foreach (var locale_file in files)
            {
                try
                {
                    if (locale_file.EndsWith(".json"))
                    {
                        LM.LoadLocale(Path.GetFileNameWithoutExtension(locale_file), locale_file);
                    }
                    else if (locale_file.EndsWith(".csv"))
                    {
                        LM.LoadLocales(locale_file);
                    }
                }
                catch (FormatException e)
                {
                    LogWarning(e.Message);
                }
            }

            LM.ApplyLocale(false);

            Patch.PatchLocalizedTextManager.RestoreAliases();
            LocalizedTextManager.updateTexts();
        }
    }
}
