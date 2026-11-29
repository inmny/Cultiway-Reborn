using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以脚点为翼根，先兜住下坠，再从长羽到覆羽逐层折拢。</summary>
internal sealed class FeatherBrakeGrandDrawing : IDisposable
{
    /// <summary>画布容纳最大翼展、压低后的外羽与实际地影，保持原版像素粒度。</summary>
    private const int Width = 352, Height = 376, Density = 8;
    private const float MaxSpan = 34f;
    private static readonly Vector2 Centre = new(48f, 286f);
    private static readonly Vector2 CanvasOffset = new((Width * .5f - Centre.x) / Density,
        (Centre.y - Height * .5f) / Density);

    /// <summary>远景仍由暗缘、厚实的羽背、受光面构成。亮梗只占很窄的一层。</summary>
    private const string Shadow = "#253D42", Rim = "#2C4148", Back = "#58757B",
        Mid = "#91AAA5", Face = "#D3DED1", Crest = "#F3F0D3";

    /// <summary>本阵位的生长曲线和分开的地面、空中画层。</summary>
    private readonly SpellAppearance appearance;
    private readonly PixelWorldCanvas ground, air;

    /// <summary>用同一脚点安放地影和离地风翼。</summary>
    /// <param name="root">本次施放所属的画层根。</param>
    /// <param name="appearance">本阵位配置的尺寸与增长时长。</param>
    internal FeatherBrakeGrandDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "缓羽巨相 · 羽影", RenderSortingLayerNames.EffectsBack_3, 0,
            Width, Height, Density);
        air = new PixelWorldCanvas(root, "缓羽巨相 · 兜风实翼", RenderSortingLayerNames.EffectsTop_5, 1,
            Width, Height, Density);
    }

    /// <summary>先画接人的宽面，再画错时伸出的长羽和留至最后的覆羽。</summary>
    /// <param name="foot">受术者实际脚点与离地高度。</param>
    /// <param name="mirror">风翼是否朝左。</param>
    /// <param name="age">本阵位起手后的世界秒数。</param>
    /// <param name="recovery">减速后的回折进度。空收也使用同一进度。</param>
    /// <param name="hit">是否已确认减慢下落。</param>
    /// <param name="sinceLanding">实际着地后经过的秒数，未着地时为负。</param>
    internal void Draw(Vector3 foot, bool mirror, float age, float recovery, bool hit, float sinceLanding)
    {
        Vector2 offset = mirror ? new Vector2(-CanvasOffset.x, CanvasOffset.y) : CanvasOffset;
        ground.Place((Vector2)foot + offset, mirror);
        air.Place((Vector2)foot + offset + Vector2.up * foot.z, mirror);
        ground.Clear();
        air.Clear();

        float target = Min(MaxSpan, Max(0f, appearance.Target - 1f) * 2.65f);
        float growthTime = appearance.Seconds > 0f ? appearance.Seconds : .19f;
        float growth = InverseLerp(1f, appearance.Target, appearance.At(age, growthTime));
        float unfold = Lerp(.28f, 1f, growth) * SmoothStep(0f, 1f, age / .085f);
        float seat = hit ? SmoothStep(0f, 1f, sinceLanding / .19f) : 0f;
        float fold = SmoothStep(0f, 1f, InverseLerp(hit ? .30f : 0f, 1f, recovery));
        float span = target * unfold * Lerp(1f, .24f, fold);
        float lift = Lerp(.32f, .12f, seat) * (1f - fold * .55f);
        float opacity = Clamp01(span) * (1f - fold);
        if (opacity > .02f)
        {
            DrawShadow(span, opacity * Lerp(.38f, .62f, seat));
            for (int feather = 8; feather >= 0; feather--)
            {
                float row = feather / 8f;
                float opening = hit ? SmoothStep(.46f, 1f, recovery * 8f - row * .22f) : .46f;
                float closing = 1f - SmoothStep(0f, 1f, InverseLerp(.30f + (1f - row) * .19f, .94f, recovery));
                float spread = opening * closing;
                if (spread > .025f) DrawFeather(span, lift, row, spread, opacity);
            }
            DrawShell(span, lift, seat, opacity);
        }

        ground.Publish();
        air.Publish();
    }

    /// <summary>影子保留翼缘的长宽，随真实脚点移动，边缘逐次收窄。</summary>
    /// <param name="span">本帧的翼展。</param>
    /// <param name="opacity">本帧的地影深度。</param>
    private void DrawShadow(float span, float opacity)
    {
        Vector2 At(float x, float y) => Project(span, x, y, 0f);
        ground.Poly(Shadow, opacity, At(-.05f, -.01f), At(.23f, .18f), At(.62f, .25f),
            At(.96f, .20f), At(.75f, -.12f), At(.48f, -.23f), At(.14f, -.19f));
        ground.Poly(Shadow, opacity * .44f, At(0f, 0f), At(.35f, .12f), At(.67f, .15f),
            At(.85f, .105f), At(.57f, -.10f), At(.21f, -.13f));
    }

    /// <summary>把长羽画成宽片，保留羽齿、背光折面及每根羽梗。</summary>
    /// <param name="span">本帧的翼展。</param>
    /// <param name="lift">翼面抬高的比例。</param>
    /// <param name="row">沿翼根到翼尖的序号。</param>
    /// <param name="spread">当前这片长羽的伸出比例。</param>
    /// <param name="opacity">本帧的可见度。</param>
    private void DrawFeather(float span, float lift, float row, float spread, float opacity)
    {
        float baseX = Lerp(.075f, .72f, row);
        float length = Lerp(.224f, .28f, row) * spread;
        float depth = Lerp(.24f, .30f, Sin(row * PI)) * spread;
        float shoulder = lift * (.16f + .84f * Pow(row, .7f));
        Vector2 At(float along, float across, float curl = 0f) => Project(span,
            baseX + length * along, .055f + .06f * row - depth * across, shoulder + depth * curl);

        air.Poly(Rim, opacity, At(0f, -.14f), At(.43f, -.10f, .12f), At(.83f, .30f, .20f),
            At(1f, .83f, .22f), At(.93f, 1f, .12f), At(.68f, .91f), At(.75f, .82f), At(.57f, .83f),
            At(.60f, .71f), At(.38f, .64f), At(.43f, .52f), At(.18f, .39f));
        air.Poly(Back, opacity, At(.07f, -.02f), At(.39f, -.033f, .12f), At(.78f, .29f, .19f),
            At(.94f, .82f, .2f), At(.85f, .87f, .11f), At(.59f, .71f, .055f), At(.33f, .54f), At(.18f, .32f));
        air.Poly(Face, opacity, At(.20f, .04f, .055f), At(.43f, .03f, .12f), At(.74f, .27f, .20f),
            At(.88f, .70f, .20f), At(.73f, .66f, .16f), At(.50f, .50f, .10f), At(.28f, .31f, .03f));
        air.Bar(At(.18f, .12f), At(.82f, .65f, .19f), 1.4f, Crest, opacity * .83f);
        for (int notch = 1; notch <= 3; notch++)
        {
            float along = .19f + notch * .14f;
            air.Bar(At(along, .20f + notch * .09f, .13f), At(along + .18f, .40f + notch * .13f, .17f),
                .75f, Mid, opacity * .76f);
        }
    }

    /// <summary>从脚点沿宽腹铺出结实的兜面，着地后分层压低，最后收回内羽。</summary>
    /// <param name="span">本帧的翼展。</param>
    /// <param name="lift">翼尖抬高的比例。</param>
    /// <param name="seat">从真实落地开始的压平进度。</param>
    /// <param name="opacity">本帧的可见度。</param>
    private void DrawShell(float span, float lift, float seat, float opacity)
    {
        Vector2 At(float x, float y, float z) => Project(span, x, y, z * lift);
        air.Poly(Rim, opacity, At(-.035f, -.016f, .03f), At(.16f, .095f, .15f), At(.40f, .184f, .375f),
            At(.71f, .214f, .80f), At(.99f, .155f, 1.04f), At(.91f, .024f, .90f), At(.67f, -.098f, .43f),
            At(.42f, -.13f, .20f), At(.17f, -.11f, .12f));
        air.Poly(Back, opacity, At(.014f, -.009f, .05f), At(.18f, .086f, .18f), At(.43f, .175f, .42f),
            At(.73f, .19f, .85f), At(.94f, .153f, 1.02f), At(.87f, .022f, .85f), At(.61f, -.065f, .40f),
            At(.37f, -.10f, .18f), At(.16f, -.079f, .105f));
        air.Poly(Face, opacity, At(.043f, .012f, .10f), At(.26f, .107f, .26f), At(.52f, .181f, .55f),
            At(.88f, .169f, .99f), At(.76f, .09f, .77f), At(.50f, .015f, .40f), At(.28f, -.035f, .23f),
            At(.15f, -.034f, .12f));
        for (int covert = 0; covert < 6; covert++)
        {
            float row = covert / 5f;
            float x = .12f + row * .56f;
            float height = Lerp(.14f, .77f, row);
            float roll = Lerp(.06f, .13f, row) * Lerp(1f, .55f, seat);
            air.Poly(Mid, opacity * .85f, At(x, .072f, height), At(x + .13f, .084f, height + .17f),
                At(x + .12f, -.010f, height + .12f), At(x + .054f, -roll, height - .024f),
                At(x + .025f, -.051f, height - .032f));
            air.Bar(At(x + .014f, .068f, height + .018f), At(x + .105f, .073f, height + .137f),
                1.25f, Crest, opacity * .77f);
        }
        Vector2 shoulder = At(.28f, .023f, .30f);
        Vector2 elbow = At(.56f, .081f, .62f);
        air.Bar(At(0f, 0f, 0f), shoulder, 2.35f, Rim, opacity);
        air.Bar(shoulder, elbow, 2.0f, Crest, opacity);
        air.Bar(elbow, At(.88f, .145f, .95f), 1.65f, Crest, opacity);
    }

    /// <summary>把贴地深度与离地高度分别投到以脚点为原点的画布。</summary>
    /// <param name="span">本帧的翼展。</param>
    /// <param name="x">沿翼展开的距离占翼展的比例。</param>
    /// <param name="y">脚点前后距离占翼展的比例。</param>
    /// <param name="height">相对脚点的高度占翼展的比例。</param>
    private static Vector2 Project(float span, float x, float y, float height) =>
        Centre + new Vector2(x, -y - height) * (span * Density);

    /// <summary>随原术收尽或取消释放两个画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
