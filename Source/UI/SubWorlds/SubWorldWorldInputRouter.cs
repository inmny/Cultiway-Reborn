using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.UI.SubWorlds;

/// <summary>在主地图、小世界视图与外围空白之间分配世界输入。</summary>
internal sealed class SubWorldWorldInputRouter
{
    private readonly SubWorldManager manager;
    private readonly SubWorldSpatialLayout spatialLayout;
    private readonly IReadOnlyDictionary<long, SubWorldWorldView> worldViews;
    private long toolWorld;
    private string buildingAsset;
    private WorldTool tool;
    private long selectedWorld;
    private Entity selectedLocal;

    private enum WorldTool { None, Place, Remove, Entrance, Facility, MainFacility }

    internal SubWorldWorldInputRouter(
        SubWorldManager manager,
        SubWorldSpatialLayout spatialLayout,
        IReadOnlyDictionary<long, SubWorldWorldView> worldViews)
    {
        this.manager = manager;
        this.spatialLayout = spatialLayout;
        this.worldViews = worldViews;
    }

    /// <summary>处理小世界输入，并返回本帧是否应跳过主世界 PlayerControl。</summary>
    internal bool Route()
    {
        if (World.world.isOverUI()) return false;
        if (!spatialLayout.HasOccupiedSlots && tool != WorldTool.MainFacility) return false;

        Vector2 worldPosition = World.world.camera.ScreenToWorldPoint(Input.mousePosition);
        if (!spatialLayout.HasOccupiedSlots || spatialLayout.ContainsMainWorld(worldPosition))
        {
            if (MoveCamera.camera_drag_activated) return false;
            if (tool != WorldTool.None && InputHelpers.GetMouseButtonUp(1))
            {
                tool = WorldTool.None;
                return true;
            }
            if (tool is WorldTool.Entrance or WorldTool.MainFacility && InputHelpers.GetMouseButtonUp(0))
            {
                Building building = World.world.getMouseTilePos()?.building;
                bool success = tool == WorldTool.Entrance
                    ? manager.TrySetEntrance(toolWorld, building)
                    : MainWorldActorTasks.Instance.TryAssign(SelectedUnit.unit, building);
                if (!success) Show("Failed");
                else
                {
                    tool = WorldTool.None;
                    Show("Applied");
                }
                return true;
            }
            return false;
        }

        foreach (SubWorldWorldView worldView in worldViews.Values)
        {
            if (!worldView.WorldBounds.Contains(worldPosition)) continue;
            RouteToRuntime(worldView, worldPosition);
            return true;
        }
        return true;
    }

    private void RouteToRuntime(SubWorldWorldView worldView, Vector2 worldPosition)
    {
        if (MoveCamera.camera_drag_activated) return;
        SubWorldRuntime runtime = manager.Get(worldView.InstanceId);
        Vector2 localPosition = worldView.Slot.ToLocal(worldPosition);
        int x = Mathf.FloorToInt(localPosition.x);
        int y = Mathf.FloorToInt(localPosition.y);
        if (!runtime.Grid.Contains(x, y)) return;
        int tile = runtime.Grid.GetIndex(x, y);
        if (InputHelpers.GetMouseButtonUp(0))
        {
            manager.SelectFromWorldView(runtime.InstanceId);
            if (toolWorld == runtime.InstanceId && UseTool(runtime, tile)) return;
            runtime.TryGetActorAtTile(tile, out selectedLocal);
            selectedWorld = runtime.InstanceId;
        }
        if (!InputHelpers.mouseSupported || !InputHelpers.GetMouseButtonUp(1)) return;
        if (tool != WorldTool.None)
        {
            tool = WorldTool.None;
            return;
        }
        Entity actor = GetSelected(runtime);
        if (actor.IsNull) return;
        manager.IssueCommand(runtime.InstanceId, new MoveToTileCommand(runtime.InstanceId, runtime.Revision, actor, tile));
    }

    /// <summary>在选中的世界打开原版建筑目录。</summary>
    internal void OpenBuildings()
    {
        if (manager.FocusedInstanceId is not long id) return;
        SubWorldBuildingCatalogWindow.Open(asset =>
        {
            buildingAsset = asset;
            Arm(WorldTool.Place, id);
        });
    }

    /// <summary>下一次左键点击拆除对应格的建筑。</summary>
    internal void RemoveBuilding() => Arm(WorldTool.Remove, manager.FocusedInstanceId.GetValueOrDefault());

    /// <summary>下一次点击主世界建筑，将其绑定到选中的小世界。</summary>
    internal void SetEntrance()
    {
        if (manager.FocusedInstanceId is not long id) return;
        manager.FocusMainWorld();
        Arm(WorldTool.Entrance, id);
    }

    /// <summary>把主世界选中人物送到已绑定的小世界入口。</summary>
    internal void Enter()
    {
        if (manager.FocusedInstanceId is not long id) return;
        Actor actor = SelectedUnit.unit;
        if (!manager.TryEnter(id, actor) || !manager.TryGetVisitor(actor.getID(), out _, out long local) ||
            !manager.Get(id).TryGetActor(local, out selectedLocal))
        {
            Show("EnterFailed");
            return;
        }
        selectedWorld = id;
        Show("Applied");
    }

    /// <summary>前往出口，已经在出口时直接返回主世界。</summary>
    internal void Leave()
    {
        if (manager.FocusedInstanceId is not long id) return;
        var runtime = manager.Get(id);
        Entity entity = GetSelected(runtime);
        if (entity.IsNull || entity.GetComponent<SubWorldActor>().SourceActorId <= 0 ||
            !runtime.SpawnPoints.TryGet(SubWorldSpawnPointNames.Exit, out int exit))
        {
            Show("Failed");
            return;
        }
        long source = entity.GetComponent<SubWorldActor>().SourceActorId;
        if (manager.TryLeave(source))
        {
            selectedLocal = default;
            manager.FocusMainWorld();
            return;
        }
        if (entity.GetComponent<SubWorldMovement>().CurrentTileIndex == exit) Show("Failed");
        else
        {
            manager.IssueCommand(id, new MoveToTileCommand(id, runtime.Revision, entity, exit));
            Show("Leaving");
        }
    }

    /// <summary>用同一任务测试主世界或小世界中选中的角色。</summary>
    internal void AssignFacility()
    {
        if (manager.FocusedInstanceId is long id) Arm(WorldTool.Facility, id);
        else Arm(WorldTool.MainFacility, 0);
    }

    /// <summary>停止选中角色的当前设施任务。</summary>
    internal void CancelTask()
    {
        tool = WorldTool.None;
        if (manager.FocusedInstanceId is not long id)
        {
            MainWorldActorTasks.Instance.Cancel(SelectedUnit.unit);
            return;
        }
        var runtime = manager.Get(id);
        Entity entity = GetSelected(runtime);
        if (!entity.IsNull) runtime.Tasks.Cancel(entity.GetComponent<SubWorldActor>().LocalId);
    }

    /// <summary>读档和换世界清除所有待执行的鼠标工具。</summary>
    internal void Clear()
    {
        tool = WorldTool.None;
        selectedLocal = default;
        toolWorld = selectedWorld = 0;
        SubWorldBuildingCatalogWindow.CloseIfOpen();
    }

    /// <summary>执行这个世界刚选定的编辑或设施命令。</summary>
    private bool UseTool(SubWorldRuntime runtime, int tile)
    {
        bool success;
        switch (tool)
        {
            case WorldTool.Place:
                success = runtime.TryPlaceBuilding(buildingAsset, tile, out _);
                break;
            case WorldTool.Remove:
                success = runtime.TryRemoveBuildingAt(tile);
                break;
            case WorldTool.Facility:
                Entity actor = GetSelected(runtime);
                success = !actor.IsNull && runtime.Buildings.TryGetAtTile(tile, out Entity building) &&
                          runtime.Tasks.TryAssign(actor.GetComponent<SubWorldActor>().LocalId,
                              building.GetComponent<SubWorldBuilding>().LocalObjectId.Value);
                break;
            default:
                return false;
        }
        if (success) tool = WorldTool.None;
        Show(success ? "Applied" : "Failed");
        return true;
    }

    /// <summary>优先采用手动选中的人物，开发地图上也可直接操作原有测试角色。</summary>
    private Entity GetSelected(SubWorldRuntime runtime)
    {
        if (selectedWorld == runtime.InstanceId && !selectedLocal.IsNull) return selectedLocal;
        return runtime.TryGetDebugControllableActor(out Entity debug) ? debug : default;
    }

    /// <summary>登记一次鼠标点击动作并展示操作提示。</summary>
    private void Arm(WorldTool value, long world)
    {
        tool = value;
        toolWorld = world;
        Show(value.ToString());
    }

    private static void Show(string key) => WorldTip.showNow($"Cultiway.SubWorld.Tool.{key}".Localize(), false, "top");
}
