using Cultiway.Core.Visuals.Forms;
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
    private float expandedSpan;

    /// <summary>根据部位选择观察角度，叶面正对镜头，根座保持竖直。</summary>
    internal void Paint(Texture2D target, int angle, bool opened) =>
        Project(target, angle * 22.5f, 0, opened, null);

    /// <summary>地图只保留颜色，交互视图在同一次深度测试中取得可见部件。</summary>
    internal void Observe(Texture2D target, FormObservation camera) =>
        Project(target, camera.Yaw, camera.Pitch, camera.Opened, camera);

    private void Project(Texture2D target, float yaw, float pitch, bool opened, FormObservation camera)
    {
        Rasterize(target.width, yaw, pitch, opened, camera);
        target.SetPixels32(colors);
        target.Apply(false, small);
    }

    /// <summary>叠加到原版帧时直接使用像素和可见部件，避免上传后回读。</summary>
    internal Color32[] SamplePixels(FormObservation camera)
    {
        Rasterize(RoundToInt(Sqrt(camera.Owners.Length)), camera.Yaw, camera.Pitch, camera.Opened, camera);
        return colors;
    }

    /// <summary>纹样沿用物种的整株投影。</summary>
    internal Color32[] Imprint(int width)
    {
        Rasterize(width, 0, 0, false, null);
        return colors;
    }

    /// <summary>只在需要演化时建立部位索引，普通图鉴和战斗不持有姿态缓存。</summary>
    internal FormGrowth Rig()
    {
        var rig = new FormGrowth(vertices.Count);
        // 一个曲面内的三角形共用顶点。沿用原面顺序以保持关节的生成次序。
        var bound = new bool[vertices.Count];
        void Bind(int i, int owner)
        {
            if (bound[i]) return;
            bound[i] = true;
            rig.Bind(i, owner, vertices[i].Position);
        }
        foreach (var face in faces)
        {
            Bind(face.A, face.Owner);
            Bind(face.B, face.Owner);
            Bind(face.C, face.Owner);
        }
        return rig.Seal();
    }

    internal Color32[] Evolve(int width, float yaw, FormGrowth rig)
    {
        Rasterize(width, yaw, 0, false, null, rig);
        return colors;
    }

    /// <summary>地图用高分辨率取样后合并到树木的像素网格，保留细茎和晶尖，透明处不加轮廓。</summary>
    internal float PaintMap(Texture2D target)
    {
        Rasterize(32, 0, 0, false, null, outline: false);
        int side = target.width;
        var pixels = new Color32[side * side];
        int bottom = side;
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            int x0 = x * size / side, x1 = (x + 1) * size / side;
            int y0 = y * size / side, y1 = (y + 1) * size / side;
            int r = 0, g = 0, b = 0, count = 0;
            for (int j = y0; j < y1; j++)
            for (int i = x0; i < x1; i++)
            {
                var c = colors[j * size + i];
                if (c.a == 0) continue;
                r += c.r;
                g += c.g;
                b += c.b;
                count++;
            }
            if (count * 4 < (x1 - x0) * (y1 - y0)) continue;
            pixels[y * side + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
            bottom = Min(bottom, y);
        }
        target.SetPixels32(pixels);
        target.Apply(false, true);
        return bottom / (float)side;
    }

    private void Rasterize(int width, float yaw, float pitch, bool opened, FormObservation camera,
        FormGrowth rig = null, bool outline = true)
    {
        size = width;
        screen ??= new Sample[vertices.Count];
        colors ??= new Color32[size * size];
        depths ??= new float[size * size];
        System.Array.Clear(colors, 0, colors.Length);
        for (int i = 0; i < depths.Length; i++) depths[i] = -100f;
        var rotation = Quaternion.AngleAxis(tilt + pitch, Vector3.right) * Quaternion.AngleAxis(bearing + yaw, Vector3.up);
        float span = opened && expandedSpan > 0 ? expandedSpan : 2 * radius + (opened ? 1.34f : 0);
        float scale = (size - 3) / span;
        var origin = new Vector3(.5f, .5f, 0) * (size - 1);
        for (int i = 0; i < vertices.Count; i++)
        {
            var v = vertices[i];
            var local = v.Position;
            var normal = v.Normal;
            float heat = 0;
            if (rig != null)
            {
                rig.Select(i);
                local = rig.Move(local, ref normal, out heat);
            }
            var point = rotation * (local - center + (opened ? v.Offset : Vector3.zero));
            rig?.Track(point / span);
            var n = rotation * normal;
            if (n.z < 0) n = -n;
            float value = .34f + .41f * (-.54f * n.x + .76f * n.y + .37f * n.z) + .2f * Pow(1 - n.z, 3);
            value += .36f * Pow(Max(0, -.33f * n.x + .49f * n.y + .805f * n.z), 22);
            screen[i] = new Sample(origin + new Vector3(point.x * scale, point.y * scale, point.z), v.Uv, value + heat);
        }
        if (camera != null) System.Array.Clear(camera.Owners, 0, colors.Length);
        foreach (var face in faces) Draw(face, camera?.Owners);
        for (int i = size + 1; i < depths.Length - size - 1; i++)
        {
            float near = Max(Max(depths[i - 1], depths[i + 1]), Max(depths[i - size], depths[i + size]));
            if (depths[i] < -99)
            {
                if (outline && near > -99) colors[i] = new Color32(6, 16, 28, 215);
            }
            else if (near - depths[i] > Max(.095f, 2f / scale))
            {
                var c = colors[i];
                colors[i] = new Color32((byte)(c.r * .71f), (byte)(c.g * .71f), (byte)(c.b * .71f), 255);
            }
        }
        camera?.Outline(colors);
    }

    /// <summary>在同一深度缓冲内处理交错的叶片和晶簇，按表面坐标画纹路。</summary>
    private void Draw(Face face, int[] owners)
    {
        var a = screen[face.A];
        var b = screen[face.B];
        var c = screen[face.C];
        var raster = new FormRaster(a.Point, b.Point, c.Point, size, depths);
        while (raster.Next())
        {
            float w = raster.A, u = raster.B, v = raster.C;
            int pixel = raster.Index;
            if (owners != null) owners[pixel] = face.Owner;
            var uv = a.Uv * w + b.Uv * u + c.Uv * v;
            float shade = a.Value * w + b.Value * u + c.Value * v;
            colors[pixel] = SampleColor(face, uv, shade);
        }
    }

    /// <summary>空间网格和原版投影在同一局部表面取材质。</summary>
    private Color32 SampleColor(Face face, Vector2 uv, float shade)
    {
        var paint = face.Paint;
        float edge = Abs(uv.x * 2 - 1);
        switch (face.Texture)
        {
            case Pattern.Lacquer:
                float swirl = 12 * uv.x + 2.7f * Sin(16 * uv.y + 9 * uv.x);
                float curl = Sin(32 * uv.y + swirl + .47f * Cos(31 * uv.x));
                float fleck = Sin(137 * uv.y + 57 * uv.x) * Cos(223 * uv.x - 93 * uv.y);
                shade += .043f * fleck + .08f * curl + .04f * Sin(212 * uv.y + swirl);
                if (fleck > 1 - .64f * grit) { paint = Wood; shade *= .68f; }
                else if (curl > .982f && Cos(7 * uv.x - 5 * uv.y) > -.4f) paint = Gold;
                break;
            case Pattern.Marrow:
                shade += .055f * Sin(18 * uv.x + 2 * Cos(13 * uv.y)) + .06f * Cos(32 * uv.y) + .07f * (1 - uv.y);
                break;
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
        return paint[Clamp((int)(shade * 31), 0, 31)];
    }
}
