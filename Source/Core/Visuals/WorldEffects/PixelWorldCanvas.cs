using System;
using System.Collections.Generic;
using Cultiway.Const;
using PixelFx;
using UnityEngine;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>本地坐标画稿的原点。只有显式挂载的画稿使用此变换，地图画布照常使用世界坐标。</summary>
internal sealed class PixelWorldOrigin : MonoBehaviour
{
    /// <summary>当前画布所属洞天。</summary>
    internal long Space;
}

/// <summary>保留画师的像素坐标。形状和着色规则直接交给显卡。</summary>
internal sealed class PixelWorldCanvas : IDisposable, IPixelWorldMarks
{
    internal const int Width = 224, Height = 128;
    private enum Mark { Box, Disc, Polygon, Lightning, LightningTrace, DistrictFront, PillarGlow, Copper, Dune,
        FireCore, FireLight, MeteorImpact, SunGround, SunVolume, Storm, WaterCurrent, SpellInk, Landscape, Picture }
    private readonly struct Stroke(Mark kind, Vector4 shape, string color, float alpha, Vector4 state = default,
        Vector4 detail = default, Rect bounds = default, int dataStart = 0, int dataCount = 0)
    {
        internal readonly Mark Kind = kind;
        internal readonly Vector4 Shape = shape;
        internal readonly string Color = color;
        internal readonly float Alpha = alpha;
        internal readonly Vector4 State = state, Detail = detail;
        internal readonly Rect Bounds = bounds;
        internal readonly int DataStart = dataStart, DataCount = dataCount;
    }

    private static readonly Dictionary<string, Color32> Colors = new();
    private readonly int width, height;
    private readonly float density;
    private readonly PixelWorldSharedLayers.Layer shared;
    private readonly PixelPreviewViewport preview;
    internal bool IsPreview => preview != null;
    /// <summary>只为空间画布记录发生变化的落脚线，普通画布及演武不分配。</summary>
    private readonly List<(int start, WorldPlane plane, float spacing)> planes;
    private readonly WorldEffectBatch scene;
    private readonly Transform parent;
    private readonly long space;
    /// <summary>既有局部画布默认按放置支点立起，跨场地的大画布由各笔单独指定。</summary>
    private readonly bool centered;
    /// <summary>局部画布以支点两侧区分近景和背面。原版物件层从法术地面层往下保持贴地。</summary>
    private readonly float side;
    internal const int GroundOrder = -90;
    private readonly PixelWorldBatch independent;

    /// <summary>后续笔画使用这条落脚线。连续换位只保留最后一次。</summary>
    /// <param name="plane">外部物体仍按这个面判断远近。</param>
    /// <param name="strokesInLayer">同一幅复合画的笔数。只在极薄的范围内保持笔顺，避免底色盖住笔锋。</param>
    internal void Bind(WorldPlane plane, int strokesInLayer = 0)
    {
        if (planes == null) return;
        float spacing = strokesInLayer > 1 ? .032f / strokesInLayer : 0;
        if (planes.Count > 0 && planes[planes.Count - 1].start == strokes.Count)
            planes[planes.Count - 1] = (strokes.Count, plane, spacing);
        else planes.Add((strokes.Count, plane, spacing));
    }

    /// <summary>当前画布按局部坐标裁剪，落笔时统一变换到地图坐标。</summary>
    internal void SubmitWorld(PixelWorldBatch batch, Rect view, Vector2 offset)
    {
        batch.SpaceOffset = offset;
        batch.Plane = centered ? WorldPlane.Upright(centre.y + side) : WorldPlane.Floor;
        Submit(batch, new Rect(view.position - offset, view.size));
        batch.Plane = default;
        batch.SpaceOffset = default;
    }
    private readonly Material nativeMaterial;
    private readonly List<Stroke> strokes = new();
    /// <summary>部件图只保存引用，像素由同一批画布合并上传。</summary>
    private List<PixelImage> pictures;
    private readonly List<Vector2> points = new();
    private readonly List<Vector2> cutData = new();
    private Vector2 centre, scale = Vector2.one;
    private PixelImage background;
    /// <summary>本帧需要贴地绘制的实体。位置使用世界坐标，不跟随高空画稿的纵向偏移。</summary>
    private List<PixelShadow> shadows;
    private bool mirror, visible;
    private Vector4 sandAxis;
    private Vector2 sandOrigin;
    private float sandDensity;
    private Vector4 cut;
    private int cutThrough = -1;
    private Vector2 wallOrigin, wallOffset;
    private IReadOnlyList<Vector2Int> walls;
    private Vector2[] stormOutlets;
    private float[] stormLights;

    /// <summary>普通画布共用画层，按原版物件深度排序的画布保留自己的支点。</summary>
    /// <param name="parent">画布所属的世界节点。</param>
    /// <param name="name">独立画布的显示名。</param>
    /// <param name="layer">原版绘制层。</param>
    /// <param name="order">在该层里的先后顺序。</param>
    /// <param name="width">画布宽度，以像素计。</param>
    /// <param name="height">画布高度，以像素计。</param>
    /// <param name="pixelsPerTile">一格世界对应的画布像素数。</param>
    /// <param name="material">独立画布用于取得昼夜色的材质。</param>
    /// <param name="spatial">画笔是否提供空间落脚线。</param>
    internal PixelWorldCanvas(Transform parent, string name, string layer, int order,
        int width = Width, int height = Height, float pixelsPerTile = 8f, Material material = null, bool spatial = false)
    {
        this.width = width;
        this.height = height;
        density = pixelsPerTile;
        if (parent != null && !parent.gameObject.activeInHierarchy && (preview = parent.GetComponentInParent<PixelPreviewViewport>(true)) != null)
        {
            preview.Attach(this, layer, order);
            return;
        }
        if (PixelWorldBatch.SupportedShader() is not { } shader) return;
        bool rear = layer == RenderSortingLayerNames.Objects_4 && order > GroundOrder;
        centered = !spatial && material == null && (layer == RenderSortingLayerNames.EffectsTop_5 || rear);
        side = rear ? .02f : -.02f;
        if (spatial || centered)
        {
            this.parent = parent;
            space = parent.GetComponentInParent<PixelWorldOrigin>(true)?.Space ?? 0;
            scene = new WorldEffectBatch();
            planes = new();
        }
        else if (material == null) shared = PixelWorldSharedLayers.Join(this, parent, shader, layer, order);
        else
        {
            nativeMaterial = material;
            independent = new PixelWorldBatch(parent, shader, name, layer, order);
        }
    }

    /// <summary>以实际世界尺寸选择画稿采样密度。纹理用细分后的像素，细屑可继续用原始像素。</summary>
    internal static PixelWorldCanvas ForExtent(Transform root, string name, string layer, int order,
        int side, int density, float extent, out int detail)
    {
        detail = Mathf.Clamp(Mathf.CeilToInt(extent), 1, 8);
        return new PixelWorldCanvas(root, name, layer, order, side * detail, side * detail, density);
    }

    /// <summary>将画布中心固定在本次实际施放的地图位置。</summary>
    internal void Place(Vector2 center, bool mirror)
    {
        if (centre == center && this.mirror == mirror) return;
        centre = center;
        this.mirror = mirror;
        if (shared != null) shared.Dirty = true;
        else independent?.Place(center, nativeMaterial.color);
    }

    /// <summary>以画布中心改变地图中的真实绘制尺寸。</summary>
    internal void SetWorldScale(float size) => SetWorldScale(size, size);

    /// <summary>分别设置横向范围与离地画层的纵向大小。</summary>
    internal void SetWorldScale(float widthScale, float heightScale)
    {
        Vector2 next = new(widthScale, heightScale);
        if (scale == next) return;
        scale = next;
        if (shared != null) shared.Dirty = true;
    }

    /// <summary>开始一帧，清空形状与裁边。</summary>
    internal void Clear()
    {
        background = null;
        shadows?.Clear();
        strokes.Clear();
        pictures?.Clear();
        planes?.Clear();
        points.Clear();
        sandDensity = 0f;
        cut = default;
        walls = null;
        cutData.Clear();
        cutThrough = -1;
    }

    /// <summary>为独立场地或主世界借用同一排序的地影层。</summary>
    internal static PixelWorldCanvas ShadowPlane(Transform root, Rect bounds)
    {
        var plane = new PixelWorldCanvas(root, "战斗地影", RenderSortingLayerNames.Objects_4, -120,
            Mathf.CeilToInt(bounds.width), Mathf.CeilToInt(bounds.height), 1f);
        plane.Place(bounds.center, false);
        return plane;
    }

    /// <summary>无投影的帧只在从有到无时通知共用画层。</summary>
    internal void PublishShadows()
    {
        if (shadows is { Count: > 0 }) Publish();
        else Hide();
    }

    /// <summary>在地面画层上投影当前形体，尺寸均为世界格中的半径。</summary>
    internal void Shadow(Vector3 centre, float halfLength, float halfWidth, float strength = 1f,
        Vector2 direction = default, PixelShadow.Outline outline = PixelShadow.Outline.Round)
    {
        if (!Config.shadows_active || strength <= .01f || halfLength <= .01f || halfWidth <= .01f) return;
        (shadows ??= new List<PixelShadow>()).Add(new PixelShadow(centre, direction, halfLength, halfWidth, strength, outline));
    }

    /// <summary>把定向包围体内接椭球的三根半轴投到地面，求投影椭圆的两条主轴。</summary>
    internal void ShadowModel(Vector3 centre, Vector2 x, Vector2 y, Vector2 z, float strength)
    {
        float xx = x.x * x.x + y.x * y.x + z.x * z.x;
        float yy = x.y * x.y + y.y * y.y + z.y * z.y;
        float xy = x.x * x.y + y.x * y.y + z.x * z.y;
        float difference = Mathf.Sqrt((xx - yy) * (xx - yy) + 4f * xy * xy);
        float length = Mathf.Sqrt((xx + yy + difference) * .5f);
        float width = Mathf.Sqrt(Mathf.Max(0f, (xx + yy - difference) * .5f));
        Vector2 axis = xx >= yy ? new Vector2(xx - yy + difference, 2f * xy) : new Vector2(2f * xy, yy - xx + difference);
        Shadow(centre, length, Mathf.Max(width, Mathf.Min(.07f, length * .35f)), strength, axis);
    }

    /// <summary>从真实首尾的平面分量取得方向和长度。竖直指地时只剩端面。</summary>
    internal void ShadowEdge(Vector3 start, Vector3 end, float halfWidth, float strength = 1f, bool blade = false)
    {
        Vector2 axis = end - start;
        float span = axis.magnitude;
        var centre = (start + end) * .5f;
        if (span < halfWidth * 2f) Shadow(centre, halfWidth, halfWidth * .7f, strength);
        else Shadow(centre, span * .5f, halfWidth, strength, axis,
            blade ? PixelShadow.Outline.Blade : PixelShadow.Outline.Shaft);
    }

    /// <summary>整张画布共用一幅像素底稿，前景仍可追加实时绘制的形状。</summary>
    internal void Clear(PixelImage image)
    {
        Clear();
        background = image;
    }

    /// <summary>将分件画稿保留在笔画原处。位置和尺寸均按当前画布的像素计。</summary>
    internal void Picture(PixelImage image, Vector2 center, Vector2 span, float radians, float alpha, float footOffset = 0)
    {
        pictures ??= new();
        strokes.Add(new Stroke(Mark.Picture, new Vector4(center.x, center.y, span.x, span.y), null, alpha,
            new Vector4(Mathf.Cos(radians), Mathf.Sin(radians), footOffset), dataStart: pictures.Count));
        pictures.Add(image);
    }

    /// <summary>沿现有像素轮廓安装纵向部件。画布纵轴向下，部件正面朝上。</summary>
    internal void Between(PixelImage image, Vector2 start, Vector2 end, float span, float alpha)
    {
        Vector2 d = end - start;
        if (alpha <= .01f || d.sqrMagnitude < .25f || Mathf.Abs(span) < .25f) return;
        Picture(image, (start + end) * .5f, new Vector2(span, d.magnitude),
            Mathf.Atan2(-d.x, -d.y), alpha);
    }

    /// <summary>提交这一帧的画面。</summary>
    internal IReadOnlyList<PixelDraw> Figures;

    /// <summary>将按另一密度起稿的几何轮廓换算到本画布。只在本帧全部落笔后调用一次。</summary>
    /// <param name="unitsPerTile">画稿中一格使用的长度。专用着色笔由调用者按实际画布像素提交。</param>
    internal void PublishGeometry(float unitsPerTile)
    {
        float k = density / unitsPerTile;
        for (int n = 0; n < points.Count; n++) points[n] *= k;
        for (int n = 0; n < strokes.Count; n++)
        {
            var stroke = strokes[n];
            switch (stroke.Kind)
            {
                case Mark.Disc:
                case Mark.Box:
                    strokes[n] = new Stroke(stroke.Kind, stroke.Shape * k, stroke.Color, stroke.Alpha);
                    break;
                case Mark.Lightning:
                case Mark.LightningTrace:
                    var state = stroke.State;
                    state.x *= k;
                    state.y *= k;
                    var detail = stroke.Detail;
                    detail.y *= k;
                    strokes[n] = new Stroke(stroke.Kind, stroke.Shape * k, stroke.Color, stroke.Alpha, state, detail);
                    break;
            }
        }
        Publish();
    }

    internal void Publish()
    {
        visible = true;
        if (scene != null)
        {
            if (background == null && strokes.Count == 0 && !(Figures?.Count > 0)) scene.Clear();
            else scene.Paint(this, parent, space);
            return;
        }
        if (shared != null)
        {
            shared.Dirty = true;
            return;
        }
        if (independent == null) return;
        Vector2 span = Vector2.Scale(new Vector2(width, height), scale) / density;
        var bounds = new Rect(span * -.5f, span);
        independent.Place(centre, nativeMaterial.color);
        independent.Begin();
        Submit(independent, bounds, Vector2.zero);
        PixelWorldSharedLayers.AddIndependentMesh(independent.Publish(
            new Bounds(Vector3.zero, new Vector3(span.x, span.y, .01f))));
    }

    /// <summary>让暂时用不到的画布退出画面，稍后可以复用。</summary>
    internal void Hide()
    {
        if (!visible) return;
        visible = false;
        scene?.Clear();
        if (shared != null) shared.Dirty = true;
        else independent?.Hide();
    }

    /// <summary>同一画层的画稿按登记顺序提交并保留各自的像素网。</summary>
    internal void Submit(PixelWorldBatch batch, Rect view) => Submit(batch, view, centre);

    /// <summary>共用层使用地图坐标，独立层使用相对于原版支点的坐标。</summary>
    private void Submit(PixelWorldBatch batch, Rect view, Vector2 origin)
    {
        if (!visible) return;
        Vector2 pixels = new(width, height);
        Vector2 span = Vector2.Scale(pixels, scale) / density;
        if (!batch.SetCanvas(new Rect(origin - span * .5f, span), pixels, mirror, view)) return;
        if (shadows != null)
            foreach (var shadow in shadows) shadow.Submit(batch, view, origin - centre);
        if (Figures != null)
        {
            Vector3 Project(System.Numerics.Vector3 v) => new(v.X, v.Y + .83f * v.Z, scene == null ? 0 : v.Y - .83f * v.Z);
            foreach (var image in Figures)
            {
                var tint = image.Tint;
                if (tint.A == 0 || image.Image == null) continue;
                batch.Image(image.Image, Project(image.Position) + (Vector3)(origin - centre), Project(image.Right),
                    Project(image.Up), new Color32(tint.R, tint.G, tint.B, tint.A), image.Light);
            }
        }
        if (background != null)
        {
            // 整幅底纹也可能是立起的火柱或法体，不能把它压回零深度。
            WorldPlane plane = planes is { Count: > 0 } && planes[0].start == 0 ? planes[0].plane : batch.Plane;
            Vector3 center = plane.Point(origin);
            Vector3 up = plane.Point(origin + Vector2.up * span.y) - center;
            batch.Image(background, center, Vector3.right * (mirror ? -span.x : span.x), up, Color.white, false);
        }
        batch.SetSandTint(sandAxis, sandOrigin, sandDensity);
        batch.SetCut(cut, wallOrigin, walls, cutData, wallOffset);
        static Vector2 AbsAxis(Vector2 axis) => new(Mathf.Abs(axis.x), Mathf.Abs(axis.y));
        int planeIndex = 0;
        for (int index = 0; index < strokes.Count; index++)
        {
            if (planes != null)
            {
                if (planeIndex < planes.Count && planes[planeIndex].start == index)
                    batch.Plane = planes[planeIndex++].plane;
                else if (planeIndex > 0)
                {
                    var layer = planes[planeIndex - 1];
                    if (layer.spacing > 0)
                        batch.Plane = layer.plane.Closer((index - layer.start) * layer.spacing);
                }
            }
            if (index == cutThrough) batch.SetCut(default, default, null, cutData);
            Stroke stroke = strokes[index];
            Vector4 shape = stroke.Shape;
            switch (stroke.Kind)
            {
                case Mark.Picture:
                {
                    Vector2 direction = stroke.State;
                    Vector2 step = new((mirror ? -1 : 1) * scale.x / density, scale.y / density);
                    Vector2 point = origin + Vector2.Scale(new Vector2(shape.x - width * .5f, height * .5f - shape.y), step);
                    Vector2 across = Vector2.Scale(direction * shape.z, step);
                    Vector2 along = Vector2.Scale(Vector2.Perpendicular(direction) * shape.w, step);
                    Vector2 half = (AbsAxis(across) + AbsAxis(along)) * .5f;
                    if (!view.Overlaps(new Rect(point - half, 2 * half))) break;
                    // 局部部件各有自己的落脚点。只平移本笔的深度面，保持同幅画的像素投影。
                    WorldPlane face = stroke.State.z == 0 || !batch.Plane.Active
                        ? batch.Plane : batch.Plane.Closer(-stroke.State.z);
                    Vector3 anchor = face.Point(point);
                    batch.Image(pictures[stroke.DataStart], anchor, face.Point(point + across) - anchor,
                        face.Point(point + along) - anchor, new Color(1, 1, 1, stroke.Alpha), false);
                    break;
                }
                case Mark.Box:
                    batch.Box(shape.x, shape.y, shape.z, shape.w, stroke.Color, stroke.Alpha);
                    break;
                case Mark.Disc:
                    batch.Disc(new Vector2(shape.x, shape.y), shape.z, shape.w, stroke.Color, stroke.Alpha);
                    break;
                case Mark.Polygon:
                    batch.Poly(stroke.Color, stroke.Alpha, points, (int)shape.x, (int)shape.y);
                    break;
                case Mark.Lightning:
                case Mark.LightningTrace:
                    batch.Lightning(shape, stroke.State, stroke.Detail, stroke.Kind == Mark.LightningTrace);
                    break;
                case Mark.DistrictFront:
                    batch.DistrictFront(shape, stroke.State, stroke.Detail);
                    break;
                case Mark.PillarGlow:
                    batch.PillarGlow(shape, stroke.Alpha, stroke.State.x);
                    break;
                case Mark.Copper:
                    batch.Copper(shape, stroke.State, stroke.Detail, points, (int)stroke.Alpha);
                    break;
                case Mark.Dune:
                    batch.Dune(shape, stroke.State, stroke.Detail, points, (int)stroke.Alpha, height);
                    break;
                case Mark.FireCore:
                    batch.Core(new Vector2(shape.x, shape.y), new Vector2(shape.z, shape.w), stroke.State.x,
                        stroke.State.y, stroke.State.z, stroke.Alpha, (int)stroke.Detail.x, stroke.State.w);
                    break;
                case Mark.FireLight:
                    batch.GroundFlash(new Vector2(shape.x, shape.y), new Vector2(shape.z, shape.w), stroke.State.x,
                        stroke.State.y, stroke.State.z, stroke.Detail.x, (int)stroke.State.w, stroke.Detail.y,
                        stroke.Detail.z > 0f);
                    break;
                case Mark.MeteorImpact:
                    batch.Impact(new Vector2(shape.x, shape.y), new Vector2(shape.z, shape.w), stroke.State.x,
                        stroke.State.y, stroke.State.z, (int)stroke.State.w, stroke.Detail.x > 0f);
                    break;
                case Mark.SunGround:
                case Mark.SunVolume:
                    batch.Sun(shape, stroke.State, stroke.Kind == Mark.SunVolume);
                    break;
                case Mark.Storm:
                    batch.Storm(shape, stroke.State, stormOutlets, stormLights, width, height, density);
                    break;
                case Mark.WaterCurrent:
                    batch.WaterCurrent(shape, stroke.State);
                    break;
                case Mark.Landscape:
                    batch.Landscape(shape, stroke.State, stroke.Color, stroke.Alpha);
                    break;
                case Mark.SpellInk:
                    batch.SpellInk((PixelSpellInk)stroke.Alpha, stroke.Bounds, shape, stroke.State, stroke.Detail,
                        points, stroke.DataStart, stroke.DataCount);
                    break;
            }
        }
    }

    /// <summary>提交局部着色范围和参数。</summary>
    internal void SpellInk(PixelSpellInk ink, Rect bounds, Vector4 anchor, Vector4 state, Vector4 palette = default,
        IReadOnlyList<Vector2> data = null)
    {
        strokes.Add(new Stroke(Mark.SpellInk, anchor, null, (float)ink, state, palette, bounds,
            points.Count, data?.Count ?? 0));
        if (data != null)
            foreach (Vector2 value in data) points.Add(value);
    }

    /// <summary>在一个数值中保存三项八位颜色，交给显卡解开。</summary>
    internal static float PackRgb(Color32 color) => color.r | color.g << 8 | color.b << 16;

    /// <summary>把一粒已经定好位置的碎屑作为单独的小形状提交。</summary>
    internal void Particle(int column, int row, uint color) =>
        SpellInk(PixelSpellInk.Particle, new Rect(column, row, 1, 1),
            new Vector4(color & 255u, (color >> 8) & 255u, (color >> 16) & 255u, color >> 24), default);

    /// <summary>把遮挡位压到参数表里，每个数可准确记录二十四个位置。</summary>
    internal static void PackMask(bool[] visible, Vector2[] output, int offset = 0)
    {
        for (int start = 0; start < visible.Length; start += 48)
        {
            int low = 0, high = 0;
            for (int bit = 0; bit < 24; bit++)
            {
                if (start + bit < visible.Length && visible[start + bit]) low |= 1 << bit;
                if (start + 24 + bit < visible.Length && visible[start + 24 + bit]) high |= 1 << bit;
            }
            output[offset + start / 48] = new Vector2(low, high);
        }
    }

    /// <summary>让余火和放电共用实际结算地格，格内裁边由显卡计算。</summary>
    internal void CutHazardTiles(int columns, int rows, bool[] active)
    {
        cutData.Clear();
        cutData.Add(new Vector2(columns, rows));
        cutData.Add(new Vector2(density, height));
        for (int start = 0; start < active.Length; start += 48)
        {
            int low = 0, high = 0;
            for (int bit = 0; bit < 24; bit++)
            {
                if (start + bit < active.Length && active[start + bit]) low |= 1 << bit;
                if (start + 24 + bit < active.Length && active[start + 24 + bit]) high |= 1 << bit;
            }
            cutData.Add(new Vector2(low, high));
        }
        cut = new Vector4(0f, 0f, 0f, PixelWorldBatch.GroundHazardGrid);
    }

    /// <summary>整张画布使用同一道裁边，已经提交的图形也受影响。</summary>
    internal void Cut(Vector4 edge)
    {
        cut = edge;
    }

    /// <summary>显卡从真实出手点和实墙格求遮挡。</summary>
    internal void CutBehindWalls(Vector2 start, IReadOnlyList<Vector2Int> blockers,
        Vector2 projection = default, bool currentStrokesOnly = false)
    {
        wallOrigin = start + projection;
        wallOffset = projection;
        walls = blockers;
        if (currentStrokesOnly) cutThrough = strokes.Count;
    }

    /// <summary>提交实际碰撞遮挡的可见位。以后的描边和接触火花仍按自己的位置绘制。</summary>
    internal void CutVisibility(RectInt bounds, Func<Vector2, bool> isVisible)
    {
        if (bounds.width <= 0 || bounds.height <= 0) return;
        cutData.Clear();
        cutData.Add(new Vector2(bounds.xMin, bounds.yMin));
        cutData.Add(new Vector2(bounds.width, bounds.height));
        int low = 0, high = 0, index = 0;
        for (int row = bounds.yMin; row < bounds.yMax; row++)
        for (int column = bounds.xMin; column < bounds.xMax; column++, index++)
        {
            int bit = index % 48;
            if (isVisible(new Vector2(column + .5f, row + .5f)))
            {
                if (bit < 24) low |= 1 << bit;
                else high |= 1 << (bit - 24);
            }
            if (bit != 47) continue;
            cutData.Add(new Vector2(low, high));
            low = high = 0;
        }
        if (index % 48 != 0) cutData.Add(new Vector2(low, high));
        cut = new Vector4(0f, 0f, 0f, -4f);
        cutThrough = strokes.Count;
    }

    /// <summary>每个世界格只检查一次通行许可，显卡根据像素对应的世界格裁切。</summary>
    internal void CutTiles(Vector2 mapCentre, Func<Vector2, bool> isOpen, Vector2 forward = default,
        float stop = float.PositiveInfinity)
    {
        Vector2 half = new Vector2(width, height) * (.5f / density);
        Vector2 lower = mapCentre - half, upper = mapCentre + half;
        int left = Mathf.FloorToInt(lower.x), bottom = Mathf.FloorToInt(lower.y);
        int right = Mathf.CeilToInt(upper.x), top = Mathf.CeilToInt(upper.y);
        cutData.Clear();
        cutData.Add(new Vector2(density, height));
        cutData.Add(lower);
        cutData.Add(new Vector2(left, bottom));
        cutData.Add(new Vector2(right - left, stop));
        cutData.Add(forward);
        cutData.Add(half);
        int index = 0;
        for (int row = bottom; row < top; row++)
        for (int column = left; column < right; column++, index++)
        {
            float open = isOpen(new Vector2(column + .5f, row + .5f)) ? 1f : 0f;
            if (index % 2 == 0) cutData.Add(new Vector2(open, 0f));
            else cutData[cutData.Count - 1] = new Vector2(cutData[cutData.Count - 1].x, open);
        }
        cut = new Vector4(0f, 0f, 0f, -2f);
    }

    /// <summary>在画稿覆盖的地图矩形内裁掉无效地块，给四周预留一格空边。</summary>
    internal void CutGroundCells(RectInt bounds, Vector2 lower, Func<Vector2Int, bool> covers)
    {
        cutData.Clear();
        cutData.Add(new Vector2(density, height));
        cutData.Add(lower);
        cutData.Add(new Vector2(bounds.xMin, bounds.yMin));
        cutData.Add(new Vector2(bounds.width, float.PositiveInfinity));
        cutData.Add(Vector2.zero);
        cutData.Add(Vector2.zero);
        int index = 0;
        for (int row = bounds.yMin; row < bounds.yMax; row++)
        for (int column = bounds.xMin; column < bounds.xMax; column++, index++)
        {
            float open = covers(new Vector2Int(column, row)) ? 1f : 0f;
            if (index % 2 == 0) cutData.Add(new Vector2(open, 0f));
            else cutData[cutData.Count - 1] = new Vector2(cutData[cutData.Count - 1].x, open);
        }
        cut = new Vector4(0f, 0f, 0f, -2f);
    }

    public void Box(float x, float y, float width, float height, string color, float alpha = 1f) =>
        Draw(new Stroke(Mark.Box, new Vector4(x, y, width, height), color, alpha));

    public void Disc(Vector2 at, float radiusX, float radiusY, string color, float alpha) =>
        Draw(new Stroke(Mark.Disc, new Vector4(at.x, at.y, radiusX, radiusY), color, alpha));

    /// <summary>登记要交给共用着色器的云雾、水流或门光。</summary>
    internal void Landscape(Vector2 at, Vector2 reach, float time, int kind, float phase, string color, float opacity) =>
        Draw(new Stroke(Mark.Landscape, new Vector4(at.x, at.y, reach.x, reach.y), color, opacity,
            new Vector4(time, kind, phase)));

    /// <summary>写入三个已有的像素点，不为切面构造临时数组。</summary>
    internal void Triangle(Vector2 a, Vector2 b, Vector2 c, string color, float alpha)
    {
        strokes.Add(new Stroke(Mark.Polygon, new Vector4(points.Count, 3), color, alpha));
        points.Add(a);
        points.Add(b);
        points.Add(c);
    }

    public void Poly(string color, float alpha, params Vector2[] outline) =>
        Poly(color, alpha, (IReadOnlyList<Vector2>)outline);

    internal void Poly(string color, float alpha, IReadOnlyList<Vector2> outline)
    {
        if (outline.Count < 3 || alpha <= 0f) return;
        strokes.Add(new Stroke(Mark.Polygon, new Vector4(points.Count, outline.Count), color, alpha));
        for (int index = 0; index < outline.Count; index++) points.Add(outline[index]);
    }

    /// <summary>雷光通道用原来的节点与粗细，在像素格上生成光芯。</summary>
    internal void Lightning(Vector2 from, Vector2 to, Vector4 state, Vector4 detail, bool trace)
    {
        strokes.Add(new Stroke(trace ? Mark.LightningTrace : Mark.Lightning,
            new Vector4(from.x, from.y, to.x, to.y), null, 1f, state, detail));
    }

    /// <summary>只画已抵达的格子，传入离法术中心的距离与本格浪头进度。</summary>
    internal void DistrictFront(Vector4 anchor, Vector4 state, Vector4 detail)
    {
        strokes.Add(new Stroke(Mark.DistrictFront, anchor, null, 1f, state, detail));
    }

    /// <summary>炎柱照亮的是实际画面投影范围。</summary>
    internal void PillarGlow(Vector4 anchor, float strength, float time)
    {
        strokes.Add(new Stroke(Mark.PillarGlow, anchor, null, strength, new Vector4(time, 0f)));
    }

    /// <summary>把手绘铜钩的原始像素表随翻转方向一同提交。</summary>
    internal void Copper(Vector4 anchor, Vector4 state, Vector4 detail, IReadOnlyList<Vector2> rows)
    {
        strokes.Add(new Stroke(Mark.Copper, anchor, null, points.Count, state, detail));
        foreach (Vector2 row in rows) points.Add(row);
    }

    /// <summary>砂扇只向显卡传各个方向的实际止步距离。</summary>
    internal void Dune(Vector4 anchor, Vector4 state, Vector4 detail, float[] limits)
    {
        strokes.Add(new Stroke(Mark.Dune, anchor, null, points.Count, state, detail));
        for (int index = 0; index < limits.Length; index += 2)
            points.Add(new Vector2(limits[index], limits[Mathf.Min(index + 1, limits.Length - 1)]));
    }

    /// <summary>火芯、受光和撞击共用火雨的着色算法。</summary>
    internal void FireCore(Vector2 point, Vector2 axis, float radius, float age, int seed,
        float stretch, float trail, float opacity)
    {
        strokes.Add(new Stroke(Mark.FireCore, new Vector4(point.x, point.y, axis.x, axis.y), null, opacity,
            new Vector4(radius, age, stretch, trail), new Vector4(seed, 0f)));
    }

    internal void FireLight(Vector2 point, Vector2 axis, float radius, float area, float age, float hot, int seed,
        float width, bool meteor)
    {
        strokes.Add(new Stroke(Mark.FireLight, new Vector4(point.x, point.y, axis.x, axis.y), null, 1f,
            new Vector4(radius, area, age, seed), new Vector4(hot, width, meteor ? 1f : 0f)));
    }

    internal void MeteorImpact(Vector2 point, Vector2 axis, float radius, float area, float age, int seed, bool grounded)
    {
        strokes.Add(new Stroke(Mark.MeteorImpact, new Vector4(point.x, point.y, axis.x, axis.y), null, 1f,
            new Vector4(radius, area, age, seed), new Vector4(grounded ? 1f : 0f, 0f)));
    }

    /// <summary>赤日内部的火纹按同一爆区半径取样。</summary>
    internal void Sun(Vector4 anchor, Vector4 state, bool volume)
    {
        strokes.Add(new Stroke(volume ? Mark.SunVolume : Mark.SunGround, anchor, null, 1f, state));
    }

    /// <summary>雷云的厚薄取实际云口，亮度跟随每处真实接通。</summary>
    internal void Storm(Vector4 anchor, Vector4 lighting, Vector2[] outlets, float[] lights)
    {
        stormOutlets = outlets;
        stormLights = lights;
        strokes.Add(new Stroke(Mark.Storm, anchor, null, 1f, lighting));
    }

    internal void WaterCurrent(Vector4 anchor, Vector4 state)
    {
        strokes.Add(new Stroke(Mark.WaterCurrent, anchor, null, 1f, state));
    }

    /// <summary>砂浪各块按世界位置共享同一层砂纹。</summary>
    internal void SandTint(Vector2 origin, Vector2 forward, float density, float age, float detail)
    {
        sandOrigin = origin;
        sandAxis = new Vector4(forward.x, forward.y, age, detail);
        sandDensity = density;
        if (shared != null) shared.Dirty = true;
    }

    public void Bar(Vector2 start, Vector2 end, float half, string color, float alpha = 1f)
    {
        if (alpha <= 0f) return;
        Vector2 side = new Vector2(start.y - end.y, end.x - start.x).normalized * half;
        // 高频线段直接写入多边形缓冲，避免每一笔都分配四点数组。
        strokes.Add(new Stroke(Mark.Polygon, new Vector4(points.Count, 4), color, alpha));
        points.Add(start + side);
        points.Add(end + side);
        points.Add(end - side);
        points.Add(start - side);
    }

    private void Draw(Stroke stroke)
    {
        if (stroke.Alpha > 0f) strokes.Add(stroke);
    }

    /// <summary>把画师选的颜色缓存给显卡画层。</summary>
    internal static Color32 MarkColor(string key)
    {
        if (Colors.TryGetValue(key, out Color32 color)) return color;
        ColorUtility.TryParseHtmlString(key, out Color value);
        Colors.Add(key, color = value);
        return color;
    }

    public void Dispose()
    {
        Hide();
        if (preview != null) preview.Detach(this);
        if (shared != null) PixelWorldSharedLayers.Leave(shared, this);
        else independent?.Dispose();
    }
}
