using System.Collections.Generic;
using Cultiway.Const;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>在原版精灵层绘制实际持用或投出的武器，位置来自已经完成的动作姿态。</summary>
internal sealed class FormNativeHeldWeapons
{
    /// <summary>精灵跟随当前可见部件数量复用。</summary>
    private readonly List<SpriteRenderer> renderers = new();
    /// <summary>本帧已经提交的精灵数量。</summary>
    private int count;

    /// <summary>开始发布下一帧。</summary>
    internal void Begin() => count = 0;

    /// <summary>将实际兵器姿态投到原版地图平面。</summary>
    /// <param name="part">附有实际装备贴图的兵器姿态。</param>
    internal bool Append(in FormVisualInstance part)
    {
        Actor actor = part.GroundActorId == 0 ? null : World.world.units.get(part.GroundActorId);
        if (part.GroundActorId != 0 && (actor?.data == null || !actor.isAlive())) return false;

        float ground = part.Terrain?.Sample(part.GroundAnchor.x, part.GroundAnchor.y) ?? 0f;
        Vector2 offset = actor == null ? Vector2.zero : actor.move_jump_offset + actor.shake_offset;
        Matrix4x4 pose = part.Transform;
        Bounds bounds = part.Resource.RestBounds;
        Sprite sprite = part.HeldSprite;
        bool alongZ = bounds.size.z >= bounds.size.y;
        Vector3 axis = pose.MultiplyVector(alongZ ? Vector3.forward * bounds.size.z : Vector3.up * bounds.size.y);
        Vector3 center = pose.MultiplyPoint3x4(bounds.center);
        bool horizontal = sprite.rect.width >= sprite.rect.height;
        float ratio = Mathf.Min(sprite.rect.width, sprite.rect.height) / Mathf.Max(sprite.rect.width, sprite.rect.height);
        // 枪尖和柄尾随实际兵器投影，握在人物手里的粗细以原版持物贴图为上限。
        float thickness = axis.magnitude * ratio;
        if (actor != null)
        {
            float nativeWidth = horizontal ? sprite.bounds.size.y : sprite.bounds.size.x;
            thickness = Mathf.Min(thickness, nativeWidth * Mathf.Abs(actor.current_scale.y));
        }
        float length = Mathf.Max(Project(axis).magnitude, thickness);
        Vector2 size = horizontal ? new Vector2(length, thickness) : new Vector2(thickness, length);
        float rotation = horizontal ? 0f : -90f;

        Vector2 direction = Project(axis);
        Vector2 point = Project(center) + offset;
        float height = center.z - ground;
        // 精灵的 z 分量继续传给原版的遮挡排序，地图上的投影高度单独换算。
        SpriteRenderer renderer = Next();
        renderer.sprite = sprite;
        renderer.color = new Color(1f, 1f, 1f, actor?.color.a ?? 1f);
        var scale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
        Quaternion angle = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + rotation);
        Vector3 pivotOffset = angle * Vector3.Scale(sprite.bounds.center, scale);
        renderer.transform.SetPositionAndRotation(new Vector3(point.x, point.y - ground, height) - pivotOffset, angle);
        renderer.transform.localScale = scale;
        renderer.enabled = true;
        return true;
    }

    /// <summary>关闭本轮未使用的兵器精灵位置。</summary>
    internal void End()
    {
        for (int i = count; i < renderers.Count; i++) renderers[i].enabled = false;
    }

    /// <summary>释放本世界的兵器显示对象。</summary>
    internal void Clear()
    {
        foreach (SpriteRenderer renderer in renderers) Object.Destroy(renderer.gameObject);
        renderers.Clear();
        count = 0;
    }

    /// <summary>用原版精灵材质提交，人物和兵器共用深度。</summary>
    private SpriteRenderer Next()
    {
        if (count == renderers.Count)
        {
            var root = new GameObject("Cultiway.MartialWeapon");
            root.transform.SetParent(World.world.transform, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = RenderSortingLayerNames.Objects_4;
            renderer.sharedMaterial = WorldVisualResources.TransparentSpriteMaterial;
            FormNativeScenePass.Register(renderer);
            renderers.Add(renderer);
        }

        return renderers[count++];
    }

    /// <summary>将同一空间向量换成原版左、上两个方向。</summary>
    /// <param name="value">地图坐标与高度。</param>
    private static Vector2 Project(Vector3 value) => new(value.x, value.y + value.z);
}
