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

/// <summary>按来源复用的画片集合。发布后只读，世界清场时撤销。没有独立的自动绘制副本。</summary>
internal sealed class WorldEffectBatch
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
            pose.Tint, pose.DepthOwner.Value, pieces.Count, pose.Additive));
    }

    /// <summary>空稿及时撤下。各来源在相机处一起排序。</summary>
    internal void Publish()
    {
        if (root == null || pieces.Count == 0) { Clear(); return; }
        if (!published) sources.Add(this);
        published = true;
    }

    /// <summary>退场时解除场地和素材引用。</summary>
    internal void Clear()
    {
        if (published) sources.Remove(this);
        published = false;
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
        internal int Count => order.Count;

        /// <summary>变换原点、投影、取景，最后和场中实体共用同一深度范围。</summary>
        /// <param name="camera">原版世界镜头。</param>
        /// <param name="min">最近处。</param>
        /// <param name="max">最远处。</param>
        internal void Collect(Camera camera, ref float min, ref float max)
        {
            visible.Clear();
            order.Clear();
            if (sources.Count == 0 || World.world == null || camera != World.world.camera ||
                PixelWorldBatch.SupportedShader() is not { } shader) return;
            long focus = ModClass.I.SubWorldManager?.FocusedInstanceId ?? 0;
            Vector2 eye = camera.transform.position;
            var half = new Vector2(camera.aspect, 1) * camera.orthographicSize;
            foreach (var source in sources)
            {
                if (source.space != focus || source.root == null || !source.root.gameObject.activeInHierarchy ||
                    (camera.cullingMask & (1 << source.root.gameObject.layer)) == 0) continue;
                Vector2 offset = source.root.position;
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
            if (Count == 0) return;
            batch ??= new PixelWorldBatch(shader, "世界画片·实体遮挡");
            order.Sort(static (a, b) => WorldProjection.Compare(a, b));
        }

        /// <summary>只读已写好的实体深度。透明边、空洞和余光不向后方物件写入硬遮挡。</summary>
        /// <param name="commands">本次相机命令。</param>
        /// <param name="scale">实体深度倍率。</param>
        /// <param name="bias">实体深度偏移。</param>
        internal void Draw(CommandBuffer commands, float scale, float bias)
        {
            if (Count == 0) return;
            batch.Begin();
            foreach (var key in order)
            {
                var p = visible[key.index];
                batch.Image(p.Image, p.Center, p.Right, p.Up, p.Tint, p.Additive);
            }
            PixelWorldSharedLayers.AddIndependentMesh(batch.Publish());
            batch.DrawAt(commands, Matrix4x4.TRS(Vector3.forward * bias, Quaternion.identity, new Vector3(1, 1, scale)));
        }

        /// <summary>场地卸载时释放相机资源。</summary>
        internal void Clear()
        {
            visible.Clear();
            order.Clear();
            batch?.Dispose();
            batch = null;
        }
    }
}
