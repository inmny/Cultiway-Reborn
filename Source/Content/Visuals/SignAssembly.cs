using System.Collections.Generic;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.OpportunityWorld;

namespace Cultiway.Content.Visuals;

/// <summary>从可见部件取得局部笔画和发光前沿。定稿、装配与消散共用同一批像素，不逐帧重画模型。</summary>
internal sealed class SignAssembly
{
    /// <summary>一种结构可以接受不同的动势。几何决定生长方向，动势决定部件如何抵达。</summary>
    private enum Path { Axial, Radial, Bud, Pillar, Serpentine, Branch }

    /// <summary>每个可见片段有原位、表面金线和独立出现时间。</summary>
    private readonly struct Facet(PixelImage body, PixelImage rim, Vector2 center, float order, Vector2 outward)
    {
        internal readonly PixelImage Body = body, Rim = rim;
        internal readonly Vector2 Center = center, Outward = outward;
        internal readonly float Order = order;
    }

    /// <summary>扫描阶段的最小裁剪框，避免一片花瓣占用一整幅图。</summary>
    private sealed class Area(int x, int y)
    {
        internal int Left = x, Right = x, Bottom = y, Top = y;
        internal void Include(int u, int v)
        {
            Left = Min(Left, u); Right = Max(Right, u); Bottom = Min(Bottom, v); Top = Max(Top, v);
        }
    }

    private readonly Path path;
    private readonly Facet[] pieces;
    private readonly PixelImage image;
    /// <summary>只在成形稳定后按需取同一模型的少数姿态，不复写原始网格与部件。</summary>
    private readonly PixelImage[] poses;
    private readonly Origin sourceInfo;
    private readonly Figure main;
    /// <summary>实际轮廓上的最高、最外和最长轴端点。</summary>
    internal readonly Vector2 Crown, Edge, Tip;
    internal int Count => pieces.Length;
    internal bool Slim => path == Path.Axial;

    /// <summary>一次提取 128 像素内的方向和部件归属。主轴由实物轮廓决定。</summary>
    internal SignAssembly(PixelImage source, int[] owners, Origin origin, Figure part)
    {
        var form = part.Form;
        bool articulated = origin.Dragon != 0;
        sourceInfo = origin;
        main = part;
        if (articulated || origin.Item.HasValue && form == Icon.Relic || origin.Materials != null ||
            origin.Face?.Scholar == true) poses = new PixelImage[9];
        image = source;
        path = form switch
        {
            Icon.Pearl or Icon.Seal or Icon.Star => Path.Radial,
            Icon.Flower or Icon.Wing or Icon.Plume => Path.Bud,
            Icon.Relic or Icon.Shard => Path.Axial,
            Icon.Tree => Path.Branch,
            _ when articulated => Path.Serpentine,
            _ => Path.Pillar
        };
        int w = image.Width, h = image.Height;
        Vector2 Point(int x, int y) => new((x + .5f - w * .5f) / w, (y + .5f - h * .5f) / w);
        float xx = 0, xy = 0, yy = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (image.Get(x, y).A < 50) continue;
                var p = Point(x, y);
                if (p.y > Crown.y) Crown = p;
                if (p.x > Edge.x) Edge = p;
                xx += p.x * p.x; xy += p.x * p.y; yy += p.y * p.y;
            }
        float angle = .5f * Atan2(2 * xy, xx - yy);
        Vector2 axis = new(Cos(angle), Sin(angle));
        if (axis.y > 0) axis = -axis;
        int[] tags = new int[w * h];
        var bounds = new Area[24];
        float far = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                if (image.Get(x, y).A == 0) continue;
                var p = Point(x, y);
                float along = Vector2.Dot(axis, p);
                if (along > far) { Tip = p; far = along; }
                int owner = owners?[idx] ?? 0;
                float progress = path switch
                {
                    Path.Radial => p.magnitude * 1.86f,
                    Path.Bud => owner > 0 ? .12f + Repeat(owner * .381966f, 1) * .79f : p.magnitude,
                    Path.Axial => .5f + along,
                    Path.Serpentine => .5f + p.x * .8f + p.y * .33f,
                    Path.Branch => .42f + p.y + .16f * Abs(p.x),
                    _ => .5f + p.y
                };
                // 保留实物槽位差异，分段边界顺着纹理略有起伏。
                float offset = path == Path.Bud ? 0 : Sin(x * .28f + y * .17f) * .023f + Sin(owner * 3.8f) * .061f;
                // 沿同一根枝、药芯和器官留出成片的实体，避免剪成整齐的横条。
                if (path is Path.Radial or Path.Pillar or Path.Serpentine)
                {
                    float contour = Sin(Atan2(p.y, p.x) * 5 + p.magnitude * 9);
                    offset += .075f * contour + .051f * Sin(x * .21f - y * .14f);
                    if (owner > 0) progress = progress * .63f + .37f * Repeat(owner * .616f, 1);
                }
                int tag = Clamp((int)((progress + offset) * bounds.Length), 0, bounds.Length - 1);
                tags[idx] = tag;
                (bounds[tag] ??= new Area(x, y)).Include(x, y);
            }
        var list = new List<Facet>(24);
        for (int tag = 0; tag < bounds.Length; tag++)
        {
            var box = bounds[tag];
            if (box == null) continue;
            int width = box.Right - box.Left + 1, height = box.Top - box.Bottom + 1;
            var body = new PixelSurface(width, height);
            var line = new PixelSurface(width, height);
            for (int y = box.Bottom; y <= box.Top; y++)
                for (int x = box.Left; x <= box.Right; x++)
                {
                    int i = y * w + x;
                    if (tags[i] != tag) continue;
                    var pixel = image.Get(x, y);
                    if (pixel.A == 0) continue;
                    int u = x - box.Left, v = y - box.Bottom;
                    body.Set(u, v, pixel);
                    bool edge = x == 0 || x == w - 1 || y == 0 || y == h - 1 || tags[i - 1] != tag || tags[i + 1] != tag ||
                        tags[i + w] != tag || tags[i - w] != tag || image.Get(x, y + 1).A == 0;
                    if (edge || pixel.R + pixel.G + pixel.B > 635)
                        line.Set(u, v, new Rgba32(255, 255, 255, edge ? pixel.A : (byte)(pixel.A / 2)));
                }
            var center = (Point(box.Left, box.Bottom) + Point(box.Right, box.Top)) * .5f;
            var dir = center.sqrMagnitude > .001f ? center.normalized : new Vector2(Cos(tag * 2.4f), Sin(tag * 2.4f));
            list.Add(new Facet(body.Capture(), line.Capture(), center, tag / 23f, dir));
        }
        pieces = list.ToArray();
    }

    /// <summary>按轮廓定位，不把所有尖端退化成正上方。</summary>
    internal Vector2 Mount(Port port, int side) => port switch
    {
        Port.Tip => Tip,
        Port.Crown => Crown,
        Port.Edge => new(Edge.x * side, Edge.y),
        Port.Outlet => Vector2.down * Max(.1f, Crown.y * .75f),
        Port.Surface => Edge * .52f,
        _ => Vector2.zero
    };

    /// <summary>先交代部件来源，再接合。稳定时只画完整原稿和贯通中的表面光带。</summary>
    internal void Draw(MapSpriteEffects air, Vector2 center, Vector2 foot, float width, Passage beat,
        float phase, Color glow, float alpha, bool detailed)
    {
        float grow = beat.Grow(phase), leave = beat.Leave(phase);
        bool stable = grow >= 1 && leave <= 0;
        float unit = width / image.Width;
        float front = (phase - beat.Ready) / (beat.Release - beat.Ready);
        if (stable)
        {
            int frame = poses != null ? RoundToInt(8 * Sin(PI * Clamp01(front))) : 0;
            var pose = frame == 0 ? image : poses[frame] ??= SignArt.Make(sourceInfo, main, true, out _, frame);
            air.Stamp(pose, center, width, new Color(1, 1, 1, alpha));
            if (frame != 0)
            {
                // 亮点从表面下方扫至上沿，保留旋转后的真实明暗。
                float y = Min(.98f, front) * pose.Height;
                int row = Clamp((int)y, 0, pose.Height - 1);
                for (int x = 0; x < pose.Width; x += 3)
                {
                    var color = pose.Get(x, row);
                    if (color.A < 100 || color.R + color.G + color.B < 295) continue;
                    var v = center + new Vector2(x - pose.Width * .5f, y - pose.Height * .5f) * unit;
                    var sparkle = glow;
                    sparkle.a = alpha * Sin(front * PI) * .68f;
                    air.Stamp(CultivationInk.Star, v, unit * 4, sparkle);
                }
                return;
            }
        }
        foreach (var piece in pieces)
        {
            float order = piece.Order;
            float start = SmoothStep(0, 1, InverseLerp(order * .65f, order * .65f + .35f, grow));
            float edge = Clamp01((grow - order * .65f) / FormFormation.TipSpan);
            bool breaks = beat.Motion is Gesture.Fade or Gesture.Burst;
            float last = breaks ? 1 - order : order;
            float end = SmoothStep(0, 1, InverseLerp(last * .51f, last * .51f + .49f, leave));
            if (start <= 0 || end >= 1) continue;
            float meet = 1 - start;
            float amount = alpha * edge * (1 - end * end);
            float spin = 0;
            Vector2 pos = center + piece.Center * width;
            if (!stable)
            {
                float fold = path == Path.Bud ? 1.1f : .34f;
                var launch = beat.Motion switch
                {
                    Gesture.Descend => Vector2.up * .68f,
                    Gesture.Gather => piece.Outward * .91f,
                    Gesture.Burst => -piece.Center * .8f,
                    Gesture.Open => -piece.Center * fold,
                    Gesture.Fade => Vector2.zero,
                    _ => Vector2.down * (.28f + piece.Center.y * .48f)
                };
                if (path is Path.Radial or Path.Pillar or Path.Serpentine)
                {
                    float phaseAngle = order * 39.7f;
                    launch = launch * .36f + new Vector2(Cos(phaseAngle), Sin(phaseAngle)) * .22f;
                }
                pos += width * launch * meet;
                if (path == Path.Bud) spin = meet * piece.Center.x * 137;
                if (breaks)
                {
                    pos += width * (piece.Outward * (.32f * end) + Vector2.down * (end * end * .58f));
                    spin += Sin(order * 33) * end * 91;
                }
                else
                {
                    pos = Vector2.Lerp(pos, foot, end);
                    pos += width * .09f * Sin(end * PI) * piece.Outward;
                }
                float size = piece.Body.Width * unit * (1 - meet * .39f) * (1 - end * .67f);
                air.Stamp(piece.Body, pos, size, new Color(1, 1, 1, amount), spin);
            }
            float shine = stable ? Clamp01(1 - Abs(order - front) * 7) : Clamp01((meet + end) * 3);
            if (shine < .02f || !detailed) continue;
            var color = Color.Lerp(glow, Color.white, shine * .76f);
            color.a = amount * shine;
            air.Stamp(piece.Rim, pos, piece.Body.Width * unit * (1 - meet * .39f) * (1 - end * .67f), color, spin);
            if (!stable && shine > .65f)
                air.Stamp(CultivationInk.Star, pos, width * .049f, color);
        }
    }
}
