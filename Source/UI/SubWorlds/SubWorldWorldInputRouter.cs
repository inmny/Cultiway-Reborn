using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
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
    private readonly UiMapTool input = new();
    private SpriteRenderer preview;
    private long selectedWorld;
    private Entity selectedLocal;

    private enum WorldTool { None, Place, Remove, Entrance, Facility, MainFacility, DutyPost, Gather }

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
        if (preview) preview.enabled = false;
        if (tool != WorldTool.None && !input.Poll(cancelOnRelease: true)) return !World.world.isOverUI();
        if (World.world.isOverUI()) return false;
        if (!spatialLayout.HasOccupiedSlots && tool != WorldTool.MainFacility) return false;

        Vector2 worldPosition = World.world.camera.ScreenToWorldPoint(Input.mousePosition);
        if (!spatialLayout.HasOccupiedSlots || spatialLayout.ContainsMainWorld(worldPosition))
        {
            if (MoveCamera.camera_drag_activated) return false;
            if (tool is WorldTool.Entrance or WorldTool.MainFacility && InputHelpers.GetMouseButtonUp(0))
            {
                Building building = World.world.getMouseTilePos()?.building;
                bool success = tool == WorldTool.Entrance
                    ? manager.TrySetEntrance(toolWorld, building)
                    : MainWorldActorTasks.Instance.TryAssign(SelectedUnit.unit, building);
                if (!success) Show("Failed");
                else
                {
                    Disarm();
                    Show("Applied");
                }
                return true;
            }
            if (InputHelpers.GetMouseButtonUp(0) && manager.ObserveEntrance(World.world.getMouseTilePos()?.building))
                return true;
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
        if (tool == WorldTool.Place && toolWorld == runtime.InstanceId && Config.isEditor && !runtime.Automatic)
            PreviewBuilding(runtime, tile, worldView.Slot.WorldOrigin);
        if (InputHelpers.GetMouseButtonUp(0))
        {
            manager.SelectFromWorldView(runtime.InstanceId);
            if (Config.isEditor && !runtime.Automatic && toolWorld == runtime.InstanceId && UseTool(runtime, tile)) return;
            if (manager.ObservePassage(runtime, tile)) return;
            runtime.TryGetActorAtTile(tile, out selectedLocal);
            selectedWorld = runtime.InstanceId;
            Inspect(runtime, tile);
        }
        if (!Config.isEditor || runtime.Automatic || !runtime.AllowsVisitors || !InputHelpers.mouseSupported ||
            !InputHelpers.GetMouseButtonUp(1)) return;
        Entity actor = GetSelected(runtime);
        if (actor.IsNull) return;
        manager.IssueCommand(runtime.InstanceId, new MoveToTileCommand(runtime.InstanceId, runtime.Revision, actor, tile));
    }

    /// <summary>落笔前展示同一座建筑的变体、朝向和位置。红色提示真实放置检查拒绝的地块。</summary>
    private void PreviewBuilding(SubWorldRuntime runtime, int tile, Vector2 origin)
    {
        var asset = AssetManager.buildings.get(buildingAsset);
        bool allowed = runtime.PreviewPlacement(asset, tile, out int variant, out bool flip);
        if (variant < 0) return;
        if (!preview)
        {
            preview = new GameObject("Cultiway.BuildingPlacement").AddComponent<SpriteRenderer>();
            preview.transform.SetParent(MapBox.instance.transform, false);
            preview.sortingLayerName = strings.S_SortingLayer.Objects;
            preview.sortingOrder = 100;
        }
        preview.sprite = asset.building_sprites.animation_data[variant].main[0];
        preview.flipX = flip;
        preview.color = allowed ? new Color(.6f, 1, .84f, .8f) : new Color(1, .26f, .2f, .75f);
        preview.transform.position = (Vector3)origin + runtime.GetTileCenter(tile) + Vector3.forward * (asset.bonus_z - .2f);
        preview.transform.localScale = new Vector3(asset.scale_base.x, asset.scale_base.y, 1);
        preview.enabled = true;
    }

    /// <summary>在选中的世界打开原版建筑目录。</summary>
    internal void OpenBuildings()
    {
        if (manager.FocusedInstanceId is not long id || !manager.Get(id).AllowsBuilding) return;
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
        if (manager.FocusedInstanceId is not long id || !manager.Get(id).AllowsVisitors) return;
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
        Show(!entity.IsNull && runtime.TryWithdraw(entity.GetComponent<SubWorldActor>().LocalId)
            ? "Leaving" : "Failed");
    }

    /// <summary>用同一任务测试主世界或小世界中选中的角色。</summary>
    internal void AssignFacility()
    {
        if (manager.FocusedInstanceId is long id)
        {
            if (manager.Get(id).Purpose is SubWorldPurpose.Station or SubWorldPurpose.Sandbox)
                Arm(WorldTool.Facility, id);
        }
        else Arm(WorldTool.MainFacility, 0);
    }

    /// <summary>下一次点击选择一座发布轮值工作的建筑。</summary>
    internal void ToggleDutyPost()
    {
        if (manager.FocusedInstanceId is long id && manager.Get(id).Purpose == SubWorldPurpose.Station)
            Arm(WorldTool.DutyPost, id);
    }

    /// <summary>将选中访客加入或移出本驻点轮值名单。</summary>
    internal void ToggleDutyMember()
    {
        if (manager.FocusedInstanceId is not long id) return;
        var runtime = manager.Get(id);
        Entity entity = GetSelected(runtime);
        if (entity.IsNull)
        {
            Show("Failed");
            return;
        }
        long actor = entity.GetComponent<SubWorldActor>().LocalId;
        Show(!runtime.ToggleDutyMember(actor) ? "Failed" :
            runtime.DutyRoster.ContainsKey(actor) ? "DutyMemberAdded" : "DutyMemberRemoved");
    }

    /// <summary>下一次点击指定遗迹采集目标。</summary>
    internal void Gather()
    {
        if (manager.FocusedInstanceId is long id && manager.Get(id).Purpose == SubWorldPurpose.Ruins)
            Arm(WorldTool.Gather, id);
    }

    /// <summary>停止选中角色的当前设施任务。</summary>
    internal void CancelTask()
    {
        Disarm();
        if (manager.FocusedInstanceId is not long id)
        {
            MainWorldActorTasks.Instance.Cancel(SelectedUnit.unit);
            return;
        }
        var runtime = manager.Get(id);
        Entity entity = GetSelected(runtime);
        if (!entity.IsNull && runtime.AllowsVisitors) runtime.CancelTask(entity.GetComponent<SubWorldActor>().LocalId);
    }

    /// <summary>读档和换世界清除所有待执行的鼠标工具。</summary>
    internal void Clear()
    {
        Disarm();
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
                long local = actor.IsNull ? 0 : actor.GetComponent<SubWorldActor>().LocalId;
                success = (runtime.Purpose is SubWorldPurpose.Station or SubWorldPurpose.Sandbox) &&
                          local > 0 && !runtime.WithdrawalFailures.ContainsKey(local) &&
                          TryGetBuilding(runtime, tile, out int facility) && runtime.Tasks.TryAssign(local, facility);
                break;
            case WorldTool.DutyPost:
                success = TryGetBuilding(runtime, tile, out int post) && runtime.ToggleDutyPost(post);
                if (success)
                {
                    Disarm();
                    Show(runtime.DutyPosts.Contains(post) ? "DutyPostAdded" : "DutyPostRemoved");
                    return true;
                }
                break;
            case WorldTool.Gather:
                Entity gatherer = GetSelected(runtime);
                success = !gatherer.IsNull && TryGetBuilding(runtime, tile, out int target) &&
                          runtime.TryGather(gatherer.GetComponent<SubWorldActor>().LocalId, target);
                if (!success && TryGetBuilding(runtime, tile, out int resourceId) &&
                    runtime.Resources.TryGetValue(resourceId, out var resource) && resource.Depleted)
                {
                    Show("Depleted");
                    return true;
                }
                break;
            default:
                return false;
        }
        bool repeat = tool is WorldTool.Place or WorldTool.Remove &&
            (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        if (success && !repeat) Disarm();
        Show(success ? "Applied" : "Failed");
        return true;
    }

    /// <summary>点岗位或资源点时查看它的当前状态。</summary>
    private void Inspect(SubWorldRuntime runtime, int tile)
    {
        if (!TryGetBuilding(runtime, tile, out int id))
        {
            if (!selectedLocal.IsNull &&
                runtime.WithdrawalFailures.TryGetValue(selectedLocal.GetComponent<SubWorldActor>().LocalId, out string reason))
                Show(reason);
            return;
        }
        long owner = runtime.Tasks.GetClaimOwner(id);
        if (runtime.Resources.TryGetValue(id, out var resource))
        {
            if (resource.Depleted) Show("Depleted");
            else if (resource.Recipe != null && runtime.Clock.LocalTime < resource.ReadyAt)
                Show("Ripening", Mathf.CeilToInt((float)(resource.ReadyAt - runtime.Clock.LocalTime)).ToString());
            else Show(owner == 0 ? "ResourceReady" : "ResourceTaken", resource.Material.Localize());
        }
        else if (runtime.DutyPosts.Contains(id))
        {
            if (owner == 0) Show("DutyPostVacant");
            else if (runtime.TryGetActor(owner, out Entity entity))
            {
                long source = entity.GetComponent<SubWorldActor>().SourceActorId;
                string name = World.world.units.get(source)?.getName() ?? owner.ToString();
                Show(runtime.Tasks.IsUsing(owner) ? "DutyPostWorking" : "DutyPostApproach", name);
            }
        }
    }

    private static bool TryGetBuilding(SubWorldRuntime runtime, int tile, out int id)
    {
        bool found = runtime.Buildings.TryGetAtTile(tile, out Entity entity);
        id = found ? entity.GetComponent<SubWorldBuilding>().LocalObjectId.Value : 0;
        return found;
    }

    /// <summary>只在玩家正查看当前角色时提示他的后台任务结果。</summary>
    internal void ShowTaskFeedback(long world, long actor, string reason)
    {
        if (manager.FocusedInstanceId == world && selectedWorld == world && !selectedLocal.IsNull &&
            selectedLocal.GetComponent<SubWorldActor>().LocalId == actor) Show(reason);
    }

    /// <summary>判断这次自动归还是否需要跟随选中人物切回主世界。</summary>
    internal bool IsSelected(long world, Entity actor) =>
        manager.FocusedInstanceId == world && selectedWorld == world && selectedLocal == actor;

    /// <summary>选中访客已经离开，跟随他回到主世界。</summary>
    internal void ShowReturned()
    {
        selectedLocal = default;
        manager.FocusMainWorld();
        Show("Returned");
    }

    /// <summary>优先采用手动选中的人物，开发地图上也可直接操作原有测试角色。</summary>
    internal Entity GetSelected(SubWorldRuntime runtime)
    {
        if (selectedWorld == runtime.InstanceId && !selectedLocal.IsNull) return selectedLocal;
        return runtime.TryGetDebugControllableActor(out Entity debug) ? debug : default;
    }

    /// <summary>登记一次鼠标点击动作并展示操作提示。</summary>
    private void Arm(WorldTool value, long world)
    {
        if (preview) preview.enabled = false;
        input.Begin(Disarm);
        tool = value;
        toolWorld = world;
        Show(value.ToString());
    }

    private void Disarm()
    {
        input.Finish();
        if (preview) UnityEngine.Object.Destroy(preview.gameObject);
        preview = null;
        tool = WorldTool.None;
        toolWorld = 0;
        buildingAsset = null;
    }

    private static void Show(string key, string value = null)
    {
        string text = $"Cultiway.SubWorld.Tool.{key}".Localize();
        WorldTip.showNow(value == null ? text : string.Format(text, value), false, "top");
    }
}
