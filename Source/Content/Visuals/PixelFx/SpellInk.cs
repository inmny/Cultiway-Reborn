using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Performance;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>由暗边、本色、亮面、高光、亮芯和离体碎屑组成的色阶。不参与元素结算。</summary>
internal readonly struct Pigment(string edge, string basis, string mid, string lit, string core, string fleck)
{
    /// <summary>依次为暗边、底色、主体、亮面、亮芯、离体碎屑。</summary>
    internal readonly string Edge = edge;
    internal readonly string Base = basis;
    internal readonly string Mid = mid;
    internal readonly string Lit = lit;
    internal readonly string Core = core;
    internal readonly string Fleck = fleck;

    /// <summary>同一色阶可用于实体、表面、流线和接触。</summary>
    internal static readonly Pigment
        Steel = new("#242041", "#413a89", "#7973ec", "#b8ccff", "#fffdf2", "#9be3ff"),
        Jade = new("#103256", "#105589", "#169cbd", "#5ff4e0", "#f2fff9", "#a3ffff"),
        Rock = new("#362a33", "#55404a", "#896051", "#b9845b", "#f2c58b", "#d7a678"),
        Bronze = new("#39243a", "#763f35", "#ad622d", "#f6b642", "#fff5b0", "#ffda62"),
        Glass = new("#174259", "#176683", "#3597aa", "#81ede5", "#edfff8", "#cefff8"),
        Arc = new("#39215e", "#593ab4", "#6a70e6", "#6bdeff", "#f1ffff", "#a4a2ff"),
        Flame = new("#832434", "#c03122", "#f66317", "#ffb522", "#fff6a3", "#ffda42"),
        Spirit = new("#153f54", "#227e8e", "#40c3bd", "#90ffde", "#ffffca", "#cefff8");
}

/// <summary>按真实投影给出局部原点和两条半轴或路径。时长用本场秒数，进度由动作给出。</summary>
internal readonly struct InkPose(Vector2 at, Vector2 x, Vector2 y, float time, float phase, float scale, int seed, Vector2 extrusion = default, OutletMotion motion = default, bool behind = false, float actionAge = -1, InkMotion flow = default, float? ground = null, float working = 0, bool night = false)
{
    /// <summary>已经投影的画稿仍保留真实落脚点。</summary>
    internal readonly float Ground = ground ?? at.y;
    /// <summary>本命物交给实作的比例。</summary>
    internal readonly float Working = working;
    /// <summary>由所属场景采集的夜幕标记。</summary>
    internal readonly bool Night = night;
    /// <summary>投影中心或首端。</summary>
    internal readonly Vector2 At = at;
    /// <summary>横向半轴或首尾位移。</summary>
    internal readonly Vector2 X = x;
    /// <summary>纵向半轴或流体横截面。</summary>
    internal readonly Vector2 Y = y;
    /// <summary>自本阶段开始的本场秒数。</summary>
    internal readonly float Time = time;
    /// <summary>由真实动作决定的角度或进度。</summary>
    internal readonly float Phase = phase;
    /// <summary>近景发力后经过的本场秒数。负数表示没有动作。</summary>
    internal readonly float ActionAge = actionAge;
    /// <summary>近景姿态由本场人物提供。普通法术保持零值。</summary>
    internal readonly InkMotion Flow = flow;
    /// <summary>材质细节的参照尺度。</summary>
    internal readonly float Scale = scale;
    /// <summary>跨帧不变的实例种子。</summary>
    internal readonly int Seed = seed;
    /// <summary>有厚度的立体端面从背面到正面的投影位移。</summary>
    internal readonly Vector2 Extrusion = extrusion;
    /// <summary>出口运动由载体给出，不从术名推测。</summary>
    internal readonly OutletMotion Motion = motion;
    /// <summary>绕身法体经过人物背面时，主体与尾迹一起退到后层。</summary>
    internal readonly bool Behind = behind;

    /// <summary>地面与离地部分共用原版高度投影。</summary>
    internal static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z * WorldSpellBrush.HeightProjection);

    /// <summary>沿主轴和侧轴取点。形体已经包含尺寸，纹理不能再扩大边界。</summary>
    internal Vector2 Point(float along, float side) => At + X * along + Y * side;
}

/// <summary>每种笔法只读取数值，按顺序写入自有缓冲。不得捕获世界、相机、人物或画布。</summary>
internal delegate void InkPattern(InkLines lines, in InkPose pose, in Pigment pigment);

/// <summary>一次形体采样的笔画，位置和大小均使用地块。</summary>
internal sealed class InkLines
{
    /// <summary>点、线或三角切面。地面笔画进入人物后的画层。</summary>
    internal readonly struct Mark(Vector2 a, Vector2 b, Vector2 c, string color, float alpha, float width, bool rear, PixelImage image = null)
    {
        /// <summary>整片图案与线面共用原笔序，工作线程只传递已冻结的图案。</summary>
        internal readonly PixelImage Image = image;
        internal readonly Vector2 A = a;
        internal readonly Vector2 B = b;
        internal readonly Vector2 C = c;
        internal readonly string Color = color;
        internal readonly float Alpha = alpha;
        internal readonly float Width = width;
        internal readonly bool Rear = rear;

        /// <summary>在游戏线程将世界笔画投到指定画布，法术和兵器共用同一像素尺度。</summary>
        /// <param name="layer">所属场地的前景或背层。</param>
        /// <param name="corner">画布左上角在场内的位置。</param>
        /// <param name="density">每格像素数。</param>
        internal void Draw(PixelWorldCanvas layer, Vector2 corner, float density)
        {
            Vector2 Pixel(Vector2 point) => new((point.x - corner.x) * density, (corner.y - point.y) * density);
            if (Image != null) layer.Picture(Image, Pixel(A), B * density, C.x, Alpha);
            else if (Width == 0) layer.Disc(Pixel(A), B.x * density, B.y * density, Color, Alpha);
            else if (Width > 0) layer.Bar(Pixel(A), Pixel(B), Width * density * .5f, Color, Alpha);
            else layer.Triangle(Pixel(A), Pixel(B), Pixel(C), Color, Alpha);
        }
    }

    /// <summary>仅当前工作片段可写。</summary>
    internal readonly List<Mark> Marks = new(64);
    /// <summary>零到一的纹理密度，主体和碰撞位置不随它改变。</summary>
    internal float Detail;
    /// <summary>同组笔画的落脚位置。</summary>
    internal float Ground;

    /// <summary>有暗边、纹理和镂空的一个活动部件只占一笔。负宽表示横向翻面。</summary>
    internal void Picture(PixelImage image, Vector2 at, float width, float turn, float alpha, bool rear = false)
    {
        if (alpha <= .01f || Mathf.Abs(width) < .01f) return;
        Vector2 size = new(width, Mathf.Abs(width) * image.Height / image.Width);
        Marks.Add(new Mark(at, size, new Vector2(turn, 0), null, alpha, 0, rear, image));
    }

    /// <summary>画椭圆，宽高为半径。</summary>
    internal void Spot(Vector2 at, float radius, string color, float alpha = 1f, bool rear = false, float flat = 1f)
    {
        if (radius > 0 && alpha > .01f)
            Marks.Add(new(at, new(radius, radius * flat), default, color, alpha, 0, rear));
    }

    /// <summary>只在绘制时保证亮芯至少有一个可辨认的像素。</summary>
    internal void Line(Vector2 a, Vector2 b, float width, string color, float alpha = 1f, bool rear = false)
    {
        if (alpha > .01f && width > 0) Marks.Add(new(a, b, default, color, alpha, Math.Max(.075f, width), rear));
    }

    /// <summary>实色或透光切面。</summary>
    internal void Face(Vector2 a, Vector2 b, Vector2 c, string color, float alpha = 1f, bool rear = false)
    {
        if (alpha > .01f) Marks.Add(new(a, b, c, color, alpha, -1f, rear));
    }
}

/// <summary>画层归各自的施放，取景和提交只在游戏线程执行。</summary>
internal interface IInkTarget
{
    /// <summary>取本场画框内的细节比例。</summary>
    bool Visible(SpellInkBatch batch, in InkPose pose, float margin, out float detail);
    /// <summary>按原提交顺序画出已经汇合的笔画。</summary>
    void Apply(InkLines lines);
}

/// <summary>每个战场各自收集可见画稿。小批直接算，大批用现有工作池。提交前已汇合，禁止跨世界留队。</summary>
internal sealed class SpellInkBatch
{
    /// <summary>工作线程只接收这份输入和独占的输出。</summary>
    private readonly struct Sample(InkPattern pattern, InkPose pose, Pigment color, bool decoration)
    {
        internal readonly bool Decoration = decoration;
        internal readonly InkPattern Pattern = pattern;
        internal readonly InkPose Pose = pose;
        internal readonly Pigment Color = color;
    }
    /// <summary>输入、输出和仅主线程使用的归属分开保存。</summary>
    private readonly List<Sample> samples = new();
    /// <summary>前一拍已提交的笔画空间，按同场峰值复用。</summary>
    private readonly List<InkLines> results = new();
    /// <summary>只有主线程合并时才读取画层。</summary>
    private readonly List<IInkTarget> targets = new();

    /// <summary>只统计同一世界、同一步、同一小区内的附加纹理。主体和真实预警不占用此额度。</summary>
    private readonly Dictionary<Vector2Int, int> density = new();
    /// <summary>可裁减的纹理独立计数，镜头和细节等级不能改变接触余势的登记。</summary>
    private readonly Dictionary<Vector2Int, int> textures = new();

    /// <summary>减少人群密处的装饰。结果不回写施放或人物。</summary>
    internal bool Crowded(Vector3 point, int limit) => Crowded(density, point, limit);

    private static bool Crowded(Dictionary<Vector2Int, int> counts, Vector3 point, int limit)
    {
        var cell = Vector2Int.FloorToInt((Vector2)point / 5f);
        counts.TryGetValue(cell, out int load);
        counts[cell] = load + 1;
        return load >= limit;
    }

    /// <summary>只有当前场地的画面可关闭，演武、主图和其它场地互不影响。</summary>
    internal bool Enabled = true;

    private SpellInkView view;
    private int work, extras, omitted;

    /// <summary>本场所有笔画共用同一拍的相机。</summary>
    internal bool InView(in InkPose p, Vector2 offset, float margin, out float detail) =>
        view.InView(p, offset, margin, out detail);

    /// <summary>附加纹理按本场独立限额提交，主体、预警和已确认的接触永不走此限额。</summary>
    internal const int ExtraLimit = 64, ExtraMarks = 1536;
    internal bool Add(IInkTarget target, InkPattern pattern, in InkPose pose, in Pigment color, float padding, bool decoration)
    {
        if (!Enabled || !target.Visible(this, pose, padding, out float detail) ||
            decoration && (detail <= .04f || extras >= ExtraLimit || Crowded(textures, pose.At, 10)))
        {
            omitted++;
            return false;
        }
        if (decoration) extras++;
        int slot = samples.Count;
        if (results.Count == slot) results.Add(new InkLines());
        results[slot].Detail = detail;
        // 大面积和多层交叠更早减掉碎屑。固定上限避免单个远射使全场失去纹理。
        work += 1 + Mathf.Min(4, (int)((pose.X.sqrMagnitude + pose.Y.sqrMagnitude) * .16f));
        samples.Add(new(pattern, pose, color, decoration));
        targets.Add(target);
        return true;
    }

    /// <summary>每场独立的上一步计数。演武核对时才额外进行一次串行采样。</summary>
    internal int LastSamples, LastMarks, LastExtras, LastSkipped, Compared;
    internal bool Verify { get; set; }
    internal bool Mismatch { get; private set; }
    private InkLines check;

    /// <summary>按原始施放顺序归并。整组裁减装饰，不能只剩一半弧线。</summary>
    internal void Draw()
    {
        LastSamples = samples.Count;
        LastMarks = LastExtras = 0;
        LastSkipped = omitted;
        if (samples.Count == 0) return;
        float detail = Mathf.Clamp01(1.25f - work / 176f);
        for (int i = 0; i < samples.Count; i++) results[i].Detail *= detail;
        SimulationRange.Run(samples.Count, 8, SampleAt);
        for (int i = 0; i < samples.Count; i++)
        {
            var lines = results[i];
            if (Verify && !Mismatch) Compare(samples[i], lines);
            int count = lines.Marks.Count;
            if (samples[i].Decoration)
            {
                if (LastExtras + count > ExtraMarks) { LastSkipped++; continue; }
                LastExtras += count;
            }
            LastMarks += count;
            lines.Ground = samples[i].Pose.Ground;
            targets[i].Apply(lines);
        }
    }

    /// <summary>只在检查场启用。用同一输入逐笔核对坐标、色阶、粗细、透明度和画层。</summary>
    private void Compare(in Sample sample, InkLines actual)
    {
        Mismatch = true;
        check ??= new InkLines();
        check.Marks.Clear();
        check.Detail = actual.Detail;
        sample.Pattern(check, sample.Pose, sample.Color);
        if (check.Marks.Count != actual.Marks.Count) throw new InvalidOperationException("笔画数量不同");
        for (int i = 0; i < check.Marks.Count; i++)
            if (!check.Marks[i].Equals(actual.Marks[i])) throw new InvalidOperationException("笔画顺序或内容不同");
        Mismatch = false;
        Compared++;
    }

    /// <summary>工作池内不读取场地和画层。</summary>
    private void SampleAt(int slot)
    {
        var sample = samples[slot];
        sample.Pattern(results[slot], sample.Pose, sample.Color);
    }

    /// <summary>正常返回、取消或异常均释放所有场地引用，超大齐射不长留峰值缓冲。</summary>
    internal void Reset(bool closing = false)
    {
        for (int i = 0; i < samples.Count; i++) results[i].Marks.Clear();
        density.Clear();
        textures.Clear();
        view = default;
        work = extras = omitted = 0;
        targets.Clear();
        samples.Clear();
        if (closing)
        {
            results.Clear();
            check = null;
            Verify = Mismatch = false;
            LastSamples = LastMarks = LastExtras = LastSkipped = Compared = 0;
        }
        else if (results.Count > 128) results.RemoveRange(128, results.Count - 128);
    }
}

/// <summary>一场一拍内的画面范围，随本拍结束释放。独立地表也按同样规则裁减细节。</summary>
internal struct SpellInkView
{
    private Vector2 centre, half;
    private float pixels;
    private bool measured;

    /// <summary>在主线程读取一次相机，按投影范围和像素尺寸决定可见程度。</summary>
    /// <param name="p">画面中心和三条投影轴。</param>
    /// <param name="offset">场地在主图的偏移。</param>
    /// <param name="margin">额外覆盖的范围。</param>
    /// <param name="detail">本次纹理密度。</param>
    internal bool InView(in InkPose p, Vector2 offset, float margin, out float detail)
    {
        detail = 0;
        if (!measured)
        {
            measured = true;
            var camera = World.world.camera;
            if (camera != null && camera.orthographicSize > 0)
            {
                centre = camera.transform.position;
                half = new Vector2(camera.aspect, 1) * camera.orthographicSize;
                pixels = camera.pixelHeight / (2 * half.y);
            }
            else pixels = 0;
        }
        Vector2 d = p.At + offset - centre;
        float x = Mathf.Abs(p.X.x) + Mathf.Abs(p.Y.x) + Mathf.Abs(p.Extrusion.x);
        float y = Mathf.Abs(p.X.y) + Mathf.Abs(p.Y.y) + Mathf.Abs(p.Extrusion.y);
        if (pixels <= 0 || Mathf.Abs(d.x) > half.x + x + margin || Mathf.Abs(d.y) > half.y + y + margin) return false;
        float density = pixels * Mathf.Clamp(Mathf.Max(x, y), .35f, 1.4f);
        detail = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 18, density));
        return true;
    }
}
