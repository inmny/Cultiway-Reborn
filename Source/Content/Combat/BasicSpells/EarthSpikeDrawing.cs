using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在俯视地面铺开压痕，把露在人物脚前的岩面单独画出。</summary>
internal sealed class EarthSpikeDrawing : IDisposable
{
    /// <summary>每地块像素数、画布边长和实际作用圈换算后的半径。</summary>
    private const int Density = 8, Side = 56;

    /// <summary>裂口的暗部、岩体三面、夹层和新断面所用颜色。</summary>
    private const string Seam = "#392b25", Outline = "#3b3431", Shade = "#53413a",
        Face = "#886b54", Ledge = "#b3936d", Fresh = "#cfb48d", Stratum = "#685347";

    /// <summary>画布中央对应锁住的地面点，绘图纵坐标向下。</summary>
    private readonly Vector2 Foot;
    private readonly float Span;

    /// <summary>巨相长成时的范围比例与起岩曲线。</summary>
    private readonly SpellAppearance appearance;
    private readonly float peakScale;

    /// <summary>分叉岩脊在地平面上的根部位置，绘制时从四周向主峰依次立起。</summary>
    private static readonly Vector2[] FaultRoots =
        [new(-.71f, -.28f), new(.68f, .24f), new(.45f, -.45f), new(-.35f, .3f), new(.12f, .04f)];

    /// <summary>地面错口从中心向外分岔，坐标以实际作用半径为一格。</summary>
    private static readonly Vector2[][] Seams =
    [
        [new(-.02f, .04f), new(-.23f, -.07f), new(-.43f, -.08f), new(-.62f, -.26f), new(-.87f, -.28f)],
        [new(-.43f, -.08f), new(-.51f, .14f), new(-.73f, .29f), new(-.77f, .52f)],
        [new(.01f, .04f), new(.28f, .18f), new(.47f, .34f), new(.67f, .27f), new(.88f, .40f)],
        [new(.28f, .18f), new(.42f, -.04f), new(.47f, -.29f), new(.64f, -.59f)]
    ];

    /// <summary>脚下压痕和后岩在低层，前端岩体遮过人物脚边。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>为本次碎片固定落向、起跳和大小。</summary>
    private readonly int seed;

    /// <summary>把两层画面固定在同一个地面点。</summary>
    /// <param name="parent">本世界的施放根对象。</param>
    /// <param name="centre">已经锁住的地面点。</param>
    /// <param name="mirror">是否横向镜像整簇岩块。</param>
    /// <param name="seed">本次施放的固定画法种子。</param>
    /// <param name="effectRadius">真实伤害半径，单位为格。</param>
    /// <param name="appearance">可选的巨相生长曲线。</param>
    internal EarthSpikeDrawing(Transform parent, Vector2 centre, bool mirror, int seed,
        float effectRadius, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        Span = effectRadius * Density;
        peakScale = Clamp(appearance.Target, 1f, 6f);
        int size = Max(Side, 2 * CeilToInt(Max(Span + 8f, peakScale > 1f ? 22f * peakScale + 10f : 27f)));
        Foot = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(parent, "岩突 · 地面", RenderSortingLayerNames.Objects_4, -108,
            size, size, Density);
        front = new PixelWorldCanvas(parent, "岩突 · 岩面", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
        ground.Place(centre, mirror);
        front.Place(centre, mirror);
    }

    /// <summary>沿编排更新预警与岩面的实际位置、脚印宽度和视觉高度。</summary>
    internal void Place(Vector3 position, bool mirror, float width, float height)
    {
        Vector2 point = (Vector2)position + Vector2.up * position.z;
        ground.Place(point, mirror);
        front.Place(point, mirror);
        ground.SetWorldScale(width);
        front.SetWorldScale(width, height);
    }

    /// <summary>依次画地缝、岩块和正在落下的颗粒，提交这一个世界时刻的画面。</summary>
    /// <param name="time">施放经过的世界秒数。</param>
    /// <param name="age">破土后经过的秒数，负值表示预警。</param>
    internal void Draw(float time, float age)
    {
        ground.Clear();
        front.Clear();
        if (peakScale > 1f) DrawFaultRidge(time, age);
        else if (age < 0f) Warning(Clamp01(time / EarthSpikeCast.WarningTime));
        else
        {
            float remnant = 1f - InverseLerp(.39f, EarthSpikeCast.SettleAfter, age);
            Cracks(1f, remnant);
            ground.Poly(Seam, remnant * .60f, Foot + new Vector2(-10f, 0f), Foot + new Vector2(-5f, -6f),
                Foot + new Vector2(4f, -6f), Foot + new Vector2(11f, -1f), Foot + new Vector2(9f, 5f),
                Foot + new Vector2(1f, 7f), Foot + new Vector2(-7f, 4f));
            Erupt(age);
            Chips(age, false, 11);
            Chips(age - EarthSpikeCast.FractureAfter, true, 7);
        }

        ground.Publish();
        front.Publish();
    }

    /// <summary>先画实际作用边界与铺开的断层，再让坡脚、岩脊和最高的断面依次顶起。</summary>
    /// <param name="time">本阵位开始后的世界秒数。</param>
    /// <param name="age">实际破土后的世界秒数，负值表示预警。</param>
    private void DrawFaultRidge(float time, float age)
    {
        float warning = Clamp01(time / EarthSpikeCast.WarningTime);
        float fade = 1f - InverseLerp(.48f, EarthSpikeCast.SettleAfter, age);
        Cracks(Lerp(.15f, 1f, warning), fade);
        for (int index = 0; index < 20; index++)
        {
            float angle = (index + .5f) * PI / 10f;
            Vector2 radial = new(Cos(angle), Sin(angle));
            Vector2 tangent = new(-radial.y, radial.x);
            Vector2 edge = Foot + radial * (Span - 1f);
            float opacity = fade * Lerp(.45f, .92f, warning);
            ground.Bar(edge - tangent * 2.4f, edge + tangent * 2.4f, 1.65f, Seam, opacity);
        }

        float duration = Clamp(appearance.Seconds, .13f, .32f);
        for (int index = 0; index < FaultRoots.Length; index++)
        {
            Vector2 axis = FaultRoots[index].normalized;
            Vector2 across = new(-axis.y, axis.x);
            Vector2 root = Foot + Span * FaultRoots[index];
            float reach = InverseLerp(index * .08f, 1f, warning);
            Vector2 end = Vector2.Lerp(Foot, root, reach);
            // 岩层从窄裂纹翻开，两边的断唇分出暗缝和露出的夹层。
            ground.Poly(Seam, fade * .88f, Foot - across, end - across * 2f,
                end + axis * 3f, end + across * 2f, Foot + across * 3f);
            ground.Poly(Ledge, fade * reach * .78f, Foot + across, end + across * 2f,
                end + across * 4.5f - axis * 2f, Vector2.Lerp(Foot, end, .24f) + across * 4f);
            if (age < 0f) continue;

            float localAge = age - index * .027f;
            if (localAge < 0f) continue;
            float rise = PixelMotion.EaseOut(localAge / .11f);
            float growth = Min(peakScale, appearance.At(localAge, appearance.Seconds > 0f ? duration : 0f));
            float slump = SmoothStep(0f, 1f, InverseLerp(.34f - index * .018f, .68f, localAge));
            float strength = index == FaultRoots.Length - 1 ? 1f : .45f + .11f * index;
            float height = (2f + 17f * growth * rise) * strength * (1f - .83f * slump);
            float width = Lerp(6f, 13f, rise) + Span * (.11f + .04f * strength);
            float lean = axis.x * (1.4f + slump * 5f);
            PixelWorldCanvas layer = root.y > Foot.y ? front : ground;
            Slab(layer, root, width, height, lean, slump, fade);
            Slab(layer, root + new Vector2(width * .25f, 2.5f), width * .67f, height * .57f,
                lean * 1.4f, slump, fade);
            // 在高岩的迎光面逐层揭开短断面，岩身倒下时让这些夹层随之下沉。
            for (int band = 1; band <= 4; band++)
            {
                float level = band * .14f;
                float reveal = SmoothStep(0f, 1f, InverseLerp(1f + band * .24f, 1.75f + band * .24f, growth));
                Vector2 left = root + new Vector2(-width * (.40f - level * .24f) + lean * level, -height * level);
                Vector2 notch = left + new Vector2(width * .17f, -1f);
                Vector2 shoulder = notch + new Vector2(width * .13f, 2.1f);
                layer.Bar(left, notch, 1.4f, Stratum, fade * reveal);
                layer.Bar(notch, shoulder, .85f, Fresh, fade * reveal * .75f);
            }
        }

        if (age < 0f) return;
        Chips(age, false, 18);
        Chips(age - EarthSpikeCast.FractureAfter, true, 15);
    }

    /// <summary>让短暗刻痕贴住作用边界，同时从中间压开缝并翻出浅土。</summary>
    /// <param name="charge">预警已经过去的比例。</param>
    private void Warning(float charge)
    {
        for (int index = 0; index < 8; index++)
        {
            float angle = (index + .5f) * PI / 4f;
            Vector2 radial = new(Cos(angle), Sin(angle));
            Vector2 tangent = new(-radial.y, radial.x);
            Vector2 edge = Foot + radial * (Span - .75f);
            ground.Bar(edge - tangent * 1.7f, edge + tangent * 1.7f, .65f, Seam, Lerp(.49f, .82f, charge));
        }

        Cracks(Lerp(.25f, 1f, charge), Lerp(.65f, 1f, charge));
        float raised = InverseLerp(.44f, 1f, charge);
        ground.Poly(Stratum, raised * .85f, Foot + new Vector2(-5f, 1f), Foot + new Vector2(-3f, -2f),
            Foot + new Vector2(2f, -2f - 2f * raised), Foot + new Vector2(6f, 0f), Foot + new Vector2(2f, 2f));
        ground.Bar(Foot + new Vector2(-2f, -2f), Foot + new Vector2(2f, -2f - 2f * raised), .55f, Ledge, raised);
    }

    /// <summary>先沿主缝推进，再掰开短叉。浅土只贴在靠中心的一两处断唇。</summary>
    /// <param name="progress">裂缝伸展比例。</param>
    /// <param name="opacity">裂缝剩余的可见程度。</param>
    private void Cracks(float progress, float opacity)
    {
        for (int branch = 0; branch < Seams.Length; branch++)
        {
            Vector2[] path = Seams[branch];
            float reach = InverseLerp(branch % 2 == 0 ? 0f : .42f, 1f, progress) * (path.Length - 1);
            for (int index = 1; index < path.Length && index - 1 < reach; index++)
            {
                Vector2 start = Foot + path[index - 1] * Span;
                Vector2 end = Foot + Vector2.Lerp(path[index - 1], path[index], reach - index + 1f) * Span;
                ground.Bar(start, end, Lerp(1.12f, .52f, index / (float)path.Length), Seam, opacity * .94f);
                if (index <= 2 && branch % 2 == 0)
                    ground.Bar(start + Vector2.down, Vector2.Lerp(start, end, .64f) + Vector2.down,
                        .53f, Ledge, opacity * .51f);
            }
        }
    }

    /// <summary>先挤出低宽的破口，再立起高板，最后向两边错落成矮石。</summary>
    /// <param name="age">距离实际破土的秒数。</param>
    private void Erupt(float age)
    {
        if (age >= .54f) return;
        float lift = PixelMotion.EaseOut(age / .11f);
        float broken = InverseLerp(EarthSpikeCast.FractureAfter, .50f, age);
        float alpha = 1f - InverseLerp(.44f, .54f, age);
        Slab(ground, Foot + new Vector2(6f + 3f * broken, -3f), 8f,
            Lerp(3f, 11f, lift) * (1f - .82f * broken), 1f + 4f * broken, broken, alpha);
        Slab(ground, Foot + new Vector2(-2f, 2f), Lerp(14f, 12f, lift),
            Lerp(5f, 19f, lift) * (1f - .78f * broken), -2f - 3f * broken, broken, alpha);
        Slab(front, Foot + new Vector2(4f + 3f * broken, 5f), 7f,
            Lerp(2.5f, 5f, lift) * (1f - .65f * broken), 1f + 4f * broken, broken, alpha);
    }

    /// <summary>用暗边、背光面、断层和一小块浅褐顶面画厚度。</summary>
    /// <param name="canvas">岩块所属画层。</param>
    /// <param name="root">岩块脚底的画布坐标。</param>
    /// <param name="width">岩底宽度。</param>
    /// <param name="height">露出地面的高度。</param>
    /// <param name="lean">冠部向一侧偏移的像素数。</param>
    /// <param name="broken">岩块松裂的程度。</param>
    /// <param name="alpha">可见程度。</param>
    private static void Slab(PixelWorldCanvas canvas, Vector2 root, float width, float height, float lean,
        float broken, float alpha)
    {
        Vector2 heel = root + new Vector2(-width * .50f, 0f);
        Vector2 shoulder = root + new Vector2(-width * .43f + lean * .26f, -height * .43f);
        Vector2 crown = root + new Vector2(-width * .22f + lean, -height * .87f);
        Vector2 top = root + new Vector2(width * .13f + lean, -height);
        Vector2 lip = root + new Vector2(width * (.35f - .19f * broken) + lean * .67f, -height * .73f);
        Vector2 side = root + new Vector2(width * .55f + lean * .16f, -height * .26f);
        Vector2 back = root + new Vector2(width * .48f, .62f);
        Vector2 toe = root + new Vector2(-width * .06f, 2f);
        Vector2 fold = root + new Vector2(width * .10f + lean * .52f, -height * .52f);

        canvas.Poly(Outline, alpha, heel, shoulder, crown, top, lip, side, back, toe);
        canvas.Poly(Shade, alpha, fold, lip, side, back, toe);
        canvas.Poly(Face, alpha, heel + Vector2.right, shoulder, crown, fold, toe + Vector2.up);
        canvas.Poly(Ledge, alpha, crown, top, lip, fold, Vector2.Lerp(shoulder, crown, .64f));
        canvas.Poly(Fresh, alpha, crown, Vector2.Lerp(crown, top, .84f),
            Vector2.Lerp(top, fold, .46f), Vector2.Lerp(crown, fold, .56f));

        Vector2 seam = Vector2.Lerp(shoulder, heel, .35f);
        Vector2 step = Vector2.Lerp(fold, toe, .53f);
        canvas.Bar(seam, step, .57f, Stratum, alpha);
        canvas.Bar(step, Vector2.Lerp(side, back, .43f), .52f, Outline, alpha);
        if (broken > 0f)
            canvas.Bar(Vector2.Lerp(top, lip, .38f), step, Lerp(.48f, 1.05f, broken), Seam,
                alpha * Clamp01(broken * 5f));
    }

    /// <summary>大块迅速落回地面，小颗粒可以多滚一截，落点都在预警范围内。</summary>
    /// <param name="age">自本批碎片脱落起的秒数。</param>
    /// <param name="fracture">是否从岩顶断开，而非从地面冲起。</param>
    /// <param name="count">这批飞屑的数量。</param>
    private void Chips(float age, bool fracture, int count)
    {
        if (age < 0f) return;
        float fade = 1f - InverseLerp(fracture ? .33f : .54f, fracture ? .60f : .85f, age);
        if (fade <= 0f) return;

        for (int index = 0; index < count; index++)
        {
            int sample = index * 5 + (fracture ? 81 : 0);
            float angle = index * 2.39996f + PixelMotion.Noise(seed, sample) * .71f;
            Vector2 radial = new(Cos(angle), Sin(angle));
            float roughness = PixelMotion.Noise(seed, sample + 2);
            float flight = Lerp(.19f, .31f, roughness) + .07f * PixelMotion.Noise(seed, sample + 1);
            float segment = Clamp01(age / flight);
            float distance = Span * Lerp(.37f, .78f, roughness);
            float roll = Lerp(.45f, 2.3f, roughness) * PixelMotion.EaseOut((age - flight) / .16f);
            Vector2 floor = Foot + radial * (Lerp(3f, distance, segment * (2f - segment)) + roll);
            float loft = Lerp(2.5f, 6.5f, PixelMotion.Noise(seed, sample + 3)) * Lerp(.69f, 1f, roughness);
            float height = (1f - segment) * (4f * loft * segment + (fracture ? 7f : 0f));
            float size = roughness < .46f ? 3f : 2f;
            Vector2 chip = floor + Vector2.up * height;
            ground.Box(floor.x - 1f, floor.y, size + 1f, 1f, Seam, fade * .53f);
            PixelWorldCanvas layer = height > .7f && radial.y > -.25f ? front : ground;
            layer.Poly(Shade, fade, chip + new Vector2(-1f, 1f), chip + new Vector2(0f, -1f),
                chip + new Vector2(size - 1f, -.5f), chip + new Vector2(size - 1f, 1.5f));
            layer.Box(chip.x, chip.y - .5f, size - 1f, 1f, age < flight ? Ledge : Face, fade);
        }
    }

    /// <summary>归还本次施放两张临时画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
