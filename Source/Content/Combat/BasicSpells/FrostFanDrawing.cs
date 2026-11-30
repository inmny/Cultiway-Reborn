using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FrostFanCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿实际霜锋分批抬起冰晶，高棱先裂出断面，再落下细屑。</summary>
internal sealed class FrostFanDrawing : IDisposable
{
    /// <summary>地面和晶面使用同一套世界像素尺寸。</summary>
    private const int Density = 12;
    private const int GateCanvasSize = 432;
    private const float GateAppearance = 7f;

    /// <summary>晶面抬起、破裂和碎屑收完所需的世界秒数。</summary>
    private const float RiseTime = .074f, FractureAt = .122f, ChipTime = .30f;

    /// <summary>脚下锋缘和预警沿用原有的低亮色。</summary>
    private const string Rim = "#20364e", Shade = "#365e7d", Track = "#69afcb", Warning = "#abdfeb";

    /// <summary>晶体背光面、亮青本色、透亮的棱面和极短的冷白闪光。</summary>
    private const string DeepIce = "#357da5", Cyan = "#64deef", Face = "#a8f2fa", Edge = "#ddfbff", Glint = "#f6ffff";

    /// <summary>近处只起两棱，往外逐批增密，最高的一批在扇形中后段。</summary>
    private static readonly (float Depth, int Count, float Height)[] Rows =
    [
        (.98f, 2, .48f),
        (1.92f, 3, .73f),
        (3.04f, 4, .96f),
        (4.33f, 5, .86f)
    ];

    /// <summary>一次固定的结晶位置、左右根脚和高度。</summary>
    /// <param name="foot">晶面起拱的实际地面点。</param>
    /// <param name="left">根脚的一端。</param>
    /// <param name="right">根脚的另一端。</param>
    /// <param name="born">该段被霜锋扫到的世界秒数。</param>
    /// <param name="height">这一棱露出地面的最大高度。</param>
    /// <param name="index">在本次施放内固定的碎裂序号。</param>
    private readonly struct Crystal(Vector2 foot, Vector2 left, Vector2 right, float born, float height, int index)
    {
        /// <summary>地面的起拱点与晶面两端。</summary>
        internal readonly Vector2 Foot = foot, Left = left, Right = right;
        /// <summary>起拱时点和晶体最大高度。</summary>
        internal readonly float Born = born, Height = height;
        /// <summary>用于重现同一棱碎片的序号。</summary>
        internal readonly int Index = index;
    }

    /// <summary>色带和影子贴地，抬起的大片冰面排在人物后方。</summary>
    private readonly PixelWorldCanvas ground, raised;

    /// <summary>四错拍晶面和已经确认的触脚碎屑。</summary>
    private readonly List<Crystal> crystals = new();
    private readonly List<(Vector2 Point, float At)> contacts = new();

    /// <summary>绘制时共用地块许可，避免把有效锋画到水和禁用地块。</summary>
    private readonly Func<Vector2, bool> allowsGround;
    private readonly Dictionary<Vector2Int, bool> groundCells = new();

    /// <summary>实际起脚、出手方向、横向、对齐的画布中心及单次种子。</summary>
    private readonly Vector2 origin, forward, side, centre;
    private readonly int seed;

    /// <summary>真实锋宽、晶面增长与画布范围各自按用途取值。</summary>
    private readonly float scale, peak, growth, hold;
    private readonly int size;
    private readonly SpellAppearance appearance;

    /// <summary>阵势只留已经扫完的冰脊坐标。下一拍用自己的画布重画，退出后无独立画层。</summary>
    private readonly struct GateRidge(Vector2 origin, Vector2 forward, float scale, float height, int seed)
    {
        internal readonly Vector2 Origin = origin, Forward = forward;
        internal readonly float Scale = scale, Height = height;
        internal readonly int Seed = seed;
    }

    /// <summary>同一次重叠去重的阵势共用冰脊记录。记录随该阵势释放。</summary>
    private static readonly ConditionalWeakTable<SpellPatternTargets, List<GateRidge>> GateRidges = new();
    private readonly List<GateRidge> gate;
    private readonly GateRidge ridge;
    private readonly int earlierRidges;
    private bool ridgeRecorded;

    /// <summary>巨相额外留一拍给高棱断裂，避免余势被施放提前切掉。</summary>
    internal float Finish => FinishAt + hold;

    internal void Offset(Vector2 offset)
    {
        ground.Place(centre + offset, false);
        raised.Place(centre + offset, false);
    }

    /// <summary>在世界像素网格创建地面与晶面画层，并沿真实前锋排好晶脚。</summary>
    /// <param name="parent">本次施放的画层根。</param>
    /// <param name="origin">固定的起脚点。</param>
    /// <param name="forward">实际推进方向。</param>
    /// <param name="side">与推进垂直的横向。</param>
    /// <param name="seed">本次施放固定的随机种子。</param>
    /// <param name="allowsGround">判定实际地表和任务许可的入口。</param>
    /// <param name="scale">地面锋缘的实际倍率。</param>
    /// <param name="appearance">冰棱外观的目标倍率与增长时间。</param>
    /// <param name="targets">同次阵势的共同目标记录，用于区分冰门的各次扫锋。</param>
    internal FrostFanDrawing(Transform parent, Vector2 origin, Vector2 forward, Vector2 side, int seed,
        Func<Vector2, bool> allowsGround, float scale, SpellAppearance appearance, SpellPatternTargets targets)
    {
        this.origin = origin;
        this.forward = forward;
        this.side = side;
        this.seed = seed;
        this.allowsGround = allowsGround;
        this.scale = scale;
        this.appearance = appearance;
        bool iceGate = targets != null && appearance.Target >= GateAppearance;
        peak = Clamp(appearance.Target, 1f, iceGate ? 10f : 6f);
        growth = peak > 1f ? Clamp(appearance.Seconds > 0f ? appearance.Seconds : .22f, .08f, .32f) : RiseTime;
        hold = peak > 1f ? growth + .12f : 0f;
        size = iceGate ? GateCanvasSize : peak > 1f || scale > 1f ? 288 : 112;
        if (iceGate)
        {
            gate = GateRidges.GetOrCreateValue(targets);
            earlierRidges = gate.Count;
            ridge = new GateRidge(origin, forward, scale, peak, seed);
        }
        Vector2 middle = (origin + forward * (FrostFanCast.Range * scale * .5f) + Vector2.up * (peak - 1f) * .65f) * Density;
        centre = new Vector2(Round(middle.x), Round(middle.y)) / Density;
        ground = new PixelWorldCanvas(parent, "霜棘 · 地面薄锋", RenderSortingLayerNames.Objects_4, -104,
            size, size, Density);
        raised = new PixelWorldCanvas(parent, "霜棘 · 拱晶碎面", RenderSortingLayerNames.Objects_4, -62,
            size, size, Density);
        ground.Place(centre, false);
        raised.Place(centre, false);

        foreach (var row in Rows)
        for (int part = 0; part < row.Count; part++)
        {
            int index = crystals.Count;
            float edgeA = Lerp(-.95f, .95f, part / (float)row.Count);
            float edgeB = Lerp(-.95f, .95f, (part + 1f) / row.Count);
            float lane = Lerp(edgeA, edgeB, Lerp(.34f, .66f, Noise(index, 0)));
            float depth = row.Depth + Lerp(-.08f, .08f, Noise(index, 1));
            float born = Lerp(ReleaseAt, FrontUntil, InverseLerp(StartDepth, FrostFanCast.Range, depth));
            float height = row.Height * (part % 2 == 0
                ? Lerp(.86f, 1f, Noise(index, 2)) : Lerp(.53f, .71f, Noise(index, 2)));
            crystals.Add(new Crystal(WorldAt(depth - .11f, lane), WorldAt(depth - .075f, edgeA),
                WorldAt(depth - .075f, edgeB), born, height, index));
        }
        crystals.Sort(static (left, right) => right.Foot.y.CompareTo(left.Foot.y));
    }

    /// <summary>额外的冰屑只在真实触脚处散开。</summary>
    /// <param name="point">确认后的世界接触点。</param>
    /// <param name="at">帧间算出的实际接触时间。</param>
    internal void MarkContact(Vector2 point, float at) => contacts.Add((point, at));

    /// <summary>先给出实际方向和锋缘，再画依次破裂的冰面，最后落下飞屑。</summary>
    /// <param name="time">距受理经过的世界秒数。</param>
    internal void Draw(float time)
    {
        ground.Clear();
        raised.Clear();
        groundCells.Clear();
        if (gate != null) DrawGate(time);
        if (time < ReleaseAt) DrawWarning(time / ReleaseAt);
        else
        {
            if (peak > 1f) DrawIceEscarpment(time);
            if (time <= FrontUntil)
            {
                float depth = FrontAt(time);
                Ribbon(depth, depth - FrontWidth, Track, .58f);
                Ribbon(depth - .028f, depth - FrontWidth * .72f, Warning, .42f);
            }

            foreach (Crystal crystal in crystals)
            {
                float age = time - crystal.Born;
                if (age < 0f || age >= FractureAt + hold + .022f + ChipTime || !IsGround(crystal.Foot)) continue;
                DrawCrystal(crystal, age);
            }
            for (int index = 0; index < contacts.Count; index++)
            {
                var contact = contacts[index];
                float age = time - contact.At;
                if (age >= 0f && age < .16f) DrawContact(contact.Point, age, 32 + index);
            }
        }

        ClipGround();
        ground.Publish();
        raised.Publish();
    }

    /// <summary>首阵从中央升起，侧翼沿后两阵实际朝向接上。前两拍的冰脊留到最后一阵合拢后再退。</summary>
    /// <param name="time">本份霜棘自起手后经过的世界秒数。</param>
    private void DrawGate(float time)
    {
        if (!ridgeRecorded && time >= FrontUntil)
        {
            gate.Add(ridge);
            ridgeRecorded = true;
        }

        for (int index = 0; index <= earlierRidges; index++)
        {
            bool current = index == earlierRidges;
            GateRidge section = current ? ridge : gate[index];
            float grow = current ? SmoothStep(0f, 1f, InverseLerp(FrontUntil, FrontUntil + .28f, time)) : 1f;
            float erode = earlierRidges < 2 ? 0f : SmoothStep(0f, 1f,
                InverseLerp(Finish - .38f + .05f * (2 - index), Finish - .02f, time));
            if (grow <= 0f || erode >= 1f) continue;
            DrawGateRidge(section, grow, erode);
        }
    }

    /// <summary>用重叠的整块暗底、冷青断面和亮色棱线立起冰脊，崩落时先失去棱线再退去基座。</summary>
    /// <param name="section">这一扇曾扫过的方向和实际尺寸。</param>
    /// <param name="grow">冰脊沿锋展开并向上长高的进度。</param>
    /// <param name="erode">最后一拍塌回地面的进度。</param>
    private void DrawGateRidge(GateRidge section, float grow, float erode)
    {
        Vector2 across = new(-section.Forward.y, section.Forward.x);
        Vector2 At(float depth, float lane)
        {
            Vector2 edge = EdgeAt(depth, lane) * section.Scale;
            return section.Origin + section.Forward * edge.x + across * edge.y;
        }

        const int facets = 10;
        for (int index = 0; index < facets; index++)
        {
            float lane = -1f + (index + .5f) * 2f / facets;
            float wing = Abs(lane);
            float lift = SmoothStep(0f, 1f, InverseLerp(wing * .41f, .70f + wing * .25f, grow));
            float collapse = SmoothStep(0f, 1f, InverseLerp((1f - wing) * .18f, 1f, erode));
            float opacity = lift * (1f - collapse);
            if (opacity <= 0f) continue;

            Vector2 left = At(4.54f, lane - .10f), right = At(4.54f, lane + .10f);
            Vector2 foot = At(4.54f, lane), rear = At(3.16f, lane);
            if (!IsGround(left) || !IsGround(foot) || !IsGround(right) || !IsGround(rear)) continue;
            float noise = PixelMotion.Noise(section.Seed, index);
            float height = section.Height * Lerp(.58f, .94f, 1f - wing) * Lerp(.77f, 1f, noise) * opacity;
            Vector2 baseA = Pixel(left), baseB = Pixel(right), heel = Pixel(rear);
            Vector2 ledge = Pixel(At(4.36f, lane - .09f), height * .58f);
            Vector2 crown = Pixel(At(4.04f, lane - .045f + .06f * noise), height);
            Vector2 shoulder = Pixel(At(4.38f, lane + .085f), height * .48f);
            Vector2 fold = Pixel(At(4.42f, lane), height * .29f);
            ground.Poly(Rim, opacity * .74f, heel, baseA, baseB);
            raised.Poly(Rim, opacity, heel, baseA, ledge, crown, shoulder, baseB);
            raised.Poly(DeepIce, opacity, heel, ledge, crown, fold, baseA);
            raised.Poly(Cyan, opacity, crown, shoulder, baseB, fold);
            raised.Poly(Face, opacity, crown, Vector2.Lerp(crown, shoulder, .46f), fold);
            raised.Bar(Vector2.Lerp(ledge, crown, .30f), fold, 1.3f, Edge, opacity * (1f - erode));
            raised.Poly(Track, opacity, baseA, fold, baseB);
        }
    }

    /// <summary>地表预警由脚前向两边伸出，末端折线指明全长和正前方。</summary>
    /// <param name="progress">蓄势已经走过的比例。</param>
    private void DrawWarning(float progress)
    {
        float reach = Lerp(StartDepth, FrostFanCast.Range, PixelMotion.EaseOut(progress));
        float alpha = SmoothStep(0f, 1f, progress);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            if (peak > 1f)
                ground.Poly(DeepIce, .68f * alpha,
                    Pixel(WorldAt(StartDepth, 0f)), Pixel(WorldAt(reach * .73f, wing)),
                    Pixel(WorldAt(reach, wing)), Pixel(WorldAt(reach - .18f, 0f)));
            ground.Bar(Pixel(WorldAt(StartDepth, wing)), Pixel(WorldAt(reach, wing)), .67f, Rim, .65f * alpha);
            ground.Bar(Pixel(WorldAt(reach * .53f, wing * .985f)), Pixel(WorldAt(reach, wing * .985f)),
                .53f, Warning, .66f * alpha);
        }
        if (progress > .38f)
            Ribbon(FrostFanCast.Range, FrostFanCast.Range - .117f, Shade, InverseLerp(.38f, 1f, progress) * .6f);
    }

    /// <summary>让真实扫锋逐排翻起宽冰面，随后从两翼向中心塌裂，短时留下地面霜床。</summary>
    /// <param name="time">本份霜棘自起手后经过的世界秒数。</param>
    private void DrawIceEscarpment(float time)
    {
        for (int row = Rows.Length - 1; row >= 0; row--)
        {
            var crest = Rows[row];
            float born = Lerp(ReleaseAt, FrontUntil, InverseLerp(StartDepth, FrostFanCast.Range, crest.Depth));
            float age = time - born;
            if (age < 0f) continue;

            float rearDepth = row == 0 ? StartDepth : Rows[row - 1].Depth - .06f;
            float frost = InverseLerp(0f, .055f, age) * (1f - InverseLerp(hold + .11f, hold + .37f, age));
            Ribbon(crest.Depth, rearDepth, DeepIce, .74f * frost);
            Ribbon(crest.Depth - .03f, crest.Depth - .18f, Face, .82f * frost);

            const int slabs = 8;
            for (int slab = 0; slab < slabs; slab++)
            {
                float lane = -1f + (slab + .5f) * 2f / slabs;
                float onWing = Abs(lane);
                float liftAge = age - onWing * .047f;
                float splitAt = hold + .09f - onWing * .11f;
                if (liftAge < 0f || age >= splitAt + .23f) continue;

                float a = lane - .122f, b = lane + .122f;
                Vector2 footA = WorldAt(crest.Depth, a), footB = WorldAt(crest.Depth, b);
                Vector2 root = WorldAt(crest.Depth - .12f, lane);
                if (!IsGround(footA) || !IsGround(footB) || !IsGround(root)) continue;

                float shape = Min(peak, appearance.At(liftAge, growth));
                float lift = SmoothStep(0f, 1f, InverseLerp(0f, .09f, liftAge));
                float collapse = SmoothStep(0f, 1f, InverseLerp(splitAt, splitAt + .23f, age));
                float height = crest.Height * shape * lift * (1f - collapse) *
                    Lerp(.62f, 1f, Noise(row * slabs + slab, 3));
                float opacity = lift * (1f - collapse);
                float tear = collapse * .40f * Mathf.Sign(lane);
                Vector2 groundA = Pixel(footA), groundB = Pixel(footB);
                Vector2 heel = Pixel(WorldAt(Lerp(rearDepth, crest.Depth, .26f), lane));
                Vector2 shoulder = Pixel(WorldAt(crest.Depth - .20f, a + tear * .3f), height * .66f);
                Vector2 crown = Pixel(WorldAt(crest.Depth - .32f, lane + tear * .3f), height);
                Vector2 lip = Pixel(WorldAt(crest.Depth - .10f, b + tear * .3f), height * .49f);
                Vector2 fold = Pixel(root, height * .24f);
                raised.Poly(Rim, opacity, heel, groundA, shoulder, crown, lip, groundB);
                raised.Poly(Cyan, opacity, heel, shoulder, crown, fold);
                raised.Poly(DeepIce, opacity, groundA, heel, fold, groundB);
                raised.Poly(Face, opacity, crown, lip, groundB, fold);
                raised.Poly(Edge, opacity * (.4f + .6f * collapse), shoulder, crown, fold,
                    Vector2.Lerp(shoulder, fold, .54f));
            }
        }
    }

    /// <summary>用和接触共用的前后两缘铺出地面薄锋。</summary>
    /// <param name="outer">最前处的实际深度。</param>
    /// <param name="inner">该层后缘的实际深度。</param>
    /// <param name="colour">这一层的冰色。</param>
    /// <param name="alpha">该层可见程度。</param>
    private void Ribbon(float outer, float inner, string colour, float alpha) =>
        ground.Poly(colour, alpha, Pixel(WorldAt(outer, -1f)), Pixel(WorldAt(outer, 0f)), Pixel(WorldAt(outer, 1f)),
            Pixel(WorldAt(inner, 1f)), Pixel(WorldAt(inner, 0f)), Pixel(WorldAt(inner, -1f)));

    /// <summary>只在真实受击脚点压亮一小块冰，随后沿两侧甩出细屑。</summary>
    /// <param name="point">确认后的脚下位置。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    /// <param name="index">本次施放内固定的碎屑序号。</param>
    private void DrawContact(Vector2 point, float age, int index)
    {
        float flash = 1f - SmoothStep(0f, 1f, InverseLerp(.028f, .085f, age));
        if (flash > 0f)
        {
            Vector2 at = Pixel(point) + new Vector2(0f, 1.2f);
            raised.Poly(Cyan, flash, at + new Vector2(-4.7f, 0f), at + new Vector2(-1f, -2.1f),
                at + new Vector2(4.3f, -1f), at + new Vector2(2f, 2f), at + new Vector2(-2.4f, 2f));
            raised.Poly(Glint, flash, at + new Vector2(-3.7f, .4f), at + new Vector2(-.8f, -1.4f),
                at + new Vector2(3.1f, -.7f), at + new Vector2(.9f, 1.5f));
        }
        DrawChip(point, .08f, age, index, 0, .16f);
        DrawChip(point, .08f, age - .024f, index, 1, .13f);
    }

    /// <summary>先画同一块地面的晶脚，再抬起实色棱面，从中段折出亮断口。</summary>
    /// <param name="crystal">这一棱的固定起脚位置、宽度和高度。</param>
    /// <param name="age">这一棱出土后的世界秒数。</param>
    private void DrawCrystal(in Crystal crystal, float age)
    {
        float fractureAt = FractureAt + hold + Lerp(-.024f, .022f, Noise(crystal.Index, 11));
        float broken = age - fractureAt;
        float remain = 1f - InverseLerp(0f, .11f, broken);
        Vector2 foot = Pixel(crystal.Foot);
        Vector2 left = Pixel(crystal.Left), right = Pixel(crystal.Right);
        Vector2 heel = Pixel(crystal.Foot - forward * (.31f * scale));
        Vector2 toe = Pixel(crystal.Foot + forward * (.08f * scale));
        ground.Poly(Shade, .39f * remain, left, toe, right, heel);
        ground.Poly(Track, .56f * remain, Vector2.Lerp(heel, left, .68f), toe, Vector2.Lerp(heel, right, .81f), heel);

        float rise = PixelMotion.EaseOut(age / RiseTime);
        float form = peak > 1f ? Min(peak, appearance.At(age, growth)) : 1f;
        float height = crystal.Height * Lerp(.10f, 1f, rise) * form;
        float half = (.95f + 2.65f * crystal.Height) * Lerp(.53f, 1f, rise) * Lerp(scale, form, .48f);
        float lean = Lerp(-.11f, .11f, Noise(crystal.Index, 3));
        Vector2 tip = Pixel(crystal.Foot + forward * (.20f * rise), height) + new Vector2(lean * Density * rise, 0f);
        Vector2 baseLeft = foot + new Vector2(-half, -.07f * height * Density);
        Vector2 baseRight = foot + new Vector2(.86f * half, -.14f * height * Density);
        Vector2 shoulder = Vector2.Lerp(baseLeft, tip, .38f) + new Vector2(-.22f * half, 0f);
        Vector2 lip = Vector2.Lerp(baseRight, tip, .27f) + new Vector2(.12f * half, 0f);
        Vector2 ridge = foot + new Vector2(.12f * half, .55f);
        Vector2 cutLeft = Vector2.Lerp(shoulder, tip, .17f);
        Vector2 cutRight = Vector2.Lerp(lip, tip, .43f);
        Vector2 cut = Vector2.Lerp(ridge, tip, .45f) + new Vector2(.12f * half, 0f);

        if (broken < 0f)
        {
            raised.Poly(DeepIce, 1f, baseLeft, shoulder, tip, lip, baseRight, ridge);
            raised.Poly(Cyan, 1f, shoulder, tip, cut, Vector2.Lerp(ridge, baseLeft, .55f));
            raised.Poly(Face, 1f, tip, lip, baseRight, ridge, cut);
            raised.Poly(Edge, 1f, tip, Vector2.Lerp(lip, cutRight, .40f), cut, Vector2.Lerp(cutLeft, tip, .28f));
            if (peak > 1f)
                DrawRidges(foot, shoulder, tip, lip, baseRight, form);
            float glint = InverseLerp(fractureAt - .037f, fractureAt, age);
            raised.Poly(Glint, glint, cutLeft, Vector2.Lerp(cutLeft, tip, .25f), cutRight, cut);
            return;
        }

        float sink = SmoothStep(0f, 1f, InverseLerp(0f, .10f, broken));
        if (sink < 1f)
        {
            Vector2 lowLeft = Vector2.Lerp(cutLeft, baseLeft, sink);
            Vector2 lowRight = Vector2.Lerp(cutRight, baseRight, sink);
            Vector2 notch = Vector2.Lerp(cut, ridge, sink);
            raised.Poly(Cyan, 1f - sink, baseLeft, lowLeft, notch, ridge);
            raised.Poly(Face, 1f - sink, ridge, notch, lowRight, baseRight);
        }

        float fall = InverseLerp(0f, .145f, broken);
        if (fall < 1f)
        {
            float alpha = 1f - InverseLerp(.54f, 1f, fall);
            float tilt = Lerp(-1f, 1f, Noise(crystal.Index, 12));
            Vector2 travel = new(3f * fall * tilt, (.72f * fall * fall - .19f * fall) * height * Density);
            Vector2 point = tip + travel + new Vector2(4f * fall * tilt, .25f * fall * height * Density);
            Vector2 split = cut + travel;
            raised.Poly(Cyan, alpha, point, cutLeft + travel, split);
            raised.Poly(Edge, alpha, point, split, cutRight + travel);
        }
        DrawChip(crystal.Foot, height, broken - .012f, crystal.Index, 0, ChipTime - .012f);
        if (crystal.Height > .53f)
            DrawChip(crystal.Foot, height, broken - .034f, crystal.Index, 1, ChipTime - .034f);
    }

    /// <summary>冰棱长高后露出斜层和内部裂口，顶层最后接到高尖。</summary>
    /// <param name="foot">晶脚的屏幕位置。</param>
    /// <param name="shoulder">暗面的外折角。</param>
    /// <param name="tip">最高的棱尖。</param>
    /// <param name="lip">亮面的外折角。</param>
    /// <param name="baseRight">亮面的下端。</param>
    /// <param name="form">当前已经长出的规模。</param>
    private void DrawRidges(Vector2 foot, Vector2 shoulder, Vector2 tip, Vector2 lip, Vector2 baseRight, float form)
    {
        for (int index = 1; index <= FloorToInt(form); index++)
        {
            float level = index / (peak + 1f);
            Vector2 dark = Vector2.Lerp(shoulder, tip, level);
            Vector2 hinge = Vector2.Lerp(foot, tip, level * .88f + .12f);
            Vector2 pale = Vector2.Lerp(baseRight, lip, level);
            Vector2 raisedLip = Vector2.Lerp(pale, tip, .045f + .035f * level);
            float reveal = Clamp01(form - index + .05f);
            raised.Poly(Shade, .82f * reveal, dark, hinge, raisedLip, pale,
                Vector2.Lerp(hinge, foot, .07f));
            raised.Poly(Edge, .78f * reveal, hinge, raisedLip, Vector2.Lerp(raisedLip, pale, .58f));
        }
    }

    /// <summary>让大小不同的断片沿原来推力飞开，着地后只再滑动一小截。</summary>
    /// <param name="originPoint">原来晶棱或实际接触的位置。</param>
    /// <param name="crystalHeight">断裂前的晶面高度。</param>
    /// <param name="age">碎片离开晶面的世界秒数。</param>
    /// <param name="index">来源的固定序号。</param>
    /// <param name="chip">同一面晶体里的碎片序号。</param>
    /// <param name="duration">本组碎片的寿命上限。</param>
    private void DrawChip(Vector2 originPoint, float crystalHeight, float age, int index, int chip, float duration)
    {
        int sample = index * 2 + chip;
        float life = duration * Lerp(.76f, 1f, Noise(sample, 4));
        if (age < 0f || age >= life) return;
        float lift = crystalHeight * Lerp(.32f, .61f, Noise(sample, 5));
        float jump = Lerp(.8f, 1.65f, Noise(sample, 6));
        const float gravity = 36f;
        float drop = (jump + Sqrt(jump * jump + 2f * gravity * lift)) / gravity;
        float airTime = Min(age, drop);
        float height = Max(0f, lift + jump * airTime - gravity * .5f * airTime * airTime);
        float slide = 1f - Exp(-17f * Max(0f, age - drop));
        Vector2 drift = forward * Lerp(.28f, .98f, Noise(sample, 7)) +
                        side * Lerp(-1.25f, 1.25f, Noise(sample, 8));
        Vector2 point = originPoint + drift * (airTime + .042f * slide);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.71f * life, life, age));
        float size = Lerp(1.6f, 2.75f, Noise(sample, 9)) * Lerp(.69f, 1f, Clamp01(crystalHeight * 1.5f));
        float angle = Noise(sample, 10) * PI + airTime * (chip == 0 ? 12f : -15f);
        Vector2 axis = new(Cos(angle), Sin(angle));
        Vector2 across = new(-axis.y, axis.x);
        Vector2 at = Pixel(point, height);
        Vector2 tip = at + axis * size, tail = at - axis * size * .65f;
        Vector2 dark = at - across * size * .32f, light = at + across * size * .48f;
        ground.Disc(Pixel(point), .8f + size * .22f, .78f, Rim, opacity * .3f);
        PixelWorldCanvas layer = height > .035f ? raised : ground;
        layer.Poly(height > .035f ? Cyan : Track, opacity, tip, light, tail, dark);
        layer.Poly(height > .035f ? Edge : Face, opacity, tip, light, tail);
    }

    /// <summary>把实际霜锋上的深度和横向比例换到固定地图方向。</summary>
    /// <param name="depth">霜锋中央的推进距离。</param>
    /// <param name="lane">横向比例，两端各为正负一。</param>
    private Vector2 WorldAt(float depth, float lane)
    {
        Vector2 local = EdgeAt(depth, lane);
        return origin + (forward * local.x + side * local.y) * scale;
    }

    /// <summary>使用原版屏幕的上方作为离地方向，地面横纵坐标始终原样投影。</summary>
    /// <param name="point">地图平面坐标。</param>
    /// <param name="height">视觉离地高度。</param>
    private Vector2 Pixel(Vector2 point, float height = 0f) => new(
        size * .5f + (point.x - centre.x) * Density, size * .5f - (point.y - centre.y + height) * Density);

    /// <summary>同一帧每个真实地块只核对一次，供画层裁切和晶脚共用。</summary>
    /// <param name="point">该像素或晶脚所占的地面位置。</param>
    private bool IsGround(Vector2 point)
    {
        var cell = new Vector2Int(FloorToInt(point.x), FloorToInt(point.y));
        if (!groundCells.TryGetValue(cell, out bool allowed))
            groundCells[cell] = allowed = allowsGround(new Vector2(cell.x + .5f, cell.y + .5f));
        return allowed;
    }

    /// <summary>按像素中心裁掉地面上没有许可的部分，原始像素缓冲从底行开始。</summary>
    private void ClipGround()
    {
        ground.CutTiles(centre, IsGround);
    }

    /// <summary>为这一块冰取稳定的形状或运动差异。</summary>
    /// <param name="index">本次施放内的晶体或碎片序号。</param>
    /// <param name="sample">要读取的差异项。</param>
    private float Noise(int index, int sample) => PixelMotion.Noise(seed, index * 13 + sample);

    /// <summary>随实际施放一起归还地面与晶面画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        raised.Dispose();
    }
}
