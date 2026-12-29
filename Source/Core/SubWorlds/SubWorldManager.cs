using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.UI.SubWorlds;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SubWorlds;

/// <summary>
/// 作为当前主世界会话中全部小世界 Runtime 的唯一所有者和外部边界。
/// </summary>
internal sealed partial class SubWorldManager
{
    /// <summary>第一阶段测试小世界的模板 ID。</summary>
    internal const string TestSubWorldTemplateId = SubWorldTemplateLibrary.TestSubWorldId;
    private const string TickPhase = "cultiway.subworld.tick";

    private readonly Dictionary<long, SubWorldRuntime> runtimes = new();
    private readonly Dictionary<long, SubWorldWorldView> worldViews = new();
    private readonly ParallelJobRunner jobRunner;
    private readonly SubWorldSpatialLayout spatialLayout = new();
    private readonly SubWorldViewVisibilitySystem visibilitySystem = new();
    private readonly SubWorldCameraNavigator cameraNavigator = new();
    private readonly SubWorldNavigationSection navigationSection;
    private readonly SubWorldWorldInputRouter inputRouter;
    /// <summary>生成器放完地图对象后，由玩法内容布置资源和动物。</summary>
    private readonly Action<SubWorldRuntime, SubWorldGeneratedScene> populatePurpose;
    /// <summary>向访客的原版人物背包发放本次采集的材料。</summary>
    private readonly Func<Actor, SubWorldResourceState, bool> giveResource;
    /// <summary>使用已存在的修炼结算服务，返回实际吸收量。</summary>
    private readonly Func<Actor, float, float> cultivate;
    private long nextInstanceId;
    private bool acceptingOperations = true;

    /// <summary>
    /// 使用项目共享的 ECS 并行执行器创建 Manager。
    /// </summary>
    /// <param name="jobRunner">项目共享的 ECS 并行任务执行器。</param>
    internal SubWorldManager(ParallelJobRunner jobRunner, Action<SubWorldRuntime, SubWorldGeneratedScene> populatePurpose = null,
        Func<Actor, SubWorldResourceState, bool> giveResource = null, Func<Actor, float, float> cultivate = null)
    {
        this.jobRunner = jobRunner ?? throw new ArgumentNullException(nameof(jobRunner));
        this.populatePurpose = populatePurpose;
        this.giveResource = giveResource;
        this.cultivate = cultivate;
        navigationSection = new SubWorldNavigationSection(this);
        navigationSection.Build();
        inputRouter = new SubWorldWorldInputRouter(this, spatialLayout, worldViews);
    }

    /// <summary>当前会话内存活的小世界实例数量。</summary>
    internal int Count => runtimes.Count;

    /// <summary>当前可供玩法更新的小世界。</summary>
    internal IEnumerable<SubWorldRuntime> Worlds => runtimes.Values;

    /// <summary>按宗门找到仍在存续的洞天。</summary>
    internal SubWorldRuntime GetSectDomain(long sectId)
    {
        foreach (var runtime in runtimes.Values)
            if (runtime.Settlement != null && runtime.SectId == sectId) return runtime;
        return null;
    }

    /// <summary>小世界神力栏和地图编辑共用的鼠标工具。</summary>
    internal SubWorldWorldInputRouter Tools => inputRouter;

    /// <summary>WORLD 神力分区当前选中的小世界；为空表示主世界。</summary>
    internal long? FocusedInstanceId => cameraNavigator.FocusedInstanceId;

    /// <summary>
    /// 解析模板及其资产引用，生成并启动一个新的小世界实例。
    /// </summary>
    /// <param name="templateId">小世界模板 Asset ID。</param>
    /// <param name="anchor">实例在主世界中的入口锚点。</param>
    /// <param name="seed">场景生成与视觉变体使用的创建种子。</param>
    /// <param name="parameters">可选的创建参数。</param>
    /// <returns>当前主世界会话内唯一的实例 ID。</returns>
    internal long Create(
        string templateId,
        SubWorldAnchor anchor,
        int seed,
        SubWorldCreationParameters parameters = null,
        SubWorldPurpose purpose = SubWorldPurpose.Sandbox,
        long sectId = 0, bool automatic = false)
    {
        EnsureAcceptingOperations();
        SubWorldTemplateAsset template = ModClass.L.SubWorldTemplateLibrary.GetRequired(templateId);
        if (!template.AllowsPurpose(purpose) || purpose is (SubWorldPurpose.Station or SubWorldPurpose.SectDomain) &&
            WorldboxGame.I.Sects.get(sectId) == null)
            throw new InvalidOperationException("小世界用途、场景或所属宗门无效");
        SubWorldGeneratorAsset generator = ModClass.L.SubWorldGeneratorLibrary.GetRequired(template.generator_id);
        SubWorldClockProfileAsset clockProfile = ModClass.L.SubWorldClockProfileLibrary.GetRequired(
            template.clock_profile_id);
        SubWorldVisualProfileAsset visualProfile = ModClass.L.SubWorldVisualProfileLibrary.GetRequired(
            template.visual_profile_id);
        SubWorldCreationParameters creationParameters = parameters ?? SubWorldCreationParameters.Empty;
        int requestedWidth = creationParameters.Width > 0 ? creationParameters.Width : template.width;
        int requestedHeight = creationParameters.Height > 0 ? creationParameters.Height : template.height;
        ValidateCreationSize(template, creationParameters, requestedWidth, requestedHeight);
        SubWorldGeneratedScene scene = generator.Generate(
            template,
            seed,
            anchor,
            creationParameters);
        if (scene.MapData.Width != requestedWidth || scene.MapData.Height != requestedHeight)
        {
            throw new InvalidOperationException(
                $"SubWorld Generator 返回尺寸与请求不一致: template={template.id}, " +
                $"requested={requestedWidth}x{requestedHeight}, " +
                $"actual={scene.MapData.Width}x{scene.MapData.Height}");
        }
        long instanceId = ++nextInstanceId;
        SubWorldRuntime runtime = null;
        SubWorldWorldView worldView = null;
        bool slotAllocated = false;
        bool registered = false;
        try
        {
            runtime = new SubWorldRuntime(
                instanceId,
                template,
                seed,
                anchor,
                scene,
                clockProfile,
                visualProfile,
                jobRunner)
            {
                Layer = creationParameters.Layout?.Composition == null ? null : new SubWorldLayer { Layout = creationParameters.Layout },
                Purpose = purpose, SectId = sectId, GiveResource = GiveResource,
                Automatic = automatic, CultivateAtSpring = cultivate,
                Settlement = purpose == SubWorldPurpose.SectDomain ? new SubWorldSettlement() : null,
                TaskFeedback = (actor, reason) => inputRouter.ShowTaskFeedback(instanceId, actor, reason)
            };
            runtime.InitializeScene(scene);
            populatePurpose?.Invoke(runtime, scene);
            runtime.Start();
            SubWorldSpatialSlot slot = spatialLayout.Allocate(instanceId, runtime.Grid.Width, runtime.Grid.Height);
            slotAllocated = true;
            worldView = new SubWorldWorldView(runtime, slot);
            runtimes.Add(instanceId, runtime);
            worldViews.Add(instanceId, worldView);
            registered = true;
            navigationSection.AddRuntime(runtime);
            return instanceId;
        }
        catch
        {
            if (registered)
            {
                navigationSection.RemoveRuntime(instanceId);
                worldViews.Remove(instanceId);
                runtimes.Remove(instanceId);
            }
            worldView?.Destroy();
            if (slotAllocated) spatialLayout.Release(instanceId);
            runtime?.Destroy();
            throw;
        }
    }

    /// <summary>
    /// 从当前主世界创建一个由用户选择模板和尺寸的小世界，并聚焦该实例。
    /// </summary>
    /// <param name="templateId">小世界模板 Asset ID。</param>
    /// <param name="width">本次创建的地图宽度。</param>
    /// <param name="height">本次创建的地图高度。</param>
    /// <param name="settings">本次创建冻结的自然地图参数。</param>
    /// <returns>新创建的小世界实例 ID。</returns>
    internal long CreateFromWorld(
        string templateId,
        int width,
        int height,
        SubWorldGenerationSettings settings,
        SubWorldPurpose purpose = SubWorldPurpose.Sandbox,
        long sectId = 0)
    {
        EnsureAcceptingOperations();
        if (World.world == null || World.world.map_stats == null)
            throw new InvalidOperationException("当前没有可用的主世界");

        long worldIdentity = World.world.map_stats.life_dna;
        long instanceSeed = worldIdentity ^ (worldIdentity >> 32) ^ ((nextInstanceId + 1) * 397L);
        int seed = unchecked((int)instanceSeed);
        long instanceId = Create(templateId,
            new SubWorldAnchor(MapBox.width / 2, MapBox.height / 2),
            seed,
            new SubWorldCreationParameters(width, height, settings), purpose, sectId);
        Focus(instanceId);
        return instanceId;
    }

    private static void ValidateCreationSize(
        SubWorldTemplateAsset template,
        SubWorldCreationParameters parameters,
        int width,
        int height)
    {
        if ((parameters.Width > 0) != (parameters.Height > 0))
            throw new InvalidOperationException($"SubWorld 创建尺寸必须同时提供宽度和高度: {template.id}");
        if (width < 8 || height < 8)
            throw new InvalidOperationException($"SubWorld 创建尺寸不能小于 8: {width}x{height}");
        if (width > SubWorldSpatialLayout.MaxTemplateSize || height > SubWorldSpatialLayout.MaxTemplateSize)
        {
            throw new InvalidOperationException(
                $"SubWorld 创建尺寸超过槽位上限: {width}x{height}, " +
                $"max={SubWorldSpatialLayout.MaxTemplateSize}");
        }
        if (!template.allow_custom_size && (width != template.width || height != template.height))
        {
            throw new InvalidOperationException(
                $"SubWorld 模板不支持自定义尺寸: template={template.id}, " +
                $"default={template.width}x{template.height}");
        }
    }

    /// <summary>消息和延迟任务允许目标已经退出。正式命令仍由 Get 核验存在性。</summary>
    internal bool TryGet(long instanceId, out SubWorldRuntime runtime) =>
        runtimes.TryGetValue(instanceId, out runtime);

    /// <summary>
    /// 取得当前会话中已经存在的小世界 Runtime。
    /// </summary>
    /// <param name="instanceId">小世界实例 ID。</param>
    /// <returns>匹配的 Runtime。</returns>
    /// <exception cref="KeyNotFoundException">实例不存在时抛出。</exception>
    internal SubWorldRuntime Get(long instanceId)
    {
        if (!runtimes.TryGetValue(instanceId, out SubWorldRuntime runtime))
            throw new KeyNotFoundException($"SubWorld Runtime 不存在: instance={instanceId}");
        return runtime;
    }

    /// <summary>长期保存的驻地可能已经失去所处世界。</summary>
    internal SubWorldRuntime FindRuntime(long id)=>runtimes.TryGetValue(id,out var room)?room:null;

    /// <summary>
    /// 同步销毁并移除指定小世界实例。
    /// </summary>
    /// <param name="instanceId">实例 ID。</param>
    /// <returns>找到并销毁实例时为 <see langword="true"/>。</returns>
    internal bool Destroy(long instanceId)
    {
        if (!runtimes.TryGetValue(instanceId, out SubWorldRuntime runtime)) return false;
        if (acceptingOperations && !CanReturnTree(runtime,new HashSet<long>())) return false;
        return ReleaseTree(runtime);
    }

    /// <summary>先检查整支的落脚点，防止删掉第一层后才得知第二层无法安置。</summary>
    private bool CanReturnTree(SubWorldRuntime root, HashSet<long> seen)
    {
        if (!seen.Add(root.InstanceId))return false;
        foreach(var visitor in visitors.Values)
            if(visitor.Runtime==root && GetLanding(visitor)==null)return false;
        foreach(var child in runtimes.Values)
            if(child.Layer?.Parent==root.InstanceId && Alternate(child,root.InstanceId)==null &&
                !CanReturnTree(child,seen))return false;
        return true;
    }

    private SubWorldPassage Alternate(SubWorldRuntime child,long owner)=>
        child.Layer.Doors.Find(d=>d.Ascending&&!d.Sealed&&d.Destination!=owner &&
            runtimes.TryGetValue(d.Destination,out var next)&&next.Layer?.Parent==0&&!next.Evacuating &&
            World.world.buildings.get(next.EntranceId)?.isUsable()==true);

    /// <summary>只迁移共享节点自己的后代。原根下的其他分支仍归原根处理。</summary>
    private void AnchorBranch(SubWorldRuntime node,SubWorldAnchor anchor)
    {
        node.Anchor=anchor;
        foreach(var child in runtimes.Values)
            if(child.Layer?.Parent==node.InstanceId)AnchorBranch(child,anchor);
    }

    internal static event System.Action<long> Removed;

    private bool ReleaseTree(SubWorldRuntime runtime)
    {
        long instanceId=runtime.InstanceId;
        if (acceptingOperations && runtime.Layer != null)
        {
            var children = new List<long>();
            foreach (var item in runtimes.Values)
                if (item.Layer?.Parent == instanceId) children.Add(item.InstanceId);
            foreach (long child in children)
            {
                // 两座奇观共用的下层仍有入口时，连同供养归属交给幸存的一端。
                var space = runtimes[child];
                var fallback = Alternate(space,instanceId);
                if (fallback == null)
                {
                    // 已通过整支落脚点预检，继承本次撤离，原生动物沿用同一安置规则。
                    if (runtime.Evacuating) space.Evacuating = true;
                    if (!ReleaseTree(space)) return false;
                    continue;
                }
                space.Layer.Parent = fallback.Destination;
                var host = runtimes[fallback.Destination];
                AnchorBranch(space,host.Anchor);
            }
        }
        if (!TryReturnVisitors(runtime, !acceptingOperations)) return false;
        if (acceptingOperations && runtime.Connections != null)
            foreach (var item in runtimes.Values)
            {
                if (item == runtime || item.Connections == null) continue;
                foreach (var d in item.Connections.Doors)
                    if (d.Horizontal && d.Destination == instanceId) Content.OpportunityWorld.Current.Evolution.ClosedLinks++;
                item.Connections.Doors.RemoveAll(d => d.Destination == instanceId);
                if (item.Layer?.Neighbour == instanceId) item.Layer.Neighbour = 0;
            }
        if (acceptingOperations) Content.Autonomy.PopulationRegister.DepartDomain(runtime);
        worldViews[instanceId].Destroy();
        worldViews.Remove(instanceId);
        spatialLayout.Release(instanceId);
        if (FocusedInstanceId == instanceId) cameraNavigator.Reset();
        navigationSection.RemoveRuntime(instanceId);
        runtime.Destroy();
        runtimes.Remove(instanceId);
        if (acceptingOperations) Removed?.Invoke(instanceId);
        return true;
    }

    /// <summary>
    /// 为所有实例累计时间，并在帧预算内执行待处理的完整固定 tick。
    /// </summary>
    /// <param name="unscaledDeltaTime">当前渲染帧经过的未缩放秒数。</param>
    /// <param name="parentPaused">主世界当前是否暂停。</param>
    internal void Update(float unscaledDeltaTime, bool parentPaused)
    {
        EnsureAcceptingOperations();
        // 原版和物品服务可直接销毁挂起的躯体。只回收失效的一代，避免对象池复用后误还别人。
        List<Visitor> expired = null;
        foreach (var visitor in visitors.Values)
            if (!visitor.Valid) (expired ??= new()).Add(visitor);
        if (expired != null)
            foreach (var visitor in expired) Return(visitor, null);
        tickOrder.Clear();
        foreach (SubWorldRuntime runtime in runtimes.Values)
        {
            if(FocusedInstanceId==runtime.InstanceId || runtime.Combat!=null ||
                runtime.CommandQueue.Count!=0||runtime.MoveCommandQueue.Count!=0)
                runtime.Quiet=runtime.Dormant=false;
            runtime.Update(unscaledDeltaTime, parentPaused);
            if (runtime.Clock.HasPendingTick) tickOrder.Add(runtime);
        }
        if (tickOrder.Count == 0) return;
        int start = nextWorld % tickOrder.Count;
        // 每轮每个世界只取一步。预算用尽后，下一帧从上个未服务的实例继续。
        bool again;
        int round = 0;
        do
        {
            again = false;
            for (int i = 0; i < tickOrder.Count; i++)
            {
                int index = (start + i) % tickOrder.Count;
                var runtime = tickOrder[index];
                if (!runtime.Clock.HasPendingTick || round >= runtime.Clock.Profile.max_ticks_per_frame) continue;
                if (PerformanceSettings.EnableFramePriorityScheduler)
                {
                    if (!FramePriorityGovernor.CanRun(SimulationDomain.Cultiway, TickPhase))
                    {
                        nextWorld = index;
                        return;
                    }
                    FramePriorityGovernor.RunPhase(SimulationDomain.Cultiway, TickPhase, runtime.RunTick);
                }
                else runtime.RunTick();
                if (runtime.AllowsVisitors && visitors.Count > 0 && runtime.Combat == null && runtime.Clock.LocalTime >= runtime.Battle.NextEncounter)
                    Content.SubWorlds.SubWorldSimulation.MeetResidents(this, runtime);
                Content.SubWorlds.SubWorldSimulation.AfterTick(this, runtime);
                ProcessWithdrawals(runtime);
                again |= runtime.Clock.HasPendingTick && round + 1 < runtime.Clock.Profile.max_ticks_per_frame;
            }
            round++;
        } while (again);
        nextWorld = (start + 1) % tickOrder.Count;
    }

    /// <summary>本帧需要时间片的局部世界。</summary>
    private readonly List<SubWorldRuntime> tickOrder = new();
    /// <summary>下次调度的轮转位置。</summary>
    private int nextWorld;

    /// <summary>
    /// 将命令加入指定 Runtime 的边界队列，不直接修改实例状态。
    /// </summary>
    /// <param name="instanceId">目标实例 ID。</param>
    /// <param name="command">待验证和执行的命令。</param>
    internal void IssueCommand(long instanceId, ISubWorldCommand command)
    {
        EnsureAcceptingOperations();
        if (command == null) throw new ArgumentNullException(nameof(command));
        Get(instanceId).CommandQueue.Enqueue(command);
    }

    /// <summary>聚焦主地图中心，并把 WORLD 神力分区当前目标切回主世界。</summary>
    internal void FocusMainWorld()
    {
        EnsureAcceptingOperations();
        cameraNavigator.FocusMainWorld();
        navigationSection.Refresh();
    }

    /// <summary>地图标记与场景渲染共用实例的实际占地，局部坐标以该区域左下角为原点。</summary>
    internal Transform EffectOrigin(long id) => worldViews[id].Origin;

    internal Rect WorldBounds(long instanceId) => spatialLayout.Get(instanceId).WorldBounds;

    /// <summary>定位留档地点。已毁的空间不能跳转到同坐标的主世界地块。</summary>
    internal void LocateHistory(long space, int x, int y)
    {
        if (!acceptingOperations || x < 0 || y < 0) return;
        var point = new Vector2(x + .5f, y + .5f);
        if (space == 0) cameraNavigator.FocusMainWorld(point);
        else if (runtimes.ContainsKey(space)) cameraNavigator.FocusAt(space, spatialLayout.Get(space).ToWorld(point));
        navigationSection.Refresh();
    }

    /// <summary>聚焦指定小世界的地图中心。</summary>
    internal void Focus(long instanceId)
    {
        EnsureAcceptingOperations();
        cameraNavigator.Focus(Get(instanceId), spatialLayout.Get(instanceId));
        navigationSection.Refresh();
    }

    /// <summary>宗门页可定位对应的石门或洞天驻地。</summary>
    internal void FocusSectDomain(long sectId, bool outside)
    {
        var runtime = GetSectDomain(sectId);
        if (runtime == null) return;
        ScrollWindow.hideAllEvent(false);
        if (outside)
            cameraNavigator.FocusMainWorld(new Vector3(runtime.Anchor.X + .5f, runtime.Anchor.Y + .5f));
        else
        {
            int building = runtime.Settlement.Hall == 0 ? runtime.Settlement.Gate : runtime.Settlement.Hall;
            var slot = spatialLayout.Get(runtime.InstanceId);
            Vector2 position = runtime.Buildings.TryGet(new Objects.LocalObjectId(building), out Entity entity)
                ? slot.ToWorld(entity.GetComponent<Core.Components.Position>().v2)
                : slot.WorldBounds.center;
            cameraNavigator.FocusAt(runtime.InstanceId, position);
        }
        navigationSection.Refresh();
    }

    /// <summary>切镜头观察已生成的小世界门后，人物仍按原有任务行动。</summary>
    internal bool ObserveEntrance(Building entrance)
    {
        if (entrance?.data == null) return false;
        foreach (var runtime in runtimes.Values)
        {
            if (!runtime.Automatic || runtime.EntranceId != entrance.getID()) continue;
            if (runtime.Settlement != null) FocusSectDomain(runtime.SectId, outside: false);
            else Focus(runtime.InstanceId);
            return true;
        }
        return false;
    }

    /// <summary>跟随选中的洞天人物或生态动物。</summary>
    internal void FollowSelected()
    {
        if (FocusedInstanceId is not long id) return;
        cameraNavigator.ToggleFollow(id, spatialLayout.Get(id), inputRouter.GetSelected(Get(id)));
    }

    /// <summary>聚焦 WORLD 神力分区当前目标中的测试 Pawn。</summary>
    internal void FocusPawn()
    {
        EnsureAcceptingOperations();
        if (!FocusedInstanceId.HasValue) return;
        long instanceId = FocusedInstanceId.Value;
        cameraNavigator.FocusPawn(Get(instanceId), spatialLayout.Get(instanceId));
    }

    internal bool HasDebugControllableActor(long instanceId)
    {
        return Get(instanceId).TryGetDebugControllableActor(out _);
    }

    /// <summary>由 WorldView 左键选择实例，但不移动相机。</summary>
    internal void SelectFromWorldView(long instanceId)
    {
        EnsureAcceptingOperations();
        _ = Get(instanceId);
        cameraNavigator.Select(instanceId);
        navigationSection.Refresh();
    }

    /// <summary>在 MoveCamera 更新后同步所有与相机视野相交的 WorldView。</summary>
    internal void UpdateWorldViews()
    {
        if (!acceptingOperations || worldViews.Count == 0) return;
        cameraNavigator.UpdateFollow(spatialLayout);
        visibilitySystem.Update(MoveCamera.instance.main_camera, worldViews);
        navigationSection.Refresh();
    }

    /// <summary>路由当前指针位置的世界输入。</summary>
    internal bool RouteWorldInput()
    {
        return acceptingOperations && inputRouter.Route();
    }

    /// <summary>取得包含主地图及全部占用槽位 CellBounds 的相机边界。</summary>
    internal bool TryGetCameraBounds(out Rect bounds)
    {
        bounds = spatialLayout.CameraBounds;
        return spatialLayout.HasOccupiedSlots;
    }

    /// <summary>
    /// 销毁当前会话中的全部小世界实例并重置实例 ID 序列。
    /// </summary>
    internal void Clear()
    {
        acceptingOperations = false;
        try
        {
            long[] instanceIds = new long[runtimes.Count];
            runtimes.Keys.CopyTo(instanceIds, 0);
            for (int i = 0; i < instanceIds.Length; i++)
            {
                Destroy(instanceIds[i]);
            }
            worldViews.Clear();
            parked.clear();
            spatialLayout.Clear();
            navigationSection.Clear();
            inputRouter.Clear();
            cameraNavigator.Reset();
            nextInstanceId = 0;
        }
        finally
        {
            acceptingOperations = true;
        }
    }

    private void EnsureAcceptingOperations()
    {
        if (!acceptingOperations)
            throw new InvalidOperationException("SubWorld Manager 正在清理实例");
    }
}
