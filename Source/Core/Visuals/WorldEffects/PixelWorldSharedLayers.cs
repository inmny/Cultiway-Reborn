using System.Collections.Generic;
using Cultiway.Const;
using UnityEngine;

namespace Cultiway.Core.Visuals.WorldEffects;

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
        /// <summary>局部网格由父变换定位，相机裁剪使用同一局部坐标。</summary>
        internal readonly Vector2 Origin;
        /// <summary>本帧落在人物前层的透明像素素材。</summary>
        internal readonly List<IReadOnlyList<SpatialVisualMeshInstance>> ImageGroups = new();
        internal bool Dirty = true;

        internal Layer((Transform Parent, string SortingLayer, int Order) key, Shader shader)
        {
            Key = key;
            if (key.Parent.TryGetComponent<PixelWorldOrigin>(out _)) Origin = key.Parent.position;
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
        Layer batch = FindOrCreate(root, shader, layer, order);
        batch.Canvases.Add(canvas);
        batch.Dirty = true;
        return batch;
    }

    /// <summary>让既有像素素材和招式笔画进入同一个前层。</summary>
    internal static void SetImages(ref Layer current, Transform root, Shader shader,
        IReadOnlyList<SpatialVisualMeshInstance> images, int order = ActorOverlayOrder, bool map = false, bool ground = false)
    {
        if (current != null && current.Key.Parent != root)
        {
            current.ImageGroups.Remove(images);
            ReleaseEmpty(current);
            current = null;
        }
        if (images.Count == 0 || shader == null)
        {
            if (current == null) return;
            current.ImageGroups.Remove(images);
            ReleaseEmpty(current);
            current = null;
            return;
        }
        if (current == null)
        {
            current = FindOrCreate(root, shader, map ? RenderSortingLayerNames.MapOverlay_6 :
                ground ? RenderSortingLayerNames.EffectsBack_3 : RenderSortingLayerNames.EffectsTop_5, order);
            current.ImageGroups.Add(images);
        }
        current.Dirty = true;
    }

    /// <summary>同一世界根、遮挡层和顺序只持有一个批次。</summary>
    private static Layer FindOrCreate(Transform root, Shader shader, string layer, int order)
    {
        if (Layers.Count == 0) Camera.onPreCull += Draw;
        var key = (root, layer, order);
        if (!Layers.TryGetValue(key, out Layer batch))
            Layers.Add(key, batch = new Layer(key, shader));
        return batch;
    }

    internal static void Leave(Layer layer, PixelWorldCanvas canvas)
    {
        layer.Canvases.Remove(canvas);
        ReleaseEmpty(layer);
    }

    /// <summary>素材和画布都退场后再释放画层。</summary>
    private static void ReleaseEmpty(Layer layer)
    {
        layer.Dirty = true;
        if (layer.Canvases.Count != 0 || layer.ImageGroups.Count != 0) return;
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
    internal static void Draw(Camera camera)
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
            var clip = new Rect(view.position - layer.Origin, view.size);
            layer.Batch.Begin();
            foreach (var group in layer.ImageGroups)
                foreach (SpatialVisualMeshInstance image in group)
                    PaintImage(layer.Batch, image, clip);
            foreach (PixelWorldCanvas canvas in layer.Canvases) canvas.Submit(layer.Batch, clip);
            meshBytes += layer.Batch.Publish();
            layer.Dirty = false;
        }
    }

    /// <summary>保留像素素材在地面、竖面或斜面上的朝向与原版投影。</summary>
    private static void PaintImage(PixelWorldBatch batch, in SpatialVisualMeshInstance pose, Rect view)
    {
        Vector2 right = Project(pose.Rotation * (Vector3.right * pose.Scale.x));
        Vector2 up = Project(pose.Rotation * (Vector3.up * pose.Scale.y));
        Vector2 center = Project(pose.Position) - new Vector2(0f, pose.NativeGround);
        Vector2 span = new(Mathf.Abs(right.x) + Mathf.Abs(up.x), Mathf.Abs(right.y) + Mathf.Abs(up.y));
        if (!view.Overlaps(new Rect(center - span * .5f, span))) return;
        if(pose.Model.Tile is { } tile)batch.Projected(tile,center,right,up,pose.Tint);
        else batch.Image(pose.Model.Image, center, right, up, pose.Tint, pose.Additive);
    }

    /// <summary>离地高度加到原版画面的纵向位置。</summary>
    private static Vector2 Project(Vector3 point) => WorldProjection.Project(point);
}
