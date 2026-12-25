using Cultiway.Content.Artifacts;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

/// <summary>按外观快照取得实物投影。抽象形体用同一组笔锋、色阶和刻纹，画稿只在首次可见时生成。</summary>
internal sealed class SignArt
{
    private const int Side = 128;
    private readonly PixelSurface page = new(Side, Side);
    private readonly Rgba32[] ink = new Rgba32[8];
    private readonly int mark;
    /// <summary>主形体的可见像素归属。程序笔画与实物投影都进入这一张表。</summary>
    private int[] owners;
    private int stroke;
    private static readonly Color[] colors = {
        new(.92f,.76f,.43f), new(.16f,.87f,.63f), new(1,.61f,.14f), new(.51f,.38f,.98f),
        new(1,.32f,.07f), new(.22f,.79f,1), new(.28f,.45f,.54f), new(.32f,.48f,1),
        new(.92f,.1f,.22f), new(1,.53f,.78f)
    };

    internal static Color Tint(Patina tint) => colors[(int)tint];

    private SignArt(Origin source, Patina tint)
    {
        mark = (source.Pattern != 0 ? source.Pattern : source.Seed) & 65535;
        var tone = Tint(tint);
        for (int i = 0; i < ink.Length; i++)
        {
            var c = i < 4 ? Color.Lerp(new Color(.06f, .055f, .13f), tone, i * .23f) :
                Color.Lerp(tone, new Color(1, 1, .9f), (i - 4) / 3f);
            ink[i] = Rgba(c);
        }
        ink[6] = new Rgba32(255, 211, 116);
    }

    private static Rgba32 Rgba(Color32 c) => new(c.r, c.g, c.b, c.a);

    internal static PixelImage Make(Origin src, Figure part, bool principal, out int[] parts, int pose = 0)
    {
        var art = new SignArt(src, part.Surface);
        var original = art.Project(src, part.Form, principal, pose);
        if (principal && original == null) art.owners = new int[Side * Side];
        parts = art.owners;
        // 原版小帧保留个人轮廓和衣色。裁掉透明边，用同材质的镂空纹章承托，避免硬放大数十倍。
        if (original != null && principal && original.Width < 40)
            original = art.Inlay(original);
        if (original != null && part.Surface == Patina.Natural) return original;
        if (original != null)
        {
            var result = new PixelSurface(original.Width, original.Height);
            for (int y = 0; y < original.Height; y++)
                for (int x = 0; x < original.Width; x++)
                {
                    var c = original.Get(x, y);
                    if (c.A > 0) result.Set(x, y, art.ink[(c.R + 2 * c.G + c.B) / 128].WithAlpha(c.A));
                }
            return result.Capture();
        }
        art.Paint(part.Form);
        return art.page.Capture();
    }

    private PixelImage Inlay(PixelImage image)
    {
        int x0 = image.Width, y0 = image.Height, x1 = -1, y1 = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                if (image.Get(x, y).A == 0) continue;
                x0 = Min(x0, x); x1 = Max(x1, x); y0 = Min(y0, y); y1 = Max(y1, y);
            }
        if (x1 < 0) return image;
        int petals = 8 + 2 * (mark % 3);
        for (int i = 0; i < petals; i++)
        {
            float a = i * 2 * PI / petals;
            var dir = Ray(a);
            Leaf(Mid + dir * 33, Mid + dir * (i % 2 == 0 ? 61 : 53), 6, 1);
            var hinge = Mid + dir * 36;
            Dot(hinge, 5, 0); Dot(hinge, 4, 6); Dot(hinge, 2, 4); Dot(hinge, 1, 7);
        }
        for (int i = 0; i < 540; i++)
        {
            var dir = Ray(i * PI / 270);
            Dot(Mid + dir * 31, 1, 1); Dot(Mid + dir * 30, 0, 6);
            if (i % 9 < 6) Dot(Mid + dir * 45, 0, 5);
        }
        int w = x1 - x0 + 1, h = y1 - y0 + 1;
        int step = Clamp(43 / Max(w, h), 1, 5);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var color = image.Get(x, y);
                if (color.A == 0) continue;
                for (int u = 0; u < step; u++)
                    for (int v = 0; v < step; v++)
                        page.Set(64 + (x - x0) * step - w * step / 2 + u, 64 + (y - y0) * step - h * step / 2 + v, color);
            }
        return page.Capture();
    }

    private PixelImage Project(Origin src, Icon form, bool principal, int pose)
    {
        Color32[] pixels = null;
        NaturalModel model = null;
        if (form == Icon.Relic && src.Item is { } item && ArtifactAppearanceRenderer.TryGetMesh(item, out var mesh))
        {
            var catalog = ArtifactAppearanceCatalogLoader.Current;
            var buffer = principal ? new ArtifactAppearanceRasterizer.SemanticBuffer(Side) : null;
            pixels = ArtifactAppearanceRasterizer.Inspect(mesh, item, catalog.Templates[item.template_key], catalog, Side, 20 + pose * 4, 8 + pose, buffer).Composite;
            if (buffer != null)
            {
                var slots = new System.Collections.Generic.Dictionary<string, int>(System.StringComparer.Ordinal);
                owners = new int[Side * Side];
                for (int j = 0; j < owners.Length; j++)
                {
                    var slot = buffer.Slots[j];
                    if (string.IsNullOrEmpty(slot)) continue;
                    if (!slots.TryGetValue(slot, out int key)) slots.Add(slot, key = slots.Count + 1);
                    owners[j] = key;
                }
            }
        }
        else if (form == Icon.Portrait && src.Dragon != 0)
            model = new NaturalModel(src.Dragon & 65535, (src.Dragon >> 23) & 7, (src.Dragon >> 16) & 63, false, false, bend: pose * .19f);
        else if (form == Icon.Portrait && src.Face != null)
        {
            var face = src.Face;
            if (face.Scholar)
            {
                var dye = ColorAsset.getExistingColorAsset(face.Dye ?? "")?.getColorMainSecond() ?? Color.white;
                var atlas = Cultiway.UI.ActorPortraitStage.PaintPixels(face.Sex == ActorSex.Female, face.Skin, face.Shade, dye);
                if (atlas != null)
                {
                    var rect = Cultiway.UI.ActorPortraitStage.PoseFrame((src.Style == 0 && src.Rank == 3 ? 16 : 0) + pose);
                    var canvas = new PixelSurface(64, 56);
                    for (int y = 0; y < 56; y++)
                        for (int x = 0; x < 64; x++)
                            canvas.Set(x, y, Rgba(atlas[(RoundToInt(rect.y * 224) + y) * 512 + RoundToInt(rect.x * 512) + x]));
                    return canvas.Capture();
                }
            }
            var sprite = src.Face.Render(src.Owner, out var owned);
            if (sprite == null) return null;
            var frame = PixelFxMeshView.SpriteImage(sprite);
            if (owned != null) { Object.Destroy(sprite); Object.Destroy(owned); }
            return frame;
        }
        else if (principal && src.Materials?.Length > 0)
        {
            if (src.Nodes != null && src.Nodes.Length == src.Materials.Length)
                model = new NaturalModel(new InscribedDevice
                {
                    Nodes = src.Nodes,
                    Material = src.Ink,
                    Parts = src.Materials,
                    Folded = src.Folded,
                    Lowered = src.Lowered
                }, false);
            else if (src.Nodes == null)
            {
                var pill = new ElixirInterior(new ElixirProfile(src.Impurity, src.Sustained), src.Materials);
                if (pill.Cores.Length > 0) model = new NaturalModel(pill, true, false);
            }
        }
        if (model != null)
        {
            var camera = new FormObservation(Side);
            camera.Turn(pose * 2.5f, 0);
            pixels = model.SamplePixels(camera);
            if (principal) owners = camera.Owners;
        }
        if (pixels == null) return null;
        for (int i = 0; i < pixels.Length; i++) if (pixels[i].a > 0) page.Set(i % Side, i / Side, Rgba(pixels[i]));
        return page.Capture();
    }

    private static Vector2 Ray(float angle) => new(Cos(angle), Sin(angle));
    private void Dot(Vector2 p, int n, int color)
    {
        int x = RoundToInt(p.x), y = RoundToInt(p.y);
        for (int i = -n; i <= n; i++)
            for (int j = -n; j <= n; j++)
                if (i * i + j * j <= n * n)
                {
                    page.Set(x + i, y + j, ink[color]);
                    if (owners != null && (uint)(x + i) < Side && (uint)(y + j) < Side) owners[(y + j) * Side + x + i] = stroke;
                }
    }

    private void Line(Vector2 a, Vector2 b, int n, int tone)
    {
        int steps = Max(1, CeilToInt(Vector2.Distance(a, b) * 1.3f));
        for (int i = 0; i <= steps; i++) Dot(Vector2.Lerp(a, b, i / (float)steps), n, tone);
    }

    /// <summary>分瓣的外脊、阴面、亮面与金线随曲率一起收尖。</summary>
    private void Leaf(Vector2 a, Vector2 b, float width, float bend)
    {
        stroke++;
        Vector2 axis = (b - a).normalized, side = new(-axis.y, axis.x);
        for (int i = 0; i <= 144; i++)
        {
            float t = i / 144f, h = Sin(t * PI);
            Vector2 p = Vector2.Lerp(a, b, t) + side * (bend * h);
            float w = width * Pow(Max(0, h), .8f) * (1.2f - .44f * t);
            for (int k = -CeilToInt(w); k <= w + 1; k++)
            {
                float m = k / (w + .2f);
                int c = Abs(k) > w - .6f ? 0 : m < -.73f ? 5 : m < -.22f ? 4 : m < 0 ? 3 : m < .56f ? 1 : 2;
                Dot(p + side * k, 0, Abs(m) < .07f || m > .9f ? 6 : t > .86f ? 7 : c);
            }
        }
    }

    private static readonly Vector2 Mid = new(64, 64);

    private void Paint(Icon icon)
    {
        switch (icon)
        {
            case Icon.Peak:
                for (int x = 9; x < 119; x++)
                {
                    int top = RoundToInt(106 - Abs(x - 64) * 1.46f + 7 * Sin(x * .35f) + 3 * Cos(x * 1.1f));
                    for (int y = 21; y < top; y++)
                        page.Set(x, y, ink[top - y < 3 ? 7 : top - y < 10 ? 5 : 1 + (int)(1.5f + 1.45f * Sin((x + y * .3f) * .4f))]);
                }
                break;
            case Icon.Tree:
                Branch(new(64, 10), 1.56f, 36, 4, mark);
                break;
            case Icon.Gate:
                Gate();
                break;
            case Icon.Pearl:
                for (int y = -48; y <= 48; y++)
                    for (int x = -48; x <= 48; x++)
                    {
                        float r = Sqrt(x * x + y * y) / 48;
                        if (r > 1) continue;
                        float a = Atan2(y, x), z = Sqrt(1 - r * r);
                        int n = Clamp((int)(1 + 3 * z + (y - x) * .035f), 0, 5);
                        float spiral = Sin(a * (3 + mark % 5) + r * 12 + 2 * Sin(r * 8 + mark % 9));
                        if (r > .36f && spiral > .96f) n = 6;
                        if (r > .71f && r < .85f && Cos(a * 24 + r * 10) > .7f) n = 5;
                        if (Abs(r - .70f) < .016f || Abs(r - .87f) < .014f) n = 6;
                        if (r < .32f + .14f * Sin(a * 6 + mark)) n = r < .18f ? 7 : 6;
                        if (r < .11f) n = 3;
                        if (r > .9f) n = r > .98f ? 0 : r > .945f ? 6 : 2;
                        if ((x + 18) * (x + 18) + (y - 21) * (y - 21) < 39) n = 7;
                        page.Set(x + 64, y + 64, ink[n]);
                    }
                break;
            case Icon.Flower:
                for (int layer = 0; layer < 3; layer++)
                    for (int j = -3; j <= 3; j++)
                    {
                        int i = j < 0 ? j : 3 - j;
                        var v = Ray(PI * .5f + i * .49f + layer * .08f) * (55 - layer * 10);
                        Leaf(new(64, 40 - layer * 6), new(64 + v.x, 54 + v.y - layer * 8), 14 - layer * 2, i * 1.5f);
                    }
                Dot(new(64, 39), 6, 6); Dot(new(63, 41), 3, 7);
                break;
            case Icon.Wing:
            case Icon.Plume:
                for (int i = 0; i < 9; i++)
                    Leaf(new(15, 18 + i * 3), new(76 + i * 5, 30 + i * 11), 6 + i * .45f, -7 - i * 2);
                Leaf(new(14, 20), new(101, 92), 12, 15);
                break;
            case Icon.Shard:
                Leaf(new(64, 8), new(64, 121), 10, 0);
                break;
            case Icon.Scale:
                for (int i = 0; i < 4; i++) Leaf(new(64, 9 + i * 9), new(64, 113 - i * 6), 39 - i * 10, 0);
                break;
            default:
                int sides = 5 + mark % 5;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * 2 * PI / sides;
                    if (icon == Icon.Seal)
                    {
                        Line(Mid + Ray(a) * 54, Mid + Ray(a + 2 * PI / sides) * 54, 1, 6);
                        Line(Mid + Ray(a) * 46, Mid + Ray(a + 4 * PI / sides) * 46, 1, 3);
                        Dot(Mid + Ray(a) * 54, 4, 1); Dot(Mid + Ray(a) * 54, 2, 7);
                    }
                    Leaf(Mid, Mid + Ray(a) * (icon == Icon.Seal ? 32 : 53), 7, 0);
                }
                Dot(Mid, 10, 6); Dot(Mid, 7, 1); Dot(Mid, 4, 7);
                break;
        }
    }

    private void Branch(Vector2 p, float a, float len, int depth, int salt)
    {
        stroke++;
        Vector2 end = p + Ray(a) * len;
        Line(p, end, depth + 1, 0); Line(p, end, depth, 2); Line(p + Vector2.left * depth, end, 0, 6);
        if (depth > 0)
        {
            for (int i = -1; i <= 1; i++)
                Branch(end, a + i * (.56f + .05f * (salt & 3)), len * .7f, depth - 1, unchecked(salt * 31 + i));
            return;
        }
        for (int i = 0; i < 6; i++)
        {
            var pos = end + Ray(i) * 6;
            Dot(pos, 6, 1); Dot(pos + Vector2.up * 2, 4, 3); Dot(pos + Vector2.up * 4, 2, i % 3 == 0 ? 6 : 5);
        }
    }

    private void Gate()
    {
        for (int s = -1; s <= 1; s += 2)
        {
            stroke++;
            int x = 64 + s * 29;
            Line(new(x, 14), new(x, 82), 5, 0);
            Line(new(x, 14), new(x, 82), 4, 2);
            Line(new(x - 2, 14), new(x - 2, 82), 0, 6);
            for (int i = 0; i < 4; i++)
                Line(new(x - 8, 14 + i * 4), new(x + 8, 14 + i * 4), 1, i % 2 == 0 ? 6 : 3);
            for (int j = 0; j < 2; j++)
            {
                stroke++;
                int y = 72 + j * 21;
                int r = 54 - 15 * j;
                for (int i = 0; i <= r; i++)
                {
                    int bottom = y + RoundToInt(10 * Pow(i / (float)r, 5));
                    int top = bottom + 5 + RoundToInt(17 * Pow(1 - i / (float)r, 2));
                    for (int k = bottom; k < top; k++)
                        page.Set(64 + s * i, k, ink[k == bottom ? 6 : k == top - 1 ? 7 : i % 5 == 0 ? 4 : 1]);
                }
                Vector2 e = new(64 + s * (r - 7), y + 5);
                Line(e, e + Vector2.down * 20, 0, 6);
                Dot(e + Vector2.down * 21, 3, 6); Dot(e + Vector2.down * 21, 1, 7);
            }
        }
        Line(new(30, 62), new(98, 62), 3, 1);
        Line(new(30, 64), new(98, 64), 0, 6);
        Dot(new(64, 64), 12, 6); Dot(new(64, 64), 10, 0); Dot(new(64, 64), 6, 4);
        Dot(new(64, 64), 3, 7);
        // 鸱尾、垂饰和门心取同一枚印记，宗门兴衰只更换外层配景。
        int rays = 5 + mark % 5;
        for (int i = 0; i < rays; i++)
            Line(Mid + Ray(2 * PI * i / rays) * 4, Mid + Ray(2 * PI * i / rays) * 9, 0, 6);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 3; i++)
                Leaf(new(64 + s * (26 + i * 9), 77), new(64 + s * (38 + i * 9), 90 + mark % 9 - i * 3), 2, -s * 2);
            for (int i = 0; i < 5; i++)
            {
                int x = 64 + s * (13 + i * 3);
                int y = 51 - (int)(Sin(i * .72f) * 6);
                Line(new(x, 59), new(x, y), 0, i % 2 == 0 ? 6 : 4);
                Dot(new(x, y), 1, 7);
            }
        }
    }
}
