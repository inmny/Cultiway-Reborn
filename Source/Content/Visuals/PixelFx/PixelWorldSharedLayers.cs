using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>同一地图上相同排序位置的效果共用一次显卡提交。</summary>
internal static class PixelWorldSharedLayers
{
    /// <summary>位于原版角色上方的普通效果顺序。</summary>
    internal const int ActorOverlayOrder = 1;

    /// <summary>一个批次保留原版排序层和顺序，成员退场时清掉对应画面。</summary>
    internal sealed class Layer
    {
        internal readonly (Transform Parent, string SortingLayer, int Order) Key;
        internal readonly List<PixelWorldCanvas> Canvases = new();
        internal readonly PixelWorldBatch Batch;
        internal bool Dirty = true;

        internal Layer((Transform Parent, string SortingLayer, int Order) key, Shader shader)
        {
            Key = key;
            Batch = new PixelWorldBatch(key.Parent, shader, $"特效共用画层 · {key.SortingLayer} {key.Order}",
                key.SortingLayer, key.Order);
        }
    }

    private static readonly Dictionary<(Transform Parent, string SortingLayer, int Order), Layer> Layers = new();
    private static Rect previousView;
    private static int sampledFrame = -1;
    private static int meshBytes, independentLayers;

    /// <summary>汇总当帧传给 Unity 的数据量。</summary>
    internal static (int BatchCount, int MeshBytes) Submission
    {
        get
        {
            return Time.frameCount - sampledFrame <= 1
                ? (Layers.Count + independentLayers, meshBytes)
                : (Layers.Count, 0);
        }
    }

    internal static Layer Join(PixelWorldCanvas canvas, Transform root, Shader shader, string layer, int order)
    {
        if (Layers.Count == 0) Camera.onPreCull += Draw;
        var key = (root, layer, order);
        if (!Layers.TryGetValue(key, out Layer batch))
            Layers.Add(key, batch = new Layer(key, shader));
        batch.Canvases.Add(canvas);
        batch.Dirty = true;
        return batch;
    }

    internal static void Leave(Layer layer, PixelWorldCanvas canvas)
    {
        layer.Canvases.Remove(canvas);
        layer.Dirty = true;
        if (layer.Canvases.Count != 0) return;
        Layers.Remove(layer.Key);
        layer.Batch.Dispose();
        if (Layers.Count == 0) Camera.onPreCull -= Draw;
    }

    /// <summary>带原版物件排序深度的显卡画层单独计入本帧提交。</summary>
    internal static void AddIndependentMesh(int count)
    {
        SampleFrame();
        if (count <= 0) return;
        independentLayers++;
        meshBytes += count;
    }

    private static void SampleFrame()
    {
        if (sampledFrame == Time.frameCount) return;
        sampledFrame = Time.frameCount;
        meshBytes = independentLayers = 0;
    }

    /// <summary>游戏镜头开始绘制前，只提交可见且发生过变化的画层。</summary>
    private static void Draw(Camera camera)
    {
        if (World.world == null || camera != World.world.camera) return;
        SampleFrame();
        Vector2 centre = camera.transform.position;
        Vector2 reach = camera.orthographicSize * new Vector2(camera.aspect, 1f);
        Rect view = new(centre - reach, reach * 2f);
        bool moved = view != previousView;
        previousView = view;
        foreach (Layer layer in Layers.Values)
        {
            if (layer.Key.Parent == null || !layer.Key.Parent.gameObject.activeInHierarchy) continue;
            if (!moved && !layer.Dirty) continue;
            layer.Batch.Begin();
            foreach (PixelWorldCanvas canvas in layer.Canvases) canvas.Submit(layer.Batch, view);
            meshBytes += layer.Batch.Publish();
            layer.Dirty = false;
        }
    }
}
