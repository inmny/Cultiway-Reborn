using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把伏烬画成一座裂开的炭床，踏入时从脚边翻出高低相间的火舌。</summary>
internal sealed class EmberSnareGrandDrawing : IDisposable
{
    /// <summary>从触点翻起到最后一批炭屑落回的时间。</summary>
    internal const float StrikeFor = .82f;

    /// <summary>画布大小、每格像素数和本地中心。</summary>
    private const int Size = 240, Density = 8;
    private static readonly Vector2 Origin = Vector2.one * (Size * .5f);

    /// <summary>炭床侧面、碎炭亮面及翻焰的三层色板。</summary>
    private const string Char = "#2D2329", Brick = "#7B2F28", Red = "#CB432D", Orange = "#F28137",
        Amber = "#FFBC52", Core = "#FFE7A4";

    /// <summary>贴地炭床留在原阵位，上层跟随本次真实触点。</summary>
    private readonly PixelWorldCanvas ground, flame;
    private readonly float radius;
    private readonly SpellAppearance appearance;
    private readonly int seed;

    /// <summary>保存实际触发范围和本次固定的炭片布局种子。</summary>
    /// <param name="root">本次施放所属的图层根。</param>
    /// <param name="centre">炭床的实际落点。</param>
    /// <param name="seed">炭片和火舌使用的固定种子。</param>
    /// <param name="radius">地面实际触发半径。</param>
    /// <param name="appearance">巨相的目标大小和生长时间。</param>
    internal EmberSnareGrandDrawing(Transform root, Vector2 centre, int seed, float radius, SpellAppearance appearance)
    {
        this.radius = radius;
        this.appearance = appearance;
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "伏烬 · 裂炭床", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
        flame = new PixelWorldCanvas(root, "伏烬 · 翻火舌", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        ground.Place(centre, false);
    }

    /// <summary>粗炭块从中心向实际触发边界裂开，边缘晚一些透出火色。</summary>
    /// <param name="age">炭床落地以来的时间。</param>
    /// <param name="fade">回暗进度。</param>
    internal void DrawMound(float age, float fade)
    {
        ground.Clear();
        PaintBed(age, 1f - fade, (1f - fade) * .82f);
        ground.Publish();
    }

    /// <summary>把脚边卷起的火根和离地的火舌分层画出，再让尖端折下并落回碎炭。</summary>
    /// <param name="foot">踩入者的真实脚点。</param>
    /// <param name="direction">从炭床中心朝向触点的方向。</param>
    /// <param name="contactAt">从放下伏烬到实际触发的时间。</param>
    /// <param name="age">实际触发以来的时间。</param>
    internal void DrawStrike(Vector3 foot, Vector2 direction, float contactAt, float age)
    {
        ground.Clear();
        flame.Clear();
        float left = 1f - Clamp01(age / StrikeFor);
        if (left > 0f)
        {
            PaintBed(contactAt, left, left * left);
            flame.Place((Vector2)foot + Vector2.up * foot.z, false);
            float scale = Look(contactAt + age);
            float lean = direction.x * .17f;

            // 重炭先从脚边掀开。几片宽火面分别向外卷，暗缝露出后才看见内部亮芯。
            for (int index = 0; index < 3; index++)
            {
                float side = index - 1f;
                float beat = age - (.035f + (1f - Abs(side)) * .065f);
                if (beat < 0f || beat >= .62f) continue;
                float rise = PixelMotion.EaseOut(Clamp01(beat / .17f));
                float fold = InverseLerp(.19f, .62f, beat);
                float height = Lerp(3f, Lerp(40f, 30f, Abs(side)), rise) * scale * (1f - .72f * fold);
                float breadth = Lerp(5f, 20f, rise) * scale * (1f - .53f * fold);
                Vector2 root = Origin + new Vector2(side * radius * Density * .45f, Abs(side) * 2f);
                PaintTongue(root, breadth, height, lean + side * .54f, fold);
            }

            float scorch = 1f - InverseLerp(.06f, .24f, age);
            float rootWidth = radius * Density;
            flame.Poly(Amber, scorch, Origin + new Vector2(-rootWidth, 1f), Origin + new Vector2(-rootWidth * .38f, -5f),
                Origin + new Vector2(0f, -2f), Origin + new Vector2(rootWidth * .46f, -6f),
                Origin + new Vector2(rootWidth, 1f), Origin + new Vector2(rootWidth * .52f, 4f),
                Origin + new Vector2(-rootWidth * .62f, 4f));
            PaintCinders(age, scale, left);
        }
        ground.Publish();
        flame.Publish();
    }

    /// <summary>用同一实际半径为炭盘画暗边，随增长在外圈补上不规则炭片。</summary>
    /// <param name="age">炭床落下以来的时间。</param>
    /// <param name="alpha">暗炭的可见度。</param>
    /// <param name="heat">炭片裂缝当前的亮度。</param>
    private void PaintBed(float age, float alpha, float heat)
    {
        float size = radius * Density;
        float scale = Look(age);
        float spread = size * Lerp(.49f, .89f, (scale - 1f) / 1.6f);
        ground.Disc(Origin, size, size, Char, alpha * .64f);
        int chunks = CeilToInt(7f + 5f * scale);
        for (int index = 0; index < chunks; index++)
        {
            float irregular = PixelMotion.Noise(seed, index);
            float angle = index * 2.399963f;
            float distance = spread * Sqrt((index + .4f) / chunks);
            var point = Origin + new Vector2(Cos(angle), Sin(angle)) * distance;
            float half = (1.4f + irregular * 2f) * (.67f + scale * .15f);
            ground.Poly(Char, alpha, point + new Vector2(-half, 1f), point + new Vector2(-half * .5f, -half),
                point + new Vector2(half * .5f, -half * .7f), point + new Vector2(half, half * .3f),
                point + new Vector2(half * .55f, half));
            ground.Poly(Brick, alpha, point + new Vector2(-half * .72f, -.4f), point + new Vector2(-half * .24f, -half * .75f),
                point + new Vector2(half * .48f, -half * .45f), point + new Vector2(half * .72f, .25f));
            if (index % 3 == 0)
                ground.Box(point.x - .5f, point.y, 2f, 1f, Orange, heat * (.54f + irregular * .46f));
        }
    }

    /// <summary>每一瓣火舌由压暗的背槽、滚向镜头的卷边和短亮芯组成。</summary>
    /// <param name="point">火舌脚边的根部。</param>
    /// <param name="width">火舌横宽。</param>
    /// <param name="height">当前的抬升高度。</param>
    /// <param name="lean">沿实际踩入方向顺势偏斜的比例。</param>
    /// <param name="fold">焰尖向下折回的进度。</param>
    private void PaintTongue(Vector2 point, float width, float height, float lean, float fold)
    {
        float opacity = 1f - InverseLerp(.52f, 1f, fold);
        Vector2 At(float x, float y)
        {
            float spread = Lerp(.15f, 1f, SmoothStep(0f, 1f, Clamp01(y * 3f)));
            float curl = y * (1f - y * (.38f + fold * .42f));
            return point + new Vector2(width * x * spread + height * lean * curl, -height * y);
        }
        flame.Poly(Brick, opacity, At(-1.02f, 0f), At(-.92f, .29f), At(-.95f, .61f), At(-.62f, .83f),
            At(-.47f, .72f), At(-.04f, 1f), At(.28f, .86f), At(.26f, .67f), At(.79f, .79f - fold * .22f),
            At(1.1f, .46f), At(.78f, .31f), At(.57f, 0f));
        flame.Poly(Red, opacity, At(-.85f, 0f), At(-.72f, .31f), At(-.77f, .6f), At(-.61f, .74f), At(-.41f, .63f),
            At(-.1f, .9f), At(.17f, .82f), At(.14f, .61f), At(.72f, .69f - fold * .19f), At(.89f, .46f),
            At(.58f, .24f), At(.47f, 0f));
        flame.Poly(Orange, opacity, At(-.67f, 0f), At(-.51f, .31f), At(-.43f, .58f), At(-.22f, .53f),
            At(-.07f, .77f), At(.06f, .58f), At(.52f, .61f - fold * .18f), At(.71f, .44f),
            At(.43f, .24f), At(.3f, .07f));
        if (fold < .74f)
        {
            flame.Poly(Amber, opacity, At(-.55f, 0f), At(-.39f, .31f), At(-.19f, .44f), At(-.04f, .65f),
                At(.02f, .47f), At(.4f, .5f - fold * .2f), At(.53f, .39f), At(.22f, .18f), At(.1f, 0f));
            flame.Poly(fold < .3f ? Core : Orange, opacity, At(-.51f, 0f), At(-.31f, .32f), At(-.15f, .38f),
                At(-.07f, .52f), At(-.03f, .34f), At(.14f, .28f), At(.04f, .12f));
        }
    }

    /// <summary>碎屑从脚边分批飞开并回落，保留火舌退去后的短暂余势。</summary>
    /// <param name="age">触发以来的时间。</param>
    /// <param name="scale">当前巨相大小。</param>
    /// <param name="left">余焰剩余比例。</param>
    private void PaintCinders(float age, float scale, float left)
    {
        int count = CeilToInt(9f * scale);
        for (int index = 0; index < count; index++)
        {
            float variety = PixelMotion.Noise(seed, 42 + index);
            float travel = (age - .10f - variety * .13f) / .56f;
            if (travel <= 0f || travel >= 1f) continue;
            float sign = index % 2 == 0 ? 1f : -1f;
            float x = Origin.x + sign * Lerp(4f, 18f + variety * 15f, travel) * scale;
            float y = Origin.y - (14f + variety * 18f) * scale * 4f * travel * (1f - travel);
            var chip = new Vector2(x, y);
            float edge = 1f + variety * 3f;
            flame.Poly(Char, left, chip + new Vector2(-edge, 0f), chip + new Vector2(.2f, -edge),
                chip + new Vector2(edge, -.5f), chip + new Vector2(edge * .72f, edge * .58f));
            flame.Box(chip.x - .5f, chip.y - edge * .57f, edge, 1f, travel < .32f ? Amber : Red, left);
        }
    }

    /// <summary>在画布内取当前大小，保持碎炭粒度与火舌高度可见。</summary>
    /// <param name="age">这处伏烬落下以来的时间。</param>
    private float Look(float age) => Clamp(appearance.At(age, appearance.Seconds), 1f, 2.6f);

    /// <summary>施放结束时回收贴地和上层图样。</summary>
    public void Dispose()
    {
        ground.Dispose();
        flame.Dispose();
    }
}
