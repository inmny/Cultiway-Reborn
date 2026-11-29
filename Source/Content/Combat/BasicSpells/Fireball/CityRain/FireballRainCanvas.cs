using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>同一个原版镜头的城区火雨共用显卡画层。</summary>
internal sealed class FireballRainCanvas : IDisposable
{
    internal const int Width = 832, Height = 480;
    private const float FullDensity = 8f;
    private static FireballRainCanvas current;
    private readonly Camera camera;
    private readonly List<Action> painters = new();
    private readonly FireballRainCloud cloud;
    private float lastHeight = -1f, lastAspect = -1f;
    private Vector2 lastCamera;
    private double lastTime = double.NaN;
    private bool changed;

    internal PixelWorldBatch GroundFx { get; }
    internal PixelWorldBatch FrontFx { get; }
    internal Vector2 Centre { get; private set; }
    internal float Density { get; private set; }
    internal Rect Bounds { get; private set; }

    private FireballRainCanvas(Transform root, Camera camera)
    {
        this.camera = camera;
        if (PixelWorldBatch.SupportedShader() is not { } shader) return;
        cloud = FireballRainCloud.Create(root);
        GroundFx = new PixelWorldBatch(root, shader, "城区火雨 · 显卡地面", RenderSortingLayerNames.Objects_4, -110);
        FrontFx = new PixelWorldBatch(root, shader, "城区火雨 · 显卡前景", RenderSortingLayerNames.EffectsTop_5, 1);
    }

    /// <summary>只登记当前施放的画法，实际着色在所有施放推进后统一完成。</summary>
    internal static FireballRainCanvas Join(Transform root, Camera camera, Action paint)
    {
        current ??= new FireballRainCanvas(root, camera);
        current.painters.Add(paint);
        current.changed = true;
        return current;
    }

    internal void Leave(Action paint)
    {
        changed |= painters.Remove(paint);
    }

    /// <summary>共用画面可以在暂停时跟随镜头；时间和镜头都静止时沿用成图。</summary>
    internal static void DrawFrame()
    {
        if (current == null) return;
        if (current.painters.Count == 0 || current.camera == null)
        {
            Clear();
            return;
        }
        current.Draw(World.world.getCurWorldTime());
    }

    private void Draw(double worldTime)
    {
        Vector2 eye = camera.transform.position;
        float halfHeight = camera.orthographicSize;
        float aspect = camera.aspect;
        if (GroundFx == null) return;
        if (!changed && lastTime == worldTime && lastCamera == eye &&
            lastHeight == halfHeight && lastAspect == aspect) return;

        long drawStart = FireballRainProfile.Stamp();
        if (changed || lastCamera != eye || lastHeight != halfHeight || lastAspect != aspect)
            Place(eye, halfHeight, aspect);
        changed = false;
        lastTime = worldTime;
        lastCamera = eye;
        lastHeight = halfHeight;
        lastAspect = aspect;
        GroundFx.Begin(Bounds, Density);
        FrontFx.Begin(Bounds, Density);
        cloud?.Begin();
        foreach (Action paint in painters) paint();
        FireballRainProfile.AddDrawing(drawStart);

        long uploadStart = FireballRainProfile.Stamp();
        int meshBytes = GroundFx.Publish() + FrontFx.Publish();
        cloud?.Publish(Density * .5f);
        FireballRainProfile.AddUpload(uploadStart, meshBytes);
    }

    /// <summary>按整像素对齐视野。拉远时逐级粗化，让画布数量和像素量保持固定。</summary>
    private void Place(Vector2 eye, float halfHeight, float aspect)
    {
        float fit = Mathf.Min((Width - 4f) / (2f * halfHeight * aspect), (Height - 4f) / (2f * halfHeight));
        Density = FullDensity / Mathf.Max(1f, Mathf.Pow(2f, Mathf.Ceil(Mathf.Log(FullDensity / fit, 2f))));
        Centre = new Vector2(Mathf.Round(eye.x * Density * .5f), Mathf.Round(eye.y * Density * .5f)) * (2f / Density);
        Vector2 span = new Vector2(Width, Height) / Density;
        Bounds = new Rect(Centre - span * .5f, span);
    }

    /// <summary>将整条火道和真实云口交给显卡。</summary>
    internal void QueueCloud(Vector2 start, Vector2 end, Vector2 axis, Vector4 motion, Vector3 heat,
        FireballCast.CityMeteor[] meteors)
    {
        cloud?.Add(start, end, axis, motion, heat, Bounds, meteors);
    }

    internal static void Clear()
    {
        current?.Dispose();
        current = null;
    }

    public void Dispose()
    {
        cloud?.Dispose();
        GroundFx?.Dispose();
        FrontFx?.Dispose();
    }
}
