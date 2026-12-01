using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>已经投影到原版地图的贴图和小粒子，保留原有的遮挡顺序。</summary>
internal sealed class MapSpriteEffects(int order)
{
    /// <summary>可重复使用的同层画稿。</summary>
    private readonly List<SpatialVisualMeshInstance> sprites = new();
    /// <summary>有画稿时借用世界共用画层。</summary>
    private PixelWorldSharedLayers.Layer layer;

    /// <summary>重用素材本身，按原图的尺寸、挂点和朝向摆放。</summary>
    internal void Add(Sprite sprite, Vector3 position, float scale, Color tint, bool flip = false, float degrees = 0)
    {
        if (sprite == null) return;
        var rotation = Quaternion.Euler(0f, 0f, degrees);
        Vector2 center = sprite.bounds.center * scale;
        if (flip) center.x = -center.x;
        position += rotation * (Vector3)center;
        Vector2 size = sprite.bounds.size * scale;
        if (flip) size.x = -size.x;
        Add(PixelFxMeshView.SpriteImage(sprite), position, size, tint, rotation);
    }

    /// <summary>提交一片程序生成的素材。</summary>
    internal void Add(PixelImage image, Vector3 position, Vector2 size, Color tint, Quaternion rotation)
    {
        SpatialVisualMesh model = PixelFxMeshView.ModelFor(image);
        if (model == null || tint.a <= 0f) return;
        sprites.Add(new SpatialVisualMeshInstance(model, new Vector3(position.x, position.y), rotation,
            new Vector3(size.x, size.y, 1f), tint, additive: false));
    }

    /// <summary>清空这一帧的画稿，保留可以复用的画层。</summary>
    internal void Begin() => sprites.Clear();

    /// <summary>把本帧画稿一次交给世界镜头。</summary>
    internal void Publish()
    {
        Shader shader = sprites.Count == 0 ? null : PixelWorldBatch.SupportedShader();
        Transform root = shader == null ? null : PixelWorldCast.WorldEffectRoot(World.world);
        PixelWorldSharedLayers.SetImages(ref layer, root, shader, sprites, order);
    }

    /// <summary>世界切换时归还自己的画层。</summary>
    internal void Clear()
    {
        Begin();
        Publish();
    }
}

/// <summary>共用粒子的寿命、速度和淡出。每组仍使用原来的数量上限。</summary>
internal sealed class MapEffectParticles(int order, int capacity)
{
    /// <summary>一格白色素材，颜色与尺寸由每粒参数决定。</summary>
    private static readonly PixelImage Spot = new(1, 1, new[] { new Rgba32(255, 255, 255) });
    /// <summary>本组仍然存活的粒子。</summary>
    private readonly List<Particle> particles = new(capacity);
    /// <summary>属于本组的同层画稿。</summary>
    private readonly MapSpriteEffects drawing = new(order);

    /// <summary>记录发射位置、速度、颜色与寿命。</summary>
    internal void Emit(Vector3 position, Color color, float size, float lifetime, Vector3 velocity)
    {
        if (particles.Count == capacity) return;
        particles.Add(new Particle(position, color, size, lifetime, velocity));
    }

    /// <summary>按原版速度推进粒子，在画面关闭时仍让余势自然消退。</summary>
    internal void Advance()
    {
        if (particles.Count == 0) return;
        float step = Time.deltaTime * Mathf.Max(.01f, Config.time_scale_asset.multiplier);
        int remaining = 0;
        for (int index = 0; index < particles.Count; index++)
        {
            Particle next = particles[index];
            next.Age += step;
            if (next.Age >= next.Lifetime) continue;
            particles[remaining++] = next;
        }
        particles.RemoveRange(remaining, particles.Count - remaining);
    }

    /// <summary>一并绘制可见粒子，保留原有淡出。</summary>
    internal void Publish(bool visible)
    {
        drawing.Begin();
        if (visible)
            foreach (Particle particle in particles)
            {
                Color tint = particle.Tint;
                tint.a *= 1f - particle.Age / particle.Lifetime;
                drawing.Add(Spot, particle.Origin + particle.Velocity * particle.Age,
                    Vector2.one * particle.Size, tint, Quaternion.identity);
            }
        drawing.Publish();
    }

    /// <summary>回收本世界的粒子及显示引用。</summary>
    internal void Clear()
    {
        particles.Clear();
        drawing.Clear();
    }

    /// <summary>一个粒子的发射资料和已经经过的时间。</summary>
    private struct Particle(Vector3 origin, Color tint, float size, float lifetime, Vector3 velocity)
    {
        internal readonly Vector3 Origin = origin, Velocity = velocity;
        internal readonly Color Tint = tint;
        internal readonly float Size = size, Lifetime = lifetime;
        internal float Age = 0f;
    }
}
