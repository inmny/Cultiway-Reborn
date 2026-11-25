using System.Collections.Generic;
using Cultiway.Const;
using PixelFx;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>在原版精灵层绘制受控手臂和持物，位置来自已经完成的动作姿态。</summary>
internal sealed class FormNativeBodySprites
{
    /// <summary>精灵跟随当前可见部件数量复用。</summary>
    private readonly List<SpriteRenderer> renderers = new();
    /// <summary>上臂、前臂、张掌和握拳的四张像素图。</summary>
    private Sprite upper, lower, palm, fist;
    /// <summary>本帧已经提交的精灵数量。</summary>
    private int count;

    /// <summary>开始发布下一帧。</summary>
    internal void Begin() => count = 0;

    /// <summary>将肩、肘、腕与实际持物姿态投到原版地图平面。</summary>
    /// <param name="part">已完成的部件姿态。</param>
    internal bool Append(in FormVisualInstance part)
    {
        if (part.BodySegment == BodyVisualSegment.None && part.HeldSprite == null) return false;
        Actor actor = part.GroundActorId == 0 ? null : World.world.units.get(part.GroundActorId);
        if (part.GroundActorId != 0 && (actor?.data == null || !actor.isAlive())) return false;

        float ground = part.Terrain?.Sample(part.GroundAnchor.x, part.GroundAnchor.y) ?? 0f;
        Vector2 offset = actor == null ? Vector2.zero : actor.move_jump_offset + actor.shake_offset;
        Matrix4x4 pose = part.Transform;
        Bounds bounds = part.Resource.RestBounds;
        Vector3 center, axis;
        Vector2 size;
        Sprite sprite;
        Color tint = part.Tint ?? new Color(.89f, .72f, .56f);
        float rotation = 0f;

        switch (part.BodySegment)
        {
            case BodyVisualSegment.None:
                sprite = part.HeldSprite;
                bool alongZ = bounds.size.z >= bounds.size.y;
                axis = pose.MultiplyVector(alongZ ? Vector3.forward * bounds.size.z : Vector3.up * bounds.size.y);
                center = pose.MultiplyPoint3x4(bounds.center);
                bool horizontal = sprite.rect.width >= sprite.rect.height;
                float ratio = Mathf.Min(sprite.rect.width, sprite.rect.height) / Mathf.Max(sprite.rect.width, sprite.rect.height);
                float length = Mathf.Max(Project(axis).magnitude, axis.magnitude * ratio);
                size = horizontal ? new Vector2(length, axis.magnitude * ratio) : new Vector2(axis.magnitude * ratio, length);
                rotation = horizontal ? 0f : -90f;
                tint = Color.white;
                break;
            case BodyVisualSegment.LeftHand:
            case BodyVisualSegment.RightHand:
                bool curled = part.Parts != null;
                sprite = curled ? fist ??= MakeHand(true) : palm ??= MakeHand(false);
                Vector3 wrist = pose.MultiplyPoint3x4(new Vector3(0f, -.04f, 0f));
                axis = pose.MultiplyVector(Vector3.up * (bounds.size.y * (curled ? .57f : 1f)));
                center = wrist + axis * .43f;
                float palmWidth = pose.MultiplyVector(Vector3.right * bounds.size.x).magnitude;
                size = new Vector2(palmWidth, Mathf.Max(Project(axis).magnitude, palmWidth * .72f));
                rotation = -90f;
                break;
            default:
                bool sleeve = part.BodySegment is BodyVisualSegment.UpperLeftArm or BodyVisualSegment.UpperRightArm;
                sprite = sleeve ? upper ??= MakeLimb(true) : lower ??= MakeLimb(false);
                axis = pose.MultiplyVector(Vector3.forward);
                center = pose.MultiplyPoint3x4(Vector3.forward * .5f);
                float armWidth = pose.MultiplyVector(Vector3.right * bounds.size.x).magnitude;
                size = new Vector2(armWidth, Mathf.Max(Project(axis).magnitude + armWidth * .18f, armWidth));
                rotation = -90f;
                break;
        }

        Vector2 direction = Project(axis);
        Vector2 point = Project(center) + offset;
        float height = center.z - ground;
        // 精灵的 z 分量继续传给原版的遮挡排序，地图上的投影高度单独换算。
        SpriteRenderer renderer = Next();
        renderer.sprite = sprite;
        renderer.flipX = part.BodySegment == BodyVisualSegment.LeftHand;
        if (actor != null) tint.a *= actor.color.a;
        renderer.color = tint;
        var scale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
        Quaternion angle = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + rotation);
        Vector3 pivotOffset = angle * Vector3.Scale(sprite.bounds.center, scale);
        renderer.transform.SetPositionAndRotation(new Vector3(point.x, point.y - ground, height) - pivotOffset, angle);
        renderer.transform.localScale = scale;
        renderer.enabled = true;
        return true;
    }

    /// <summary>恢复未占用的绘制器，收势后原图重新显示完整手臂。</summary>
    internal void End()
    {
        for (int i = count; i < renderers.Count; i++) renderers[i].enabled = false;
    }

    /// <summary>释放本世界的显示对象，像素图下次仍可复用。</summary>
    internal void Clear()
    {
        foreach (SpriteRenderer renderer in renderers) Object.Destroy(renderer.gameObject);
        renderers.Clear();
        count = 0;
    }

    /// <summary>用原版精灵材质提交，人物、物件和手臂共用深度。</summary>
    private SpriteRenderer Next()
    {
        if (count == renderers.Count)
        {
            var root = new GameObject("Cultiway.MartialSprite");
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

    /// <summary>用少量色阶刻画原版比例的袖子与前臂。</summary>
    /// <param name="sleeve">是否画肩端较宽的上臂。</param>
    private static Sprite MakeLimb(bool sleeve) => MakeSprite(sleeve ? "袖" : "臂", sleeve
        ? new[] { ".##.", "####", "#++#", "+++#", "#++#", "#++#", ".##." }
        : new[] { ".##.", "#++#", "+++#", "#++#", "#++#", ".##.", ".##." });

    /// <summary>掌缘、拇指和握拳各用少量清楚的像素，沿腕点连接前臂。</summary>
    /// <param name="curled">当前手指是否已经收拢。</param>
    private static Sprite MakeHand(bool curled) => MakeSprite(curled ? "拳" : "掌", curled
        ? new[] { ".###.", "##++#", "#++##", ".++##", "..##." }
        : new[] { "..#..", ".###.", ".#++#", "##++#", "#++##", ".++#.", "..##." });

    /// <summary>把 C# 像素图上传成原版点采样贴图。</summary>
    /// <param name="name">原版精灵名称。</param>
    /// <param name="rows">由上到下的透明、暗部和亮部。</param>
    private static Sprite MakeSprite(string name, string[] rows)
    {
        var canvas = new PixelSurface(rows[0].Length, rows.Length);
        for (int y = 0; y < canvas.Height; y++)
        for (int x = 0; x < canvas.Width; x++)
        {
            char tone = rows[canvas.Height - 1 - y][x];
            if (tone == '.') continue;
            byte value = tone == '+' ? (byte)255 : (byte)186;
            canvas.Set(x, y, new Rgba32(value, value, value));
        }

        PixelImage image = canvas.Capture();
        var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false)
        {
            name = "Cultiway.战技." + name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[image.Width * image.Height];
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            Rgba32 color = image.Get(x, y);
            pixels[y * image.Width + x] = new Color32(color.R, color.G, color.B, color.A);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, image.Width, image.Height), Vector2.one * .5f, 1f,
            0, SpriteMeshType.FullRect);
    }
}
