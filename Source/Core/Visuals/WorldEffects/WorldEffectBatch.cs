using System;
using System.Collections.Generic;
using PixelFx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>物件与空间画片共用的投影和远近次序。</summary>
internal static class WorldProjection
{
    /// <summary>只做数值运算。前两项是屏幕位置，末项是尚未压缩的场景深度。</summary>
    /// <param name="point">世界横纵位置和离地高度。</param>
    internal static Vector3 Project(Vector3 point) => new(point.x, point.y + point.z, point.y - point.z);

    /// <summary>从已经投影的原版精灵位置还原站立面。整身不是同一个深度。</summary>
    /// <param name="ground">脚下纵坐标。</param>
    /// <param name="screen">屏幕纵坐标。</param>
    internal static float Standing(float ground, float screen) => 2 * ground - screen;

    /// <summary>先从远到近，重合时依次按归属、部件和原笔顺。</summary>
    /// <param name="a">左侧片段。</param>
    /// <param name="b">右侧片段。</param>
    internal static int Compare((float depth, long owner, int part, int index) a,
        (float depth, long owner, int part, int index) b)
    {
        int order = b.depth.CompareTo(a.depth);
        if (order == 0) order = a.owner.CompareTo(b.owner);
        if (order == 0) order = a.part.CompareTo(b.part);
        return order == 0 ? a.index.CompareTo(b.index) : order;
    }
}

/// <summary>弧线等复合笔画可落在平面或真实空间。</summary>
internal interface IWorldStamp
{
    /// <summary>位置的第三项为离地高度。</summary>
    void Stamp(PixelImage image, Vector3 center, float width, Color color, float degrees);
}

/// <summary>按来源复用的画片集合。发布后只读，世界清场时撤销。没有独立的自动绘制副本。</summary>
internal sealed class WorldEffectBatch : IWorldStamp
{
    /// <summary>当前有内容的来源，只有主线程能发布。</summary>
    private static readonly List<WorldEffectBatch> sources = new();
    /// <summary>一个来源的画片保留原始坐标，直到相机取景。</summary>
    private readonly List<Piece> pieces = new();
    /// <summary>局部位置对应的场地原点。</summary>
    private Transform root;
    /// <summary>零为主图，洞天各自持有独立编号。</summary>
    private long space;
    /// <summary>是否已经提交到场景。</summary>
    private bool published;
    /// <summary>供手绘笔画复用。只在相机采样时转成共用网格。</summary>
    private PixelWorldCanvas canvas;
    /// <summary>与这些画片同场的模型，已由战斗镜头完成裁剪。</summary>
    internal SpatialNativeMeshView Geometry;

    /// <summary>把本界画布交给与贴图相同的深度和透明合成。</summary>
    internal void Paint(PixelWorldCanvas surface, Transform parent, long worldId)
    {
        Begin(parent, worldId);
        canvas = surface;
        Publish();
    }

    /// <summary>无主世界笔画按来源的先后次序落笔。</summary>
    public void Stamp(PixelImage image, Vector3 center, float width, Color color, float degrees = 0) =>
        Stamp(image, center, width, color, 0L, degrees);

    /// <summary>在给定的落脚位置竖起一幅画，宽度和旋转沿用原像素图。</summary>
    internal void Stamp(PixelImage image, Vector3 center, float width, Color color, long owner, float degrees = 0)
    {
        if (image == null || width <= 0 || color.a <= 0) return;
        Quaternion turn = Quaternion.AngleAxis(degrees, Vector3.down);
        Image(image, center, turn * Vector3.right * width,
            turn * Vector3.forward * (width * image.Height / image.Width), color, owner, pieces.Count);
    }

    /// <summary>原片及两条完整的空间轴。拆分长刃时不丢弃轴向高度差。</summary>
    private readonly struct Piece(PixelImage image, Vector3 center, Vector3 right, Vector3 up, Color tint,
        long owner, int part, bool additive)
    {
        internal readonly PixelImage Image = image;
        internal readonly Vector3 Center = center, Right = right, Up = up;
        internal readonly Color Tint = tint;
        internal readonly long Owner = owner;
        internal readonly int Part = part;
        internal readonly bool Additive = additive;
    }

    /// <summary>开始下一份画稿，调用者负责在同一更新内完成发布。</summary>
    /// <param name="parent">本界的实际根节点。</param>
    /// <param name="worldId">画稿所属世界。</param>
    internal void Begin(Transform parent, long worldId)
    {
        pieces.Clear();
        Geometry = null;
        canvas = null;
        root = parent;
        space = worldId;
    }

    /// <summary>按实物在场内的位置追加画片。中心和轴均未投影。</summary>
    /// <param name="image">原始像素图。</param>
    /// <param name="center">中心位置。</param>
    /// <param name="right">横向完整轴。</param>
    /// <param name="up">纵向完整轴。</param>
    /// <param name="tint">颜色与透明度。</param>
    /// <param name="owner">归属编号。</param>
    /// <param name="part">同一物件内的次序。</param>
    internal void Image(PixelImage image, Vector3 center, Vector3 right, Vector3 up, Color tint, long owner, int part)
    {
        if (image != null && tint.a > 0) pieces.Add(new Piece(image, center, right, up, tint, owner, part, false));
    }

    /// <summary>沿用现有形体的朝向和原版地势修正。调用者已筛过可见和空图。</summary>
    /// <param name="pose">带实物归属的空间快照。</param>
    internal void Append(in SpatialVisualMeshInstance pose)
    {
        pieces.Add(new Piece(pose.Model.Image, pose.Position - Vector3.forward * pose.NativeGround,
            pose.Rotation * (Vector3.right * pose.Scale.x), pose.Rotation * (Vector3.up * pose.Scale.y),
            pose.Tint, pose.DepthOwner.GetValueOrDefault(), pieces.Count, pose.Additive));
    }

    /// <summary>空稿及时撤下。各来源在相机处一起排序。</summary>
    internal void Publish()
    {
        if (root == null || canvas == null && Geometry == null && pieces.Count == 0) { Clear(); return; }
        if (!published) sources.Add(this);
        published = true;
    }

    /// <summary>退场时解除场地和素材引用。</summary>
    internal void Clear()
    {
        if (published) sources.Remove(this);
        published = false;
        Geometry = null;
        canvas = null;
        root = null;
        pieces.Clear();
    }

    /// <summary>换世界时断开当前所有生产者。</summary>
    internal static void ResetWorld()
    {
        while (sources.Count != 0) sources[sources.Count - 1].Clear();
    }

    /// <summary>每台游戏相机只保留一个网格。屏外和隐藏世界不参与本轮深度范围。</summary>
    internal sealed class View
    {
        /// <summary>已投影画片与稳定顺序。</summary>
        private readonly List<Piece> visible = new();
        private readonly List<(float depth, long owner, int part, int index)> order = new();
        private PixelWorldBatch batch;

        /// <summary>本相机本帧真正入镜的数量。</summary>
        internal int Count { get; private set; }
        /// <summary>同一画稿只上传一次，各绘制阶段共用深度变换。</summary>
        private Matrix4x4 matrix;
        /// <summary>同场可见的模型批次。</summary>
        private readonly List<SpatialNativeMeshView> models = new();

        /// <summary>变换原点、投影、取景，最后和场中实体共用同一深度范围。</summary>
        /// <param name="camera">原版世界镜头。</param>
        /// <param name="min">最近处。</param>
        /// <param name="max">最远处。</param>
        internal void Collect(Camera camera, ref float min, ref float max)
        {
            models.Clear();
            visible.Clear();
            order.Clear();
            Count = 0;
            if (sources.Count == 0 || World.world == null || camera != World.world.camera ||
                PixelWorldBatch.SupportedShader() == null) return;
            batch ??= new PixelWorldBatch(WorldVisualResources.LoadShader("Assets/Cultiway/Shaders/WorldDepth.shader"),
                "世界画片与笔画");
            batch.Begin();
            long focus = ModClass.I.SubWorldManager?.FocusedInstanceId ?? 0;
            Vector2 eye = camera.transform.position;
            var half = new Vector2(camera.aspect, 1) * camera.orthographicSize;
            Rect view = new(eye - half, half * 2);
            foreach (var source in sources)
            {
                if (source.space != focus || source.root == null || !source.root.gameObject.activeInHierarchy ||
                    (camera.cullingMask & (1 << source.root.gameObject.layer)) == 0) continue;
                Vector2 offset = source.root.position;
                if (source.canvas != null)
                {
                    source.canvas.SubmitWorld(batch, view, offset);
                    continue;
                }
                if (source.Geometry != null)
                {
                    Bounds bounds = source.Geometry.Bounds;
                    min = Mathf.Min(min, bounds.min.z);
                    max = Mathf.Max(max, bounds.max.z);
                    models.Add(source.Geometry);
                }
                foreach (var piece in source.pieces)
                {
                    var center = WorldProjection.Project(piece.Center + (Vector3)offset);
                    var right = WorldProjection.Project(piece.Right);
                    var up = WorldProjection.Project(piece.Up);
                    if (Mathf.Abs(center.x - eye.x) > half.x + (Mathf.Abs(right.x) + Mathf.Abs(up.x)) * .5f ||
                        Mathf.Abs(center.y - eye.y) > half.y + (Mathf.Abs(right.y) + Mathf.Abs(up.y)) * .5f) continue;
                    float extent = (Mathf.Abs(right.z) + Mathf.Abs(up.z)) * .5f;
                    min = Mathf.Min(min, center.z - extent);
                    max = Mathf.Max(max, center.z + extent);
                    order.Add((center.z, piece.Owner, piece.Part, visible.Count));
                    visible.Add(new Piece(piece.Image, center, right, up, piece.Tint, piece.Owner, piece.Part, piece.Additive));
                }
            }
            if (batch.Shapes > 0)
            {
                min = Mathf.Min(min, batch.Near);
                max = Mathf.Max(max, batch.Far);
            }
            order.Sort(static (a, b) => WorldProjection.Compare(a, b));
            foreach (var key in order)
            {
                var p = visible[key.index];
                batch.Image(p.Image, p.Center, p.Right, p.Up, p.Tint, p.Additive);
            }
            Count = batch.Shapes + models.Count;
        }

        /// <summary>实色核心按像素写入深度，透明边、空洞和光晕不会挡住后面的物件。</summary>
        internal void Draw(CommandBuffer commands, float scale, float bias)
        {
            if (Count == 0) return;
            PixelWorldSharedLayers.AddIndependentMesh(batch.Publish());
            matrix = Matrix4x4.TRS(Vector3.forward * bias, Quaternion.identity, new Vector3(1, 1, scale));
            if (batch.Shapes > 0) batch.DrawAt(commands, matrix, 0);
            foreach (var model in models) model.Submit(commands, matrix, 0);
        }

        /// <summary>透明像素与人物和形体共用透射率，光晕最后只叠加亮度。</summary>
        internal void Blend(CommandBuffer commands)
        {
            if (Count == 0) return;
            foreach (var model in models) model.Submit(commands, matrix, 2);
            if (batch.HasGlow) batch.DrawAt(commands, matrix, 2);
        }

        /// <summary>在透明累加目标已绑定时追加半透明画片。</summary>
        internal void Transmit(CommandBuffer commands)
        {
            if (Count == 0) return;
            if (batch.Shapes > 0) batch.DrawAt(commands, matrix, 1);
            foreach (var model in models) model.Submit(commands, matrix, 1);
        }

        /// <summary>场地卸载时释放相机资源。</summary>
        internal void Clear()
        {
            models.Clear();
            visible.Clear();
            order.Clear();
            Count = 0;
            batch?.Dispose();
            batch = null;
        }
    }
}
