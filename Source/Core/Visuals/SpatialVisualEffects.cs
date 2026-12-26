using UnityEngine;

namespace Cultiway.Core.Visuals;

/// <summary>由地图与空间视角共同判断一次呈现是否在视野内。</summary>
internal static class SpatialVisualEffects
{
    /// <summary>可选空间视角最近一次提交的平面位置。</summary>
    private static Vector2 eye;
    /// <summary>可选空间视角的实际收集范围。</summary>
    private static float reach;
    /// <summary>最近一次空间收集所在显示帧。</summary>
    private static int viewFrame = -10;
    /// <summary>可选空间视角正在接收世界画面。</summary>
    internal static bool HasSpatialView => Time.frameCount - viewFrame <= 2;
    /// <summary>由显示边界提供当前实际视点，核心不依赖外部模组类型。</summary>
    /// <param name="position">当前视点的地图坐标。</param><param name="distance">当前收集距离。</param>
    internal static void SetView(Vector2 position, float distance) { eye = position; reach = distance; viewFrame = Time.frameCount; }

    /// <summary>仅用于省略不可见装饰，不参与作用范围和命中。</summary>
    /// <param name="position">作用位置。</param><param name="radius">装饰外缘。</param>
    internal static bool IsRelevant(Vector3 position, float radius = 0f, bool includeMap = false)
    {
        if (HasSpatialView) return Vector2.Distance(position, eye) <= reach + radius;
        if (!includeMap && !MapBox.isRenderGameplay()) return false;
        Camera camera = World.world.camera;
        Vector3 p = camera.WorldToViewportPoint(new Vector3(position.x, position.y + position.z));
        float margin = radius / Mathf.Max(1f, camera.orthographicSize) + .05f;
        return p.x >= -margin && p.x <= 1f + margin && p.y >= -margin && p.y <= 1f + margin;
    }

    internal static void ClearWorldState() => viewFrame = -10;
}
