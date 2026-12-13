using System.Collections.Generic;
using System;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Content.Crafting;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Core.Visuals.Forms.FormPalette;

namespace Cultiway.Content.Visuals.Nature;

/// <summary>同一组部件按观察对象组装。采收时仅保留相应部件的几何。</summary>
internal enum NaturalView { Whole, Produce, Side }

/// <summary>灵物谱的参数曲面。局部空间向上为生长方向，分离查看沿各部件自己的方向展开。</summary>
internal sealed partial class NaturalModel : FormGeometry<NaturalModel.Pattern>
{
    private const float Tau = 2 * PI;
    private readonly NaturalForm form;
    private readonly NaturalView view;
    private readonly bool small;
    private Vector3 center;
    private float radius;

    /// <summary>纹路用局部坐标采样，旋转时保持在同一表面。</summary>
    internal enum Pattern { Plain, Leaf, Petal, Prism, Tip, Fruit, Stone, Lacquer, Marrow }
    private static readonly Color32[] Gold = Ramp(0x391c21, 0x984729, 0xe79b35, 0xffdb75, 0xfffbe8);
    private static readonly Color32[] Wood = Ramp(0x151324, 0x532836, 0xad5e3d, 0xe59b5e, 0xffde93);
    private static readonly Color32[] Snow = Ramp(0x122852, 0x1d58a7, 0x36afe9, 0x77eeff, 0xd9ffff, 0xffffff);
    private static readonly Color32[] Violet = Ramp(0x201644, 0x553193, 0x9461dd, 0xe0aeff, 0xfff0ff);
    private static readonly Color32[] Amber = Ramp(0x551827, 0xb63a20, 0xf87b1c, 0xffca42, 0xfff8b5);
    private static readonly Color32[] Ruby = Ramp(0x340d2d, 0x8d1339, 0xe51d45, 0xff6238, 0xffbc8b, 0xfffada);
    private static readonly Color32[] Emerald = Ramp(0x06172e, 0x00435b, 0x008882, 0x0ed4a0, 0x8dffd2, 0xe6fff8);
    private static readonly Color32[] Pearl = Ramp(0x34234e, 0x6962a2, 0x9ea9d8, 0xd9e6ff, 0xfffdeb);
    private static readonly Color32[] Silver = Ramp(0x0b1832, 0x284566, 0x5d90a1, 0xaccfda, 0xe2f6f9, 0xfffffd);
    private static readonly Color32[] Ink = Ramp(0x050e19, 0x0b1e2c, 0x162b40, 0x34576b, 0x7d9198);
    private static readonly Color32[] Purple = Ramp(0x150f2a, 0x272043, 0x503368, 0x8864a8, 0xeec5f7);
    private static readonly Color32[][] Leaves =
    [
        Ramp(0x041934, 0x06334a, 0x05636b, 0x14ae95, 0x57e8bc, 0xcaffbf),
        Ramp(0x09262d, 0x074241, 0x167160, 0x50b477, 0xa8da77, 0xfff8b9), Purple, Silver,
        Ramp(0x061725, 0x083236, 0x125047, 0x25815b, 0x7eb553, 0xd4d664)
    ];
    private static readonly Color32[][] Flowers =
    [
        Ramp(0x621541, 0x9f2054, 0xf03d73, 0xff7194, 0xffb4ba, 0xffe8d9, 0xfffff4),
        Snow, Amber, Violet, Pearl, Ruby, Emerald
    ];
    private static readonly Color32[][] Jewels = [Snow, Violet, Amber, Emerald, Ruby, Pearl];
    private static readonly Color32[][] Rocks = [Ink, Ramp(0x060f1f, 0x12192e, 0x222846, 0x384469, 0x969ec3), Wood, Purple, Silver];
    private static readonly Color32[][] Veins = [Gold, Silver, Ruby, Emerald, Violet];

    /// <summary>从银白角质逐步过渡到带电的青白和紫色。</summary>
    internal static Color32[] HornRamp(int rank) => rank >= 3 ? Violet : rank == 2 ? Snow : Silver;

    /// <summary>按保存的分离形态复原角冠。位 26 起的版本与矿植互斥。</summary>
    internal static NaturalModel Crown(int code, bool small) =>
        new(code & 65535, (code >> 23) & 7, (code >> 16) & 127, true, small);

    /// <summary>机芯和阵心共同从实际材料重建，完整主晶与分枝角按真实包围球落座。</summary>
    private bool Insert(int code, Vector3 pivot, float span)
    {
        var form = new NaturalForm(code);
        NaturalModel piece;
        if (form.Valid && form.Ore) piece = new NaturalModel(form, NaturalView.Produce, small, 7, false, distant);
        else if (code >> 26 == 2) piece = Crown(code, small);
        else return false;
        float scale = span / Max(.001f, 2 * piece.radius);
        Attach(piece, new FormPlacement(piece.center, pivot, Vector3.one * scale, Vector3.zero));
        return true;
    }

    /// <summary>采材与后续工序沿用真实部位的色阶。</summary>
    internal static Color32[] MaterialRamp(Components.MaterialLot lot)
    {
        if (lot.NaturalCode >> 26 == 2) return HornRamp(lot.Rank);
        var source = new NaturalForm(lot.NaturalCode);
        if (!source.Valid) return null;
        if (source.Ore) return lot.NaturalSide ? Veins[source.Base] : Jewels[source.Blade];
        return lot.NaturalSide ? Leaves[source.Base] : Flowers[source.Color];
    }

    /// <summary>阵器的晶心从同一材质取色，按有限色板复用字符串。</summary>
    private static readonly Dictionary<Color32[], string> inks = new();
    internal static string SurfaceInk(Components.MaterialLot material)
    {
        var paint = MaterialRamp(material);
        if (paint == null) return null;
        if (!inks.TryGetValue(paint, out var color)) inks.Add(paint, color = "#" + ColorUtility.ToHtmlStringRGB(paint[21]));
        return color;
    }

    /// <summary>小图降低采样密度，保留所有主要部件和生长方向。近景复用该网格直至换物。</summary>
    internal NaturalModel(NaturalForm form, NaturalView view, bool small, int growth = 7, bool trimmed = false)
        : this(form, view, small, growth, trimmed, false) { }

    internal NaturalModel(NaturalForm form, NaturalView view, bool small, int growth, bool trimmed, bool distant)
    {
        this.distant = distant;
        this.form = form;
        this.view = view;
        this.small = small;
        if (form.Ore) Deposit();
        else Plant(growth, trimmed);
        Fit(view == NaturalView.Side && !form.Ore ? 64 : form.Ore ? 14 : view == NaturalView.Produce ? 38 : 24,
            view == NaturalView.Side && !form.Ore ? 60 - (form.Pose + 1) * 2.4f * Rad2Deg : form.Ore ? -12 : 18);
    }

    private float tilt, bearing;

    /// <summary>各类构造使用同一包围球和观察器，初始角度由主要可见面决定。</summary>
    private void Fit(float pitch, float yaw)
    {
        tilt = pitch;
        bearing = yaw;
        Vector3 low = vertices[0].Position, high = low;
        foreach (var v in vertices)
        {
            low = Vector3.Min(low, v.Position);
            high = Vector3.Max(high, v.Position);
        }
        center = (low + high) * .5f;
        foreach (var v in vertices) radius = Max(radius, (v.Position - center).magnitude);
    }

    private static Vector3 Radial(float angle, float distance, float height, float width = 0) =>
        new(Sin(angle) * distance + Cos(angle) * width, height, Cos(angle) * distance - Sin(angle) * width);

    private void Stem(Vector3 a, Vector3 b, float thickness, Color32[] paint)
    {
        var axis = (b - a).normalized;
        var right = Vector3.Cross(axis, Abs(axis.z) < .9f ? Vector3.forward : Vector3.right).normalized * thickness;
        var side = Vector3.Cross(axis, right);
        Surface(small ? 4 : 7, 1, (u, v) => Vector3.Lerp(a, b, v) + right * Cos(Tau * u) + side * Sin(Tau * u), paint);
    }

    private void Bud(Vector3 point, float width, float height, Color32[] paint, bool fruit = false)
    {
        Surface(small ? 6 : fruit ? 24 : 10, small ? 4 : 10, (u, v) =>
        {
            float a = Tau * u, b = (v - .5f) * PI * .999f;
            float w = fruit ? Pow(Cos(b), .7f) * (1 + .09f * Cos(6 * a)) : Cos(b);
            return point + Radial(a, width * w, height * Sin(b));
        }, paint, fruit ? Pattern.Fruit : Pattern.Plain);
    }
}
