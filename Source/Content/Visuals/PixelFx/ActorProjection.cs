using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>以本人的着色帧和手中物投影。离体残像只持有出手时的帧，不跟随原版池化人物。</summary>
internal static class ActorProjection
{
    internal const string Afterimage = "projection:afterimage";

    private sealed class Sample
    {
        internal long Id;
        internal int Frame, RequestedAt;
        internal Pose Value;
    }

    internal readonly struct Pose(Sprite body, bool right, float tilt = 0, Sprite item = null,
        Vector2 grip = default, float itemScale = 1, float angle = 0)
    {
        internal readonly Sprite Body = body, Item = item;
        internal readonly bool Right = right;
        internal readonly Vector2 Grip = grip;
        internal readonly float Tilt = tilt, ItemScale = itemScale, Angle = angle;
    }

    private static ConditionalWeakTable<Actor, Sample> requested = new();
    private static readonly ConditionalWeakTable<PixelImage, PixelImage> outlines = new();
    private static readonly List<PixelDraw> parts = new();
    private static int lastRequest = -10;

    internal static bool Sampling => Time.frameCount - lastRequest <= 2;

    internal static void Clear()
    {
        requested = new();
        parts.Clear();
        lastRequest = -10;
    }

    /// <summary>只采集已请求的可见人物，过期采样不跨帧或跨人物复用。</summary>
    internal static void Observe(Actor actor, ActorRenderData data, int i)
    {
        if (!requested.TryGetValue(actor, out var sample) ||
            Time.frameCount - sample.RequestedAt > 2 ||
            actor.id != sample.Id || data.main_sprite_colored[i] == null) return;
        Sprite body = data.main_sprite_colored[i];
        Sprite item = data.has_item[i] ? data.item_sprites[i] : null;
        float height = Mathf.Max(.001f, body.bounds.size.y * Mathf.Abs(data.scales[i].y));
        Vector2 grip = item == null ? default : (Vector2)(data.item_pos[i] - data.positions[i]) / height;
        float ratio = item == null ? 1 : Mathf.Abs(data.item_scale[i].y) * item.bounds.size.y / height;
        if (data.flip_x_states[i]) ratio = -ratio;
        sample.Value = new Pose(body, data.flip_x_states[i], data.rotations[i].z, item, grip, ratio,
            item == null ? 0f : data.rotations[i].z + ActorActionDisplay.ItemAngle(i));
        sample.Frame = Time.frameCount;
    }

    internal static Pose Read(Actor actor)
    {
        if (actor?.data == null) return default;
        lastRequest = Time.frameCount;
        var sample = requested.GetOrCreateValue(actor);
        sample.RequestedAt = lastRequest;
        if (sample.Id == actor.id && sample.Value.Body != null && lastRequest - sample.Frame <= 1) return sample.Value;
        var frames = actor.animation_container?.idle?.frames;
        if (frames == null || frames.Length == 0) return default;
        Sprite sprite = frames[0];
        if (actor.hasColoredSprite() && actor.kingdom != null)
            sprite = DynamicActorSpriteCreatorUI.getUnitSpriteForUI(actor, sprite) ?? sprite;
        sample.Id = actor.id;
        sample.Frame = lastRequest;
        return sample.Value = new Pose(sprite, actor.flip);
    }

    /// <summary>同一张原帧只计算一次亮边，保留脸、衣褶和镂空。主体透光，明边随冲击加亮。</summary>
    private static PixelImage Illuminate(PixelImage source)
    {
        int w = source.Width, h = source.Height;
        // 原版人形常只有七八像素宽。亮边只占原像素的一小部分，不能吃掉手、脸和发色。
        int step = Mathf.Clamp(48 / Mathf.Max(w, h), 1, 5);
        var surface = new PixelSurface(w * step, h * step);
        bool Empty(int x, int y) => x < 0 || y < 0 || x >= w || y >= h || source.Get(x, y).A < 50;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Rgba32 p = source.Get(x, y);
            if (p.A == 0) continue;
            int light = (p.R + 2 * p.G + p.B) / 4;
            int shade = 32 + light / 3;
            var inner = new Rgba32((byte)(shade + p.R / 2), (byte)(shade + p.G / 2),
                (byte)(shade + p.B / 2), (byte)(p.A * .91f));
            var rim = new Rgba32(255, 255, 255, p.A);
            bool left = Empty(x - 1, y), right = Empty(x + 1, y);
            bool bottom = Empty(x, y - 1), top = Empty(x, y + 1);
            for (int j = 0; j < step; j++)
            for (int i = 0; i < step; i++)
            {
                bool edge = step > 1 && (left && i == 0 || right && i == step - 1 ||
                    bottom && j == 0 || top && j == step - 1);
                surface.Set(x * step + i, y * step + j, edge ? rim : inner);
            }
        }
        return surface.Capture();
    }

    internal static void Paint(List<PixelDraw> output, in Pose pose, Vector3 center, float height, Color32 tint,
        bool? right = null, bool relativeHeight = true)
    {
        if (pose.Body == null || height <= .01f) return;
        bool flip = right ?? pose.Right;
        float mirror = flip == pose.Right ? 1 : -1;
        Stamp(output, pose.Body, center, height, flip, pose.Tilt * mirror, tint, relativeHeight);
        if (pose.Item == null) return;
        Vector2 delta = pose.Grip - (Vector2)pose.Body.bounds.center / pose.Body.bounds.size.y;
        float span = height * Mathf.Abs(pose.ItemScale);
        bool reverse = (pose.ItemScale < 0) != (mirror < 0);
        Vector2 pivot = pose.Item.bounds.center / pose.Item.bounds.size.y;
        if (reverse) pivot.x = -pivot.x;
        Vector2 offset = new Vector2(delta.x * mirror, delta.y) * height +
            (Vector2)(Quaternion.Euler(0, 0, pose.Angle * mirror) * (pivot * span));
        Stamp(output, pose.Item, center + new Vector3(offset.x, -.01f, offset.y), span, reverse, pose.Angle * mirror, tint, relativeHeight);
    }

    private static void Stamp(List<PixelDraw> output, Sprite sprite, Vector3 center, float height, bool flip,
        float angle, Color32 tint, bool relativeHeight)
    {
        var image = outlines.GetValue(PixelFxMeshView.SpriteImage(sprite), Illuminate);
        float width = height * image.Width / image.Height;
        var rotation = Quaternion.AngleAxis(angle, Vector3.down);
        output.Add(new PixelDraw(image, PixelFxMeshView.Shared(center),
            PixelFxMeshView.Shared(rotation * Vector3.right * (flip ? -width : width)),
            PixelFxMeshView.Shared(rotation * Vector3.forward * height), PixelPlacement.Oriented,
            new Rgba32(tint.r, tint.g, tint.b, tint.a), relativeHeight: relativeHeight));
    }

    internal static void Append(List<SpatialVisualMeshInstance> meshes, in Pose pose, Vector3 center, float height,
        Color32 tint, string id, long sourceId, string ability = null, long cast = 0, Actor owner = null,
        bool? right = null)
    {
        parts.Clear();
        Paint(parts, pose, center, height, tint, right);
        if (PixelFxExport.Recording && pose.Body != null)
            PixelFxExport.Pixels(sourceId, cast, ability, pose.Body.name, id, parts);
        PixelFxMeshView.Append(parts, null, meshes, center, owner, id, depthOwner: sourceId);
    }
}
