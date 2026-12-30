using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>已经投影到原版地图的贴图和小粒子，保留原有的遮挡顺序。</summary>
internal sealed class MapSpriteEffects(int order, bool map = false, bool ground = false) : IWorldStamp
{
    /// <summary>可重复使用的同层画稿。</summary>
    private readonly List<SpatialVisualMeshInstance> sprites = new();
    /// <summary>有画稿时借用世界共用画层。</summary>
    private PixelWorldSharedLayers.Layer layer;

    /// <summary>只在确有离地笔画时借用空间批次。缩略图仍保持平面。</summary>
    private WorldEffectBatch space;
    private float lift;

    /// <summary>已投影的点按给定高度拆回地面与离地两项。每段结束时归零。</summary>
    internal void Elevate(float height) => lift = map ? 0 : height;

    void IWorldStamp.Stamp(PixelImage image, Vector3 center, float width, Color color, float degrees) =>
        Stamp(image, WorldProjection.Project(center), width, color, degrees);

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

    /// <summary>按画稿的宽高比例摆放，无需为每次闪动重新生成贴图。</summary>
    internal void Stamp(PixelImage image, Vector2 position, float width, Color tint, float degrees = 0f)
    {
        if (lift != 0)
        {
            if (space == null)
            {
                space = new WorldEffectBatch();
                BeginSpace();
            }
            space.Stamp(image, new Vector3(position.x, position.y - lift, lift), width, tint, degrees);
            return;
        }
        Add(image, position, new Vector2(width, width * image.Height / image.Width), tint,
            degrees == 0f ? Quaternion.identity : Quaternion.Euler(0f, 0f, degrees));
    }

    /// <summary>投影后的模型仍走原像素图所在画层，保留与人物、光流的先后顺序。</summary>
    internal void Stamp(Core.Visuals.Forms.FormTile tile, Vector2 position, float width, Color tint, float degrees)
    {
        sprites.Add(new SpatialVisualMeshInstance(tile.Quad, position, Quaternion.Euler(0, 0, degrees),
            new Vector3(width, width, 1), tint, additive: false));
    }

    /// <summary>清空这一帧的画稿，保留可以复用的画层。</summary>
    internal void Begin()
    {
        sprites.Clear();
        lift = 0;
        if (space != null) BeginSpace();
    }

    /// <summary>已包含场地偏移，只按当前世界筛选。</summary>
    private void BeginSpace() => space.Begin(PixelWorldCast.WorldEffectRoot(World.world),
        ModClass.I.SubWorldManager?.FocusedInstanceId ?? 0);

    /// <summary>把本帧画稿一次交给世界镜头。</summary>
    internal void Publish()
    {
        space?.Publish();
        Shader shader = sprites.Count == 0 ? null : PixelWorldBatch.SupportedShader();
        Transform root = shader == null ? null : PixelWorldCast.WorldEffectRoot(World.world);
        PixelWorldSharedLayers.SetImages(ref layer, root, shader, sprites, order, map, ground);
    }

    /// <summary>世界切换时归还自己的画层。</summary>
    internal void Clear()
    {
        space?.Clear();
        sprites.Clear();
        Publish();
    }
}
