using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用贴地实色火盘和单独的离地火焰画出炎柱的每一拍。</summary>
/// <param name="root">本次施放的画层根节点。</param>
/// <param name="seed">本份炎柱的火屑种子。</param>
/// <param name="appearance">炎柱原有的巨相设定。</param>
/// <param name="onGrowth">可选的巨相生长记录。</param>
/// <param name="actualSize">执行器已经给出巨柱的实际宽度和高度。</param>
internal sealed partial class FirePillarDrawing(Transform root, int seed, SpellAppearance appearance,
    Action<float, float, float> onGrowth = null, bool actualSize = false) : IDisposable
{
    /// <summary>原式的地火半径、最高火冠以及断焰和余烬时点。</summary>
    private const float Radius = FirePillarCast.Radius, PeakHeight = FirePillarCast.PeakHeight,
        BreakAfter = FirePillarCast.BreakAfter, FinishAfter = FirePillarCast.FinishAfter;

    /// <summary>每格像素数，以及地面和离地画布的尺寸。</summary>
    private const int Density = 10, GroundSize = 34, AirWidth = 46, AirHeight = 68;

    /// <summary>同一个世界脚点在两张画布上的像素坐标，绘图纵轴向下。</summary>
    private Vector2 GroundFoot => Vector2.one * (GroundSize * .5f * groundDetail);
    private static readonly Vector2 AirFoot = new(AirWidth * .5f, AirHeight * .5f + 16f);

    /// <summary>柱脚暗缘、火焰明暗面和峰值的一点热白。</summary>
    private const string Ink = "#50201F", Rust = "#9D3024", Red = "#D84021",
        Orange = "#F77522", Gold = "#FFA638", Honey = "#FFD170", Pale = "#FFEC9D";

    /// <summary>人物脚下的热度和人物前方的离地火焰各画一层。</summary>
    private PixelWorldCanvas ground;
    private int groundDetail;

    /// <summary>柱脚在近景仍按真实格子画热纹，固定宽度的小火星不随整张画布放大。</summary>
    private void BeginGround(Vector2 point, float scale)
    {
        ground ??= PixelWorldCanvas.ForExtent(root, "炎柱 · 地火", RenderSortingLayerNames.Objects_4,
            -105, GroundSize, Density, scale, out groundDetail);
        ground.Place(point, false);
        ground.SetWorldScale(scale / groundDetail);
        ground.Clear();
    }
    private PixelWorldCanvas air;

    /// <summary>本帧各层共用的落点、火纹时钟和峰值状态。</summary>
    private Vector2 centre;
    private float time;
    private bool peaked;

    /// <summary>在实际阵位画出预警圈与最初的热色。</summary>
    /// <param name="point">预警圈中心。</param>
    /// <param name="scale">地面覆盖倍率。</param>
    /// <param name="progress">预警进度。</param>
    internal void Prepare(Vector2 point, float scale, float progress)
    {
        BeginGround(point, scale);
        Warning(progress);
        ground.Publish();
    }

    /// <summary>按施放入口提供的位置和阶段画出地火、卷火和余烬。</summary>
    /// <param name="camera">用于确定巨相可见范围的地图镜头。</param>
    /// <param name="point">本帧实际柱脚。</param>
    /// <param name="scale">地面覆盖倍率。</param>
    /// <param name="heightScale">柱身高度倍率。</param>
    /// <param name="clock">本份炎柱的火纹时钟。</param>
    /// <param name="rise">卷火从初起到峰值的进度。</param>
    /// <param name="releaseAge">从起焰经过的秒数。</param>
    /// <param name="peakAge">从喷发经过的秒数，负数表示还在起焰。</param>
    /// <param name="hold">达到峰值后保持柱身的时间。</param>
    internal void Draw(Camera camera, Vector2 point, float scale, float heightScale, float clock, float rise,
        float releaseAge, float peakAge = -1f, float hold = 0f)
    {
        centre = point;
        time = clock;
        peaked = peakAge >= 0f;
        float age = Max(0f, peakAge - hold);
        BeginGround(point, scale);
        Hearth(rise, age);
        if (actualSize || appearance.NeedsScaleDrawing)
        {
            growthGlow ??= new PixelWorldSections(root, "炎柱 · 巨相映光", RenderSortingLayerNames.Objects_4, -108);
            growthAir ??= new PixelWorldSections(root, "炎柱 · 连续巨相", RenderSortingLayerNames.EffectsTop_5, 1);
            DrawGrowingColumn(camera, rise, releaseAge, scale, heightScale, hold);
        }
        else
        {
            air ??= new PixelWorldCanvas(root, "炎柱 · 离地火", RenderSortingLayerNames.EffectsTop_5, 1,
                AirWidth, AirHeight, Density);
            float visualHeight = heightScale * (1f + .46f * (appearance.Target - 1f));
            air.Place(point + Vector2.up * (16f * visualHeight / Density), false);
            air.SetWorldScale(scale, visualHeight);
            air.Clear();
            Column(rise, age);
            Embers(age);
        }
        ground.Publish();
        air?.Publish();
    }

    /// <summary>回收属于本份炎柱的所有画层。</summary>
    public void Dispose()
    {
        ground?.Dispose();
        air?.Dispose();
        growthAir?.Dispose();
        growthGlow?.Dispose();
    }

    /// <summary>在实际圆周内点亮分段暗边，再让小团热色从点选处翻上来。</summary>
    /// <param name="charge">预警进度。</param>
    private void Warning(float charge)
    {
        float radius = Radius * Density * groundDetail;
        ground.SpellInk(PixelSpellInk.PillarWarning,
                new Rect(GroundFoot - Vector2.one * radius, Vector2.one * (2f * radius)),
                new Vector4(GroundFoot.x, GroundFoot.y, radius, charge), default);

        ground.Bar(GroundFoot + new Vector2(-5f, 2f), GroundFoot + new Vector2(4f, -2f),
            Lerp(.65f, 1.18f, charge), Ink);
        ground.Bar(GroundFoot + new Vector2(-1f, 1f), GroundFoot + new Vector2(2f, -1f),
            .53f, charge < .72f ? Red : Gold);
        if (charge >= .60f)
            Tongue(ground, GroundFoot + new Vector2(-1.5f, 1f), 1.65f, Lerp(1.5f, 4f, charge),
                -1.4f, true);
    }

    /// <summary>喷发把实色圆盘铺到同一个作用边界。火退时外圈裂成几块再熄下去。</summary>
    /// <param name="rise">第一股火已抬高的比例。</param>
    /// <param name="age">距离实际喷发的秒数。</param>
    private void Hearth(float rise, float age)
    {
        if (age >= .32f) return;
        float radius = Radius * Density * groundDetail;
        float cooling = InverseLerp(.04f, .32f, age);
        float spread = Lerp(.28f, 1f, rise) * (1f - .86f * cooling);
        float bright = rise * (1f - InverseLerp(0f, .19f, age));
        ground.SpellInk(PixelSpellInk.PillarHearth,
                new Rect(GroundFoot - Vector2.one * radius, Vector2.one * (2f * radius)),
                new Vector4(GroundFoot.x, GroundFoot.y, radius, spread), new Vector4(age, bright, cooling, time));
    }

    /// <summary>先出偏低的第一舌，再立起厚火。随后柱身从上往下收，火冠分开翻卷。</summary>
    /// <param name="rise">从起焰到峰值的进度。</param>
    /// <param name="age">距离实际喷发的秒数。</param>
    private void Column(float rise, float age)
    {
        float loss = InverseLerp(.045f, .27f, age);
        float lift = rise * rise * (2f - rise);
        float height = Lerp(3.5f, PeakHeight * Density, lift) * (1f - loss);
        float thick = Lerp(2.3f, 5.5f, lift) * (1f - .76f * loss);
        float flash = peaked ? 1f - InverseLerp(.012f, .15f, age) : 0f;
        if (height >= 2f)
        {
            float lean = Lerp(-2.9f, 1.9f, lift);
            float cap = Min(7f, height * .34f);
            Tongue(air, AirFoot + new Vector2(lean - thick * .40f, -height + cap),
                thick * .59f, cap * 1.04f, -thick * .57f, flash > .5f);
            Tongue(air, AirFoot + new Vector2(lean + thick * .30f, -height + cap),
                thick * .62f, cap * .83f, thick * .79f, flash > .5f);
            Body(height, thick, lean, loss, flash);
            if (appearance.Target > 1f)
                DrawCrown(height, thick, lean, lift, loss, flash);
        }

        for (int index = 0; index < 3; index++)
        {
            float turn = (age - BreakAfter - index * .036f) / (.29f + index * .028f);
            if (turn < 0f || turn >= 1f) continue;
            float side = index == 1 ? 1f : -1f;
            float across = side * (2.1f + index * 1.7f + 7f * turn);
            float above = (24.5f - index * 5f) + 9f * turn - (13f + index * 2f) * turn * turn;
            float width = Lerp(index == 0 ? 4f : 3.2f, .7f, turn);
            Tongue(air, AirFoot + new Vector2(across, -above), width, width * Lerp(1.60f, .94f, turn),
                side * width * .83f, turn < .35f);
        }
    }

    /// <summary>让柱顶向两侧翻卷，断焰时火冠先脱开。</summary>
    /// <param name="height">当前可见的火体高度。</param>
    /// <param name="thick">当前火柱的大致半宽。</param>
    /// <param name="lean">火冠偏离根部的横向距离。</param>
    /// <param name="lift">当前火势抬起的程度。</param>
    /// <param name="loss">火柱已经断流的程度。</param>
    /// <param name="flash">峰值闪光的剩余程度。</param>
    private void DrawCrown(float height, float thick, float lean, float lift, float loss, float flash)
    {
        float spread = (appearance.Target - 1f) * InverseLerp(.48f, 1f, lift) * (1f - loss);
        if (spread < .03f) return;
        Vector2 root = AirFoot + new Vector2(lean, -height * .71f);
        float span = Min(13f, thick * (1.2f + 1.65f * spread));
        float cap = height * (.22f + .17f * spread);
        float roll = Sin(time * 18f + seed) * thick * .25f;
        Vector2 left = root + new Vector2(-span, -cap * .86f);
        Vector2 right = root + new Vector2(span, -cap * .71f);
        air.Poly(Rust, 1f, root + new Vector2(-thick * .42f, 2f), left,
            left + new Vector2(span * .26f, cap * .60f),
            root + new Vector2(roll, -cap), right + new Vector2(-span * .34f, cap * .37f), right,
            root + new Vector2(span * .44f, 0f));
        air.Poly(Orange, 1f, root + new Vector2(-thick * .31f, 1f),
            left + new Vector2(span * .31f, cap * .40f), root + new Vector2(roll, -cap * .84f),
            right + new Vector2(-span * .27f, cap * .32f), root + new Vector2(span * .31f, -.8f));
        air.Poly(flash > .16f ? Honey : Gold, 1f, root, left + new Vector2(span * .49f, cap * .57f),
            root + new Vector2(roll - .60f, -cap * .72f), root + new Vector2(span * .43f, -cap * .19f));
    }

    /// <summary>让柱脚鼓开，躯干亮块沿高度错开，暗褶随火向上翻。</summary>
    /// <param name="height">当拍可见的火体高度，单位为像素。</param>
    /// <param name="thick">当前火柱的大致半宽。</param>
    /// <param name="lean">火冠偏离根部的横向距离。</param>
    /// <param name="loss">火柱已经断流的程度。</param>
    /// <param name="flash">峰值闪光的剩余程度。</param>
    private void Body(float height, float thick, float lean, float loss, float flash)
    {
        int bottom = RoundToInt(AirFoot.y) + 2;
        int top = CeilToInt(AirFoot.y - height);
        float reach = thick * 2.25f + Abs(lean) + 1.25f;
        air.SpellInk(PixelSpellInk.PillarBody, new Rect(AirFoot.x - reach, top, reach * 2f, bottom - top),
                new Vector4(AirFoot.x, AirFoot.y, height, thick), new Vector4(lean, loss, flash, time));
    }

    /// <summary>画一块有背光面和卷尖的实色火舌。</summary>
    /// <param name="canvas">火舌要画在地面还是空中。</param>
    /// <param name="root">火舌从哪里翻出。</param>
    /// <param name="width">火舌鼓开的宽度。</param>
    /// <param name="height">卷火的高度。</param>
    /// <param name="curl">尖端向哪一侧卷开。</param>
    /// <param name="hot">火舌是否仍有浅色亮芯。</param>
    private static void Tongue(PixelWorldCanvas canvas, Vector2 root, float width, float height, float curl, bool hot)
    {
        Vector2 heel = root + new Vector2(-width, -.18f * height);
        Vector2 back = root + new Vector2(-.64f * width, -.49f * height);
        Vector2 hook = root + new Vector2(curl, -height);
        Vector2 notch = root + new Vector2(curl + .12f * width, -.66f * height);
        Vector2 shoulder = root + new Vector2(.90f * width, -.52f * height);
        Vector2 lip = root + new Vector2(width * .68f, -.12f * height);
        canvas.Poly(Rust, 1f, heel, back, hook, notch, shoulder, lip, root);
        canvas.Poly(hot ? Orange : Red, 1f, heel, back, Vector2.Lerp(hook, notch, .35f), notch,
            root + new Vector2(width * .40f, -.32f * height), root + Vector2.up);
        if (hot)
            canvas.Poly(Gold, 1f, root + new Vector2(-width * .55f, -.23f * height),
                Vector2.Lerp(back, hook, .60f), notch, root + new Vector2(.23f * width, -.26f * height));
    }

    /// <summary>小火屑沿各自抛线散开。落回地图时换到贴地画层，再暗成单个余烬。</summary>
    /// <param name="age">距离实际喷发的秒数。</param>
    private void Embers(float age)
    {
        if (!peaked || age >= FinishAfter) return;
        for (int index = 0; index < 14; index++)
        {
            float scatter = PixelMotion.Noise(seed, index * 3);
            float speed = PixelMotion.Noise(seed, index * 3 + 1);
            float delay = PixelMotion.Noise(seed, index * 3 + 2);
            bool high = index >= 8;
            float start = high ? .10f + delay * .15f : delay * .042f;
            float flight = high ? Lerp(.26f, .37f, speed) : Lerp(.20f, .40f, speed);
            float travel = (age - start) / flight;
            if (travel < 0f || travel >= 1.17f) continue;

            float progress = Clamp01(travel);
            float side = index % 2 == 0 ? -1f : 1f;
            float dx = side * (Lerp(1.8f, 4.7f, scatter) + Lerp(4f, 12f, speed) * progress);
            float dy = Lerp(-4.5f, 5.5f, delay) * progress;
            float above = (high ? Lerp(13f, 26f, scatter) : .7f) * (1f - progress) +
                Lerp(17f, 37f, speed) * progress * (1f - progress);
            bool landed = above < .9f;
            Vector2 at = (landed ? GroundFoot : AirFoot) + new Vector2(dx, dy - above);
            PixelWorldCanvas canvas = landed ? ground : air;
            string color = travel < .22f ? Honey : travel < .48f ? Gold : travel < .83f ? Orange : Red;
            if (travel < .22f && scatter > .53f)
                canvas.Box(at.x, at.y + .8f, 1f, 1f, color);
            canvas.Box(at.x, at.y, 1f, 1f, travel < .11f && !high ? Pale : color,
                travel > 1f ? 1f - InverseLerp(1f, 1.17f, travel) : 1f);
        }
    }
}
