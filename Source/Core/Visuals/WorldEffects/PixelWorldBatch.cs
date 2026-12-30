using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using PixelFx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>一个画层只传可见图形的范围、形状与颜色，显卡按世界像素格生成画面。</summary>
internal sealed class PixelWorldBatch : IPixelWorldMarks, IDisposable
{
    /// <summary>绘制类别须与着色器入口顺序一致。</summary>
    private enum Mark { Solid, Ellipse, Polygon, Mouth, GroundFlash, Impact, Core, Ember,
        Lightning = 9, LightningTrace, DistrictFront, PillarGlow = 13, Copper, Dune, SunGround, SunVolume,
        Storm = 19, WaterCurrent, SpellInk, GroundHazard, Image = 24, Landscape = 25, Projection = 26 }

    /// <summary>每四个顶点共用一份图形资料。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Shape(Vector4 anchor, Vector4 state, Vector4 paint, Vector4 detail)
    {
        internal readonly Vector4 Anchor = anchor, State = state, Paint = paint, Detail = detail;
    }

    private const string ShaderPath = "Assets/Cultiway/Shaders/WorldEffects.shader";
    internal const float GroundHazardGrid = -.5f;
    private const int ShapeBytes = 16 * sizeof(float);
    private static readonly int ShapesId = Shader.PropertyToID("_EffectsShapes");
    private static readonly int PointsId = Shader.PropertyToID("_EffectsPoints");
    private static readonly int CutsId = Shader.PropertyToID("_EffectsCuts");
    private static readonly int PixelsId = Shader.PropertyToID("_EffectsPixels");
    /// <summary>所有画层复用已经加载的世界特效着色器。</summary>
    private static Shader worldEffectsShader;
    private readonly Mesh mesh;
    private readonly MeshRenderer renderer;
    private readonly Material material;
    private readonly List<Vector3> vertices = new();
    private readonly List<Vector2> samples = new();
    private readonly List<int> triangles = new();
    private readonly List<Shape> shapes = new();
    private readonly List<Vector2> points = new();
    private readonly List<Vector4> cuts = new();
    /// <summary>当帧每张可见图只上传一次，多个实例共用它在缓冲中的位置。</summary>
    private readonly Dictionary<PixelImage, int> imageOffsets = new();
    /// <summary>同一画层、同一帧里相近的垂足最多叠出一层深影，齐发时保留地面纹理。</summary>
    private Dictionary<Vector2Int, float> shadowDepth;
    private readonly List<uint> imagePixels = new();
    private ComputeBuffer shapeBuffer, pointBuffer, cutBuffer, pixelBuffer;
    private Vector2 origin, worldStep, clipMin, clipMax;
    private float density;
    private Vector4 sandAxis, sandGrid;
    private int cutIndex;
    /// <summary>当前画布上各点的落脚线及本次取景的深度范围。</summary>
    internal WorldPlane Plane;
    /// <summary>本地画布与地图之间的偏移，在裁剪完毕后只加一次。</summary>
    internal Vector2 SpaceOffset;
    internal float Near, Far;
    internal int Shapes => shapes.Count;
    internal bool HasGlow { get; private set; }

    /// <summary>返回当前显卡支持的法术着色器。</summary>
    internal static Shader SupportedShader()
    {
        Shader shader = worldEffectsShader ??= WorldVisualResources.LoadShader(ShaderPath);
        return shader.isSupported ? shader : null;
    }

    /// <summary>创建可供游戏地图或预览命令使用的共用网格和材质。</summary>
    internal PixelWorldBatch(Shader shader, string name)
    {
        material = new Material(shader) { hideFlags = HideFlags.DontSave };
        material.SetFloat("_EffectsLinearColor", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f : 0f);
        material.SetColor("_EffectsTint", Color.white);
        mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
    }

    internal PixelWorldBatch(Transform root, Shader shader, string name, string layer, int order) : this(shader, name)
    {
        var node = new GameObject(name);
        node.transform.SetParent(root, false);
        renderer = node.AddComponent<MeshRenderer>();
        renderer.enabled = false;
        renderer.sortingLayerName = layer;
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = material;
        node.AddComponent<MeshFilter>().sharedMesh = mesh;
        // 批次创建时就登记。共享画布和独立画布不再由首个使用者决定是否入场。
        Forms.FormNativeScenePass.Register(renderer);
    }

    /// <summary>使用统一的深度变换画入当前场景。</summary>
    /// <param name="commands">相机命令。</param>
    /// <param name="matrix">由相机给出的深度变换。</param>
    internal void DrawAt(CommandBuffer commands, Matrix4x4 matrix, int pass) => commands.DrawMesh(mesh, matrix, material, 0, pass);

    /// <summary>有独立排序深度的画层沿用原版物件支点与昼夜色。</summary>
    internal void Place(Vector3 position, Color tint)
    {
        renderer.transform.position = position;
        material.SetColor("_EffectsTint", tint);
    }

    /// <summary>暂时隐藏有独立排序深度的批次。</summary>
    internal void Hide() => renderer.enabled = false;

    /// <summary>画布像素坐标从左上角向下计数。</summary>
    internal void Begin(Rect bounds, float pixelsPerTile)
    {
        Begin();
        SetCanvas(bounds, bounds.size * pixelsPerTile, false, bounds);
        density = pixelsPerTile;
    }

    /// <summary>一帧开始时清空资料，随后可依次提交多张不同位置的像素格。</summary>
    internal void Begin()
    {
        Near = float.PositiveInfinity;
        Far = float.NegativeInfinity;
        HasGlow = false;
        Plane = default;
        vertices.Clear();
        samples.Clear();
        triangles.Clear();
        shapes.Clear();
        points.Clear();
        sandAxis = sandGrid = default;
        cuts.Clear();
        shadowDepth?.Clear();
        imageOffsets.Clear();
        imagePixels.Clear();
        cutIndex = 0;
    }

    internal void SetSandTint(Vector4 axis, Vector2 origin, float pixelsPerTile)
    {
        sandAxis = axis;
        sandGrid = new Vector4(origin.x, origin.y, pixelsPerTile);
    }

    /// <summary>同一画布的墙格只追加一份，形状引用这一份资料。</summary>
    internal void SetCut(Vector4 edge, Vector2 start, IReadOnlyList<Vector2Int> walls, List<Vector2> cutData,
        Vector2 projection = default)
    {
        cutIndex = 0;
        if (walls != null && walls.Count != 0)
        {
            Vector2 pivot = Pixel(start);
            edge = new Vector4(pivot.x, pivot.y, points.Count, -walls.Count - 4f);
            foreach (Vector2Int wall in walls)
            {
                Vector2 first = Pixel((Vector2)wall + projection);
                Vector2 last = Pixel((Vector2)wall + projection + Vector2.one);
                points.Add(Vector2.Min(first, last));
                points.Add(Vector2.Max(first, last));
            }
        }
        else if (edge.w == GroundHazardGrid || edge.w is -2f or -4f)
        {
            edge.z = points.Count;
            points.AddRange(cutData);
        }
        if (edge.w == 0f) return;
        cuts.Add(edge);
        cutIndex = cuts.Count;
    }

    /// <summary>只合并接近同一垂足的浓度，形体和朝向仍保持逐件独立。</summary>
    internal float ShadowOpacity(Vector2 point, float alpha)
    {
        shadowDepth ??= new Dictionary<Vector2Int, float>();
        Vector2Int cell = Vector2Int.RoundToInt(point * 3f);
        shadowDepth.TryGetValue(cell, out float used);
        float accepted = Mathf.Min(alpha, Mathf.Max(0f, .62f - used) / (1f - used));
        shadowDepth[cell] = used + accepted * (1f - used);
        return accepted;
    }

    /// <summary>在合批时保留每个画层自己的像素密度、翻转和拉伸。</summary>
    internal bool SetCanvas(Rect bounds, Vector2 pixels, bool mirror, Rect view)
    {
        if (!bounds.Overlaps(view)) return false;
        origin = new Vector2(mirror ? bounds.xMax : bounds.xMin, bounds.yMax);
        worldStep = new Vector2((mirror ? -bounds.width : bounds.width) / pixels.x, -bounds.height / pixels.y);
        density = pixels.x / bounds.width;
        Vector2 first = Pixel(view.min), last = Pixel(view.max);
        Vector2 from = Vector2.Min(first, last), to = Vector2.Max(first, last);
        clipMin = Vector2.Max(Vector2.zero, new Vector2(Mathf.Floor(from.x), Mathf.Floor(from.y)));
        clipMax = Vector2.Min(pixels, new Vector2(Mathf.Ceil(to.x), Mathf.Ceil(to.y)));
        return true;
    }

    /// <summary>把世界位置换成当帧的像素位置。</summary>
    internal Vector2 Pixel(Vector2 point) => (point - origin) / worldStep;

    /// <summary>用单个矩形范围运行基础法术的着色规则。</summary>
    internal void SpellInk(PixelSpellInk ink, Rect bounds, Vector4 anchor, Vector4 state, Vector4 palette,
        IReadOnlyList<Vector2> data, int start, int count)
    {
        Mark mark = ink is >= PixelSpellInk.HazardBed and <= PixelSpellInk.HazardArc ? Mark.GroundHazard : Mark.SpellInk;
        if (!Add(mark, bounds.min, bounds.max, anchor, state, palette,
                new Vector4((float)ink, points.Count, count))) return;
        for (int index = start; index < start + count; index++) points.Add(data[index]);
    }

    /// <summary>只提交裁到镜头内的矩形，边缘向外取整保留完整像素。</summary>
    private bool Add(Mark kind, Vector2 min, Vector2 max, Vector4 anchor, Vector4 state, Vector4 paint,
        Vector4 detail = default)
    {
        min = Vector2.Max(clipMin, new Vector2(Mathf.Floor(min.x), Mathf.Floor(min.y)));
        max = Vector2.Min(clipMax, new Vector2(Mathf.Ceil(max.x), Mathf.Ceil(max.y)));
        if (min.x >= max.x || min.y >= max.y) return false;
        Vector2 low = origin + Vector2.Scale(min, worldStep);
        Vector2 high = origin + Vector2.Scale(max, worldStep);
        Quad(Plane.Point(low), Plane.Point(new Vector2(high.x, low.y)), Plane.Point(high),
            Plane.Point(new Vector2(low.x, high.y)), min, max);
        detail.w = cutIndex * 32 + (int)kind;
        shapes.Add(new Shape(anchor, state, paint, detail));
        return true;
    }

    /// <summary>图集与像素图共用批次、透明叠加和投影坐标。只交四角与格号。</summary>
    internal void Projected(Forms.FormTile tile,Vector3 center,Vector3 right,Vector3 up,Color tint)
    {
        if(!tile.Valid)return;
        var atlas=Forms.FormDrawBatch.Projection.Atlas;
        if(atlas==null)return;
        if(material.GetTexture("_FormAtlas")!=atlas)material.SetTexture("_FormAtlas",atlas);
        right*=.5f;up*=.5f;
        Quad(center-right-up,center+right-up,center+right+up,center-right+up,Vector2.zero,new Vector2(tile.Size,tile.Size));
        shapes.Add(new Shape(new Vector4(tile.Size,tile.Size,tile.X,tile.Y),default,tint,new Vector4(0,0,0,(int)Mark.Projection)));
    }

    /// <summary>添加一张可旋转的像素素材，与所有程序化形状共用同一份网格。</summary>
    internal void Image(PixelImage image, Vector3 center, Vector3 right, Vector3 up, Color tint, bool additive)
    {
        HasGlow |= additive;
        if (!imageOffsets.TryGetValue(image, out int start))
        {
            start = imagePixels.Count;
            imageOffsets.Add(image, start);
            image.CopyPackedPixels(imagePixels);
        }
        right *= .5f;
        up *= .5f;
        Quad(center - right - up, center + right - up, center + right + up, center - right + up,
            Vector2.zero, new Vector2(image.Width, image.Height));
        shapes.Add(new Shape(new Vector4(image.Width, image.Height, start, additive ? 1f : 0f), default, tint,
            new Vector4(0f, 0f, 0f, (int)Mark.Image)));
    }

    /// <summary>四个顶点共用一份形状数据，局部坐标保留原始像素尺寸。</summary>
    private void Quad(Vector3 bottomLeft, Vector3 bottomRight, Vector3 topRight, Vector3 topLeft, Vector2 min, Vector2 max)
    {
        if (Plane.Active)
        {
            Vector3 delta = new(SpaceOffset.x, SpaceOffset.y, SpaceOffset.y);
            bottomLeft += delta;
            bottomRight += delta;
            topLeft += delta;
            topRight += delta;
            Near = Mathf.Min(Near, Mathf.Min(Mathf.Min(bottomLeft.z, bottomRight.z), Mathf.Min(topLeft.z, topRight.z)));
            Far = Mathf.Max(Far, Mathf.Max(Mathf.Max(bottomLeft.z, bottomRight.z), Mathf.Max(topLeft.z, topRight.z)));
        }
        int first = vertices.Count;
        vertices.Add(bottomLeft);
        vertices.Add(bottomRight);
        vertices.Add(topRight);
        vertices.Add(topLeft);
        samples.Add(min);
        samples.Add(new Vector2(max.x, min.y));
        samples.Add(max);
        samples.Add(new Vector2(min.x, max.y));
        triangles.Add(first);
        triangles.Add(first + 1);
        triangles.Add(first + 2);
        triangles.Add(first);
        triangles.Add(first + 2);
        triangles.Add(first + 3);
    }

    public void Box(float x, float y, float width, float height, string color, float alpha = 1f)
    {
        if (alpha <= 0f) return;
        Vector2 start = new(Mathf.Round(x), Mathf.Round(y));
        Vector2 size = new(Mathf.Max(1f, Mathf.Round(width)), Mathf.Max(1f, Mathf.Round(height)));
        Add(Mark.Solid, start, start + size, default, sandAxis, ColorOf(color, alpha), sandGrid);
    }

    public void Disc(Vector2 centre, float radiusX, float radiusY, string color, float alpha)
    {
        if (alpha <= 0f) return;
        Disc(centre, radiusX, radiusY, ColorOf(color, alpha));
    }

    /// <summary>沿用调用方已确定的色板与透明度。</summary>
    internal void Disc(Vector2 centre, float radiusX, float radiusY, Color paint)
    {
        if (paint.a <= 0f || radiusX <= 0f || radiusY <= 0f) return;
        Vector2 reach = new(radiusX, radiusY);
        Add(Mark.Ellipse, centre - reach, centre + reach + Vector2.one, new Vector4(centre.x, centre.y, radiusX, radiusY),
            sandAxis, paint, sandGrid);
    }

    public void Bar(Vector2 start, Vector2 end, float half, string color, float alpha = 1f)
    {
        Vector2 side = new Vector2(start.y - end.y, end.x - start.x).normalized * half;
        Poly(color, alpha, start + side, end + side, end - side, start - side);
    }

    public void Poly(string color, float alpha, params Vector2[] outline) =>
        Poly(color, alpha, outline, 0, outline.Length);

    internal void Poly(string color, float alpha, IReadOnlyList<Vector2> outline, int start, int count)
    {
        if (alpha <= 0f || count < 3) return;
        Poly(ColorOf(color, alpha), outline, start, count);
    }

    /// <summary>交给显卡按像素格填充已选定颜色的切面。</summary>
    internal void Poly(Color paint, IReadOnlyList<Vector2> outline, int start, int count)
    {
        if (paint.a <= 0f || count < 3) return;
        Vector2 min = outline[start], max = min;
        for (int index = start + 1; index < start + count; index++)
        {
            Vector2 point = outline[index];
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        if (Add(Mark.Polygon, min, max, new Vector4(points.Count, count), sandAxis, paint, sandGrid))
            for (int index = start; index < start + count; index++) points.Add(outline[index]);
    }

    /// <summary>沿实际离手方向照亮撕开的云口。</summary>
    internal void Mouth(Vector2 centre, Vector2 axis, float size, float age, float elevation, float strength)
    {
        Vector2 reach = Vector2.one * ((3.05f + size * 1.85f) * density + 2f);
        Add(Mark.Mouth, centre - reach, centre + reach, Anchor(centre, axis),
            new Vector4(size, age, elevation, strength), default, new Vector4(density, 0f));
    }

    /// <summary>地面亮区使用实际扩张半径，余热收在真实灼伤范围内。</summary>
    internal void GroundFlash(Vector2 centre, Vector2 axis, float radius, float area, float age, float hot, int seed,
        float width, bool meteor = true)
    {
        float reach = Mathf.Max(age < (meteor ? .36f : .17f) ? area : 0f,
            age < hot ? Mathf.Min(area, radius) * .86f : 0f);
        if (reach < .5f) return;
        Vector2 span = Vector2.one * reach;
        Add(Mark.GroundFlash, centre - span, centre + span, Anchor(centre, axis),
            new Vector4(radius, area, age, seed), default, new Vector4(hot, width, meteor ? 1f : 0f));
    }

    /// <summary>前景焰锋以真实碰撞点为心向外推进。</summary>
    internal void Impact(Vector2 centre, Vector2 axis, float radius, float area, float age, int seed, bool grounded)
    {
        if (area < .55f || age >= .33f) return;
        Vector2 reach = Vector2.one * area;
        Add(Mark.Impact, centre - reach - Vector2.up * (radius * (grounded ? .40f : .56f)), centre + reach,
            Anchor(centre, axis), new Vector4(radius, area, age, seed), default, new Vector4(grounded ? .40f : .56f, 0f));
    }

    /// <summary>起手暖白火芯和原稿使用一样的收拢进度。</summary>
    internal void Core(Vector2 centre, Vector2 axis, float radius, float age, float stretch, float opacity,
        int seed = 3557, float trail = 0f)
    {
        float wake = 1.1f + 2.35f * trail;
        Vector2 tail = centre - axis * (wake * radius);
        Vector2 span = Vector2.one * (radius * 1.4f);
        Add(Mark.Core, Vector2.Min(centre, tail) - span, Vector2.Max(centre, tail) + span, Anchor(centre, axis),
            new Vector4(radius, stretch, age, opacity), default, new Vector4((seed & 63) * .37f, trail, wake));
    }

    /// <summary>赤日的热浪与厚焰共享真实爆区前沿。</summary>
    internal void Sun(Vector4 anchor, Vector4 state, bool volume)
    {
        Vector2 centre = new(anchor.x, anchor.y), extent = Vector2.one * anchor.z;
        Add(volume ? Mark.SunVolume : Mark.SunGround, centre - extent - Vector2.up * (volume ? state.x : 0f),
            centre + extent, anchor, state, default);
    }

    internal void Storm(Vector4 anchor, Vector4 state, Vector2[] outlets, float[] lights, int width, int height, float density)
    {
        float halfHeight = Mathf.Min(height * .5f, 8.5f * density);
        if (!Add(Mark.Storm, new Vector2(0f, height * .5f - halfHeight), new Vector2(width, height * .5f + halfHeight),
                anchor, state, new Vector4(width, height, density, outlets.Length), new Vector4(points.Count, 0f))) return;
        for (int index = 0; index < outlets.Length; index++)
        {
            points.Add(outlets[index]);
            points.Add(new Vector2(lights[index], 0f));
        }
    }

    internal void WaterCurrent(Vector4 anchor, Vector4 state)
    {
        Vector2 centre = new(anchor.x, anchor.y);
        Vector2 span = Vector2.one * (state.z * .5f);
        Add(Mark.WaterCurrent, centre - span, centre + span, anchor, state, default);
    }

    /// <summary>低云、流水和门光使用同一个地景画层及像素格。</summary>
    internal void Landscape(Vector4 bounds, Vector4 state, string color, float opacity)
    {
        Vector2 centre = new(bounds.x, bounds.y), reach = new(bounds.z, bounds.w);
        Add(Mark.Landscape, centre - reach, centre + reach, bounds, state, ColorOf(color, opacity));
    }

    /// <summary>每个仍有效的地块交给一片火，熄灭后本帧不再提交该格。</summary>
    internal void Ember(Vector2 centre, float fade, float wave, float beat)
    {
        Vector2 span = new Vector2(.71f, .62f) * density;
        Add(Mark.Ember, centre - span, centre + span, new Vector4(centre.x, centre.y),
            new Vector4(fade, wave, beat), default, new Vector4(density, 0f));
    }

    /// <summary>按真实雷光段的长宽限定着色范围。</summary>
    internal void Lightning(Vector4 ends, Vector4 state, Vector4 detail, bool trace)
    {
        Vector2 from = new(ends.x, ends.y), to = new(ends.z, ends.w);
        float reach = trace
            ? state.x + Mathf.Lerp(.55f, 1.45f, state.z) + Mathf.Lerp(.6f, 3.2f, state.z)
            : Mathf.Max(state.x, state.y) + Mathf.Lerp(.85f, 3.45f, state.w);
        Vector2 span = Vector2.one * reach;
        Add(trace ? Mark.LightningTrace : Mark.Lightning, Vector2.Min(from, to) - span,
            Vector2.Max(from, to) + span, ends, state, default, detail);
    }

    /// <summary>每个已抵达格子只交出一次位置与时钟。</summary>
    internal void DistrictFront(Vector4 anchor, Vector4 state, Vector4 detail)
    {
        Vector2 start = new(anchor.x, anchor.y);
        Add(Mark.DistrictFront, start, start + Vector2.one * detail.z, anchor, state, default, detail);
    }

    /// <summary>柱脚余热保留原来的椭圆受光范围。</summary>
    internal void PillarGlow(Vector4 anchor, float strength, float time)
    {
        Vector2 centre = new(anchor.x, anchor.y), span = new(anchor.z, anchor.w);
        Add(Mark.PillarGlow, centre - span, centre + span, anchor, new Vector4(strength, time),
            default, new Vector4(density, 0f));
    }

    /// <summary>在小范围内从原画取色，铜边的明暗跟着实际翻扣。</summary>
    internal void Copper(Vector4 anchor, Vector4 state, Vector4 detail, IReadOnlyList<Vector2> rows, int start)
    {
        Vector2 centre = new(anchor.x, anchor.y), span = Vector2.one * (detail.z + 1f);
        if (!Add(Mark.Copper, centre - span, centre + span, anchor, state,
                new Vector4(points.Count, detail.w), detail)) return;
        for (int row = 0; row < 9; row++) points.Add(rows[start + row]);
    }

    /// <summary>砂扇用通路表限定受阻处，画面从脚边向扇缘铺开。</summary>
    internal void Dune(Vector4 anchor, Vector4 state, Vector4 detail, IReadOnlyList<Vector2> limits, int start, int height)
    {
        Vector2 centre = new(anchor.x, anchor.y), reach = Vector2.one * (detail.x * state.x);
        if (!Add(Mark.Dune, centre - reach, centre + reach, anchor, state, new Vector4(points.Count, height, detail.w, 0f),
                detail)) return;
        for (int index = 0; index < (int)detail.z / 2 + 1; index++) points.Add(limits[start + index]);
    }

    /// <summary>返回本层本帧传送的网格与形状资料大小。</summary>
    internal int Publish(Bounds? fixedBounds = null)
    {
        if (renderer != null) renderer.enabled = vertices.Count != 0;
        if (vertices.Count == 0) return 0;
        mesh.Clear(false);
        mesh.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, samples);
        mesh.SetTriangles(triangles, 0);
        if (fixedBounds.HasValue) mesh.bounds = fixedBounds.Value;
        EnsureBuffer(ref shapeBuffer, shapes.Count, ShapeBytes, ShapesId);
        EnsureBuffer(ref pointBuffer, points.Count, 2 * sizeof(float), PointsId);
        EnsureBuffer(ref cutBuffer, cuts.Count, 4 * sizeof(float), CutsId);
        EnsureBuffer(ref pixelBuffer, imagePixels.Count, sizeof(uint), PixelsId);
        shapeBuffer.SetData(shapes);
        if (points.Count > 0) pointBuffer.SetData(points);
        if (cuts.Count > 0) cutBuffer.SetData(cuts);
        if (imagePixels.Count > 0) pixelBuffer.SetData(imagePixels);
        return vertices.Count * 5 * sizeof(float) + triangles.Count * (mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2) +
            shapes.Count * ShapeBytes + points.Count * 2 * sizeof(float) + cuts.Count * 4 * sizeof(float) +
            imagePixels.Count * sizeof(uint);
    }

    /// <summary>预览视口使用同一个着色器，以独立的视角绘制提交好的网格。</summary>
    internal void Draw(CommandBuffer commands) => commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);

    /// <summary>缓存重复使用，场面增大时才扩容。</summary>
    private void EnsureBuffer(ref ComputeBuffer buffer, int count, int stride, int id)
    {
        if (buffer != null && buffer.count >= count) return;
        buffer?.Release();
        buffer = new ComputeBuffer(Mathf.Max(1, Mathf.NextPowerOfTwo(count)), stride);
        material.SetBuffer(id, buffer);
    }

    private static Vector4 Anchor(Vector2 centre, Vector2 axis) => new(centre.x, centre.y, axis.x, axis.y);

    private static Color ColorOf(string key, float opacity)
    {
        Color32 color = PixelWorldCanvas.MarkColor(key);
        color.a = (byte)Mathf.RoundToInt(color.a * Mathf.Clamp01(opacity));
        return color;
    }

    public void Dispose()
    {
        if (renderer != null)
        {
            renderer.enabled = false;
            UnityEngine.Object.Destroy(renderer.gameObject);
        }
        shapeBuffer?.Release();
        pointBuffer?.Release();
        cutBuffer?.Release();
        pixelBuffer?.Release();
        UnityEngine.Object.Destroy(material);
        UnityEngine.Object.Destroy(mesh);
    }
}
