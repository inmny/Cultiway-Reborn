using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>每次转动只重投影已建成的顶点。地图和背包只保留成图。</summary>
    private readonly struct Sample(Vector3 point, Vector2 uv, float value)
    {
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Uv = uv;
        internal readonly float Value = value;
    }
    private Sample[] screen;
    private Color32[] colors;
    private float[] depths;
    private int size;

    /// <summary>根据部位选择观察角度，叶面正对镜头，根座保持竖直。</summary>
    internal void Paint(Texture2D target, int angle, bool opened)
    {
        size = target.width;
        screen ??= new Sample[vertices.Count];
        colors ??= new Color32[size * size];
        depths ??= new float[size * size];
        System.Array.Clear(colors, 0, colors.Length);
        for (int i = 0; i < depths.Length; i++) depths[i] = -100f;
        float tilt = view == NaturalView.Side && !form.Ore ? 64 : form.Ore ? 14 : view == NaturalView.Produce ? 38 : 24;
        float bearing = view == NaturalView.Side && !form.Ore ? 60 - (form.Pose + 1) * 2.4f * Rad2Deg : form.Ore ? -12 : 18;
        var rotation = Quaternion.AngleAxis(tilt, Vector3.right) * Quaternion.AngleAxis(bearing + angle * 22.5f, Vector3.up);
        float scale = (size - 3) / (2 * radius + (opened ? 1.34f : 0));
        var origin = new Vector3(.5f, .5f, 0) * (size - 1);
        for (int i = 0; i < vertices.Count; i++)
        {
            var v = vertices[i];
            var point = rotation * (v.Position - center + (opened ? v.Offset : Vector3.zero));
            var n = rotation * v.Normal;
            if (n.z < 0) n = -n;
            float value = .34f + .41f * (-.54f * n.x + .76f * n.y + .37f * n.z) + .2f * Pow(1 - n.z, 3);
            value += .36f * Pow(Max(0, -.33f * n.x + .49f * n.y + .805f * n.z), 22);
            screen[i] = new Sample(origin + new Vector3(point.x * scale, point.y * scale, point.z), v.Uv, value);
        }
        foreach (var face in faces) Draw(face);
        for (int i = size + 1; i < depths.Length - size - 1; i++)
        {
            float near = Max(Max(depths[i - 1], depths[i + 1]), Max(depths[i - size], depths[i + size]));
            if (depths[i] < -99)
            {
                if (near > -99) colors[i] = new Color32(6, 16, 28, 215);
            }
            else if (near - depths[i] > Max(.095f, 2f / scale))
            {
                var c = colors[i];
                colors[i] = new Color32((byte)(c.r * .71f), (byte)(c.g * .71f), (byte)(c.b * .71f), 255);
            }
        }
        target.SetPixels32(colors);
        target.Apply(false, small);
    }

    /// <summary>在同一深度缓冲内处理交错的叶片和晶簇，按表面坐标画纹路。</summary>
    private void Draw(Face face)
    {
        var a = screen[face.A];
        var b = screen[face.B];
        var c = screen[face.C];
        var dx = b.Point - a.Point;
        var dy = c.Point - a.Point;
        float area = dx.x * dy.y - dx.y * dy.x;
        if (Abs(area) < .00001f) return;
        int left = Max(0, CeilToInt(Min(a.Point.x, Min(b.Point.x, c.Point.x))));
        int right = Min(size - 1, FloorToInt(Max(a.Point.x, Max(b.Point.x, c.Point.x))));
        int bottom = Max(0, CeilToInt(Min(a.Point.y, Min(b.Point.y, c.Point.y))));
        int top = Min(size - 1, FloorToInt(Max(a.Point.y, Max(b.Point.y, c.Point.y))));
        for (int y = bottom; y <= top; y++)
        for (int x = left; x <= right; x++)
        {
            float u = ((x - a.Point.x) * dy.y - (y - a.Point.y) * dy.x) / area;
            float v = ((y - a.Point.y) * dx.x - (x - a.Point.x) * dx.y) / area;
            float w = 1 - u - v;
            if (u < -.00001f || v < -.00001f || w < -.00001f) continue;
            int pixel = x + y * size;
            float depth = a.Point.z + u * dx.z + v * dy.z;
            if (depth < depths[pixel]) continue;
            depths[pixel] = depth;
            var uv = a.Uv * w + b.Uv * u + c.Uv * v;
            float shade = a.Value * w + b.Value * u + c.Value * v;
            var paint = face.Paint;
            float edge = Abs(uv.x * 2 - 1);
            switch (face.Texture)
            {
                case Pattern.Leaf:
                    if (edge < .06f && form.Latest > 0) paint = Jewels[form.Latest - 1];
                    shade += edge > .94f || edge < .06f ? .21f : .15f * uv.y - .09f + (Abs(Sin(17 * uv.y - 4 * edge)) < .16f ? .1f : 0);
                    break;
                case Pattern.Petal:
                    if (form.Latest > 0 && (edge > .9f || uv.y > .93f)) paint = Jewels[form.Latest - 1];
                    shade += edge > .95f || uv.y > .95f ? .3f : -.15f + .27f * uv.y + .06f * Cos(edge * 11) + .04f * Cos(edge * 27 - uv.y * 3);
                    break;
                case Pattern.Fruit:
                    if (Abs(Sin(uv.x * PI * 6)) < .135f) paint = form.Latest > 0 ? Jewels[form.Latest - 1] : Gold;
                    shade += .21f * uv.y - .06f;
                    break;
                case Pattern.Prism:
                    shade += uv.x < .04f || uv.y > .974f ? .32f : .2f * uv.y - .13f + .09f * Sin(12 * uv.y + uv.x);
                    break;
                case Pattern.Tip:
                    shade += uv.x < .03f || 1 - uv.x - uv.y < .02f ? .29f : .12f * uv.y - .14f + .065f * Sin(15 * (uv.y - uv.x));
                    break;
                case Pattern.Stone:
                    shade += .048f * Cos(16 * uv.y + 3 * uv.x) - .05f;
                    break;
            }
            colors[pixel] = paint[Clamp((int)(shade * 31), 0, 31)];
        }
    }
}
