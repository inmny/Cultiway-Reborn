using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.UI.SubWorlds;

/// <summary>使用原版主相机聚焦语义导航主世界、小世界和测试 Pawn。</summary>
internal sealed class SubWorldCameraNavigator
{
    internal long? FocusedInstanceId { get; private set; }
    /// <summary>本地人物使用自己的位置供镜头跟随。</summary>
    private Entity following;

    internal void FocusMainWorld()
        => FocusMainWorld(new Vector3(MapBox.width * 0.5f, MapBox.height * 0.5f));

    /// <summary>切回主世界指定地块。</summary>
    internal void FocusMainWorld(Vector3 point)
    {
        Reset();
        MoveCamera.instance.focusOn(point);
    }

    internal void Focus(SubWorldRuntime runtime, SubWorldSpatialSlot slot)
        => FocusAt(runtime.InstanceId, slot.WorldBounds.center);

    /// <summary>看指定世界内的建筑或落脚台。</summary>
    internal void FocusAt(long instance, Vector3 point)
    {
        following = default;
        FocusedInstanceId = instance;
        MoveCamera.instance.focusOn(point);
    }

    internal void FocusPawn(SubWorldRuntime runtime, SubWorldSpatialSlot slot)
    {
        if (!runtime.TryGetDebugControllableActor(out Friflo.Engine.ECS.Entity pawn)) return;
        Vector2 localPosition = pawn.GetComponent<Position>().v2;
        FocusAt(runtime.InstanceId, slot.ToWorld(localPosition));
    }

    /// <summary>按观察按钮跟随或取消跟随本地人物。</summary>
    internal void ToggleFollow(long instance, SubWorldSpatialSlot slot, Entity actor)
    {
        if (actor.IsNull || following == actor)
        {
            following = default;
            return;
        }
        FocusAt(instance, slot.ToWorld(actor.GetComponent<Position>().v2));
        following = actor;
    }

    /// <summary>在相机更新后采用本地人物的实时位置，拖动镜头时结束跟随。</summary>
    internal void UpdateFollow(SubWorldSpatialLayout layout)
    {
        if (following.IsNull || FocusedInstanceId is not long id) return;
        if (MoveCamera.camera_drag_activated)
        {
            following = default;
            return;
        }
        Transform camera = MoveCamera.instance.transform;
        Vector2 point = layout.Get(id).ToWorld(following.GetComponent<Position>().v2);
        camera.position = new Vector3(point.x, point.y, camera.position.z);
    }

    /// <summary>只在确实跟随此人时把镜头带回主世界。</summary>
    internal bool IsFollowing(Entity entity) => !following.IsNull && following == entity;

    internal void Select(long instanceId)
    {
        if (FocusedInstanceId != instanceId) following = default;
        FocusedInstanceId = instanceId;
    }

    internal void Reset()
    {
        following = default;
        FocusedInstanceId = null;
    }
}
