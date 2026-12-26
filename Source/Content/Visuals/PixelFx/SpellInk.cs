using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Performance;
using UnityEngine;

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
        Rock = new("#362a33", "#55404a", "#896051", "#b9845b", "#f2c58b", "#d7a678"),
        Bronze = new("#39243a", "#763f35", "#ad622d", "#f6b642", "#fff5b0", "#ffda62"),
        Glass = new("#174259", "#176683", "#3597aa", "#81ede5", "#edfff8", "#cefff8"),
        Arc = new("#39215e", "#593ab4", "#6a70e6", "#6bdeff", "#f1ffff", "#a4a2ff"),
        Flame = new("#832434", "#c03122", "#f66317", "#ffb522", "#fff6a3", "#ffda42"),
        Spirit = new("#153f54", "#227e8e", "#40c3bd", "#90ffde", "#ffffca", "#cefff8");
}

/// <summary>按真实投影给出局部原点和两条半轴或路径。时长用本场秒数，进度由动作给出。</summary>
internal readonly struct InkPose(Vector2 at, Vector2 x, Vector2 y, float time, float phase, float scale, int seed, Vector2 extrusion = default)
{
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
    /// <summary>材质细节的参照尺度。</summary>
    internal readonly float Scale = scale;
    /// <summary>跨帧不变的实例种子。</summary>
    internal readonly int Seed = seed;
    /// <summary>有厚度的立体端面从背面到正面的投影位移。</summary>
    internal readonly Vector2 Extrusion = extrusion;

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
    internal readonly struct Mark(Vector2 a, Vector2 b, Vector2 c, string color, float alpha, float width, bool rear)
    {
        internal readonly Vector2 A = a;
        internal readonly Vector2 B = b;
        internal readonly Vector2 C = c;
        internal readonly string Color = color;
        internal readonly float Alpha = alpha;
        internal readonly float Width = width;
        internal readonly bool Rear = rear;
    }

    /// <summary>仅当前工作片段可写。</summary>
    internal readonly List<Mark> Marks = new(64);
    /// <summary>零到一的纹理密度，主体和碰撞位置不随它改变。</summary>
    internal float Detail;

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

/// <summary>每个战场各自收集可见画稿。小批直接算，大批用现有工作池。提交前已汇合，禁止跨世界留队。</summary>
internal sealed class SpellInkBatch
{
    /// <summary>工作线程只接收这份输入和独占的输出。</summary>
    private readonly struct Sample(InkPattern pattern, InkPose pose, Pigment color)
    {
        internal readonly InkPattern Pattern = pattern;
        internal readonly InkPose Pose = pose;
        internal readonly Pigment Color = color;
    }
    /// <summary>输入、输出和仅主线程使用的归属分开保存。</summary>
    private readonly List<Sample> samples = new();
    /// <summary>前一拍已提交的笔画空间，按同场峰值复用。</summary>
    private readonly List<InkLines> results = new();
    /// <summary>只有主线程合并时才读取画层。</summary>
    private readonly List<WorldSpellBrush> targets = new();

    /// <summary>只统计同一世界、同一步、同一小区内的附加纹理。主体和真实预警不占用此额度。</summary>
    private readonly Dictionary<Vector2Int, int> density = new();

    /// <summary>减少人群密处的装饰。结果不回写施放或人物。</summary>
    internal bool Crowded(Vector3 point, int limit)
    {
        var cell = Vector2Int.FloorToInt((Vector2)point / 5f);
        density.TryGetValue(cell, out int load);
        density[cell] = load + 1;
        return load >= limit;
    }

    /// <summary>只有当前场地的画面可关闭，演武、主图和其它场地互不影响。</summary>
    internal bool Enabled = true;

    /// <summary>在主线程裁掉镜头外的结构。高负载时先减纹理，主体始终保留。</summary>
    internal bool Add(WorldSpellBrush target, InkPattern pattern, in InkPose pose, in Pigment color, float padding)
    {
        if (!Enabled || !target.Visible(pose, padding, out float detail)) return false;
        int slot = samples.Count;
        if (results.Count == slot) results.Add(new InkLines());
        results[slot].Detail = detail;
        samples.Add(new(pattern, pose, color));
        targets.Add(target);
        return true;
    }

    /// <summary>按原始施放顺序归并，工作线程完成顺序不影响遮挡。</summary>
    internal void Draw()
    {
        if (samples.Count == 0) return;
        // 紧张时按全场负载统一收减装饰，避免同一主体的各层因登记次序而差异过大。
        float detail = Mathf.Clamp01(1.25f - samples.Count / 128f);
        for (int i = 0; i < samples.Count; i++) results[i].Detail *= detail;
        SimulationRange.Run(samples.Count, 8, SampleAt);
        for (int i = 0; i < samples.Count; i++)
            targets[i].Apply(results[i]);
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
        targets.Clear();
        samples.Clear();
        if (closing) results.Clear();
        else if (results.Count > 128) results.RemoveRange(128, results.Count - 128);
    }
}
