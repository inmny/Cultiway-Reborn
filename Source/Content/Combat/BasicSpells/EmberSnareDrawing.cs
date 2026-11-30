using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原版俯视画法。暗红炭斑贴地，确认实际踩入后，亮芯才从脚边向上翻。</summary>
internal sealed class EmberSnareDrawing : IDisposable
{
    /// <summary>翻焰和空场回暗的世界秒数。</summary>
    internal const float StrikeFor = .22f, FadeFor = .14f;

    /// <summary>小画布的边长和每格像素数。</summary>
    private const int Size = 28, Density = 12;

    /// <summary>翻焰抬到最高、焰尖收回的时点。</summary>
    private const float PeakAt = .048f, FlameFor = .135f;

    /// <summary>脚边翻焰从暗壳到最内层亮芯的色板。</summary>
    private const string Char = "#29242B", Brick = "#89392C", Red = "#C54B2D", Orange = "#F18039",
        Amber = "#FFB449", Core = "#FFE4A1";

    /// <summary>画布中心在实际地面或脚点的投影处。</summary>
    private static readonly Vector2 Origin = Vector2.one * (Size * .5f);

    /// <summary>从上往下铺开的扁炭片。空格露地，暗红和橙红只在夹缝里透出。</summary>
    private static readonly string[] CoalBed =
    {
        "    aa           ",
        "  aabca     aa   ",
        " abbrrba  abca   ",
        "abcrhba  abhbaa  ",
        "abbaa bhrhrrca ab",
        " aa  abrrbbcaa a ",
        "    abbaa aa     ",
        "     a           "
    };
    /// <summary>固定炭片轮廓只整理一次，每行三段以便准确传给显卡。</summary>
    private static readonly Vector2[] CoalRows = PackRows();

    /// <summary>把每格的色板编号压成三位，保留原有手绘轮廓。</summary>
    private static Vector2[] PackRows()
    {
        var rows = new Vector2[CoalBed.Length * 2];
        for (int row = 0; row < CoalBed.Length; row++)
        {
            int first = 0, second = 0, third = 0;
            for (int column = 0; column < CoalBed[row].Length; column++)
            {
                int color = " abcrh".IndexOf(CoalBed[row][column]);
                int value = color << (column % 8 * 3);
                if (column < 8) first |= value;
                else if (column < 16) second |= value;
                else third |= value;
            }
            rows[row * 2] = new Vector2(first, second);
            rows[row * 2 + 1] = new Vector2(third, 0f);
        }
        return rows;
    }

    /// <summary>脚下的炭斑和贴着脚尖抬起的短焰各用一层。</summary>
    private readonly PixelWorldCanvas ground, flame;

    /// <summary>固定炭片朝向和本次翻出的碎屑。</summary>
    private readonly int seed;

    /// <summary>在实地点选处安放贴地图层，另备实际接触时的短焰图层。</summary>
    /// <param name="root">专属施放的原版画层根。</param>
    /// <param name="centre">本次伏烬的准确点选位置。</param>
    /// <param name="seed">同一次施放的固定轮廓种子。</param>
    internal EmberSnareDrawing(Transform root, Vector2 centre, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "伏烬 · 炭屑", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
        flame = new PixelWorldCanvas(root, "伏烬 · 翻焰", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        ground.Place(centre, PixelMotion.Noise(seed, 3) < .5f);
    }

    internal void Place(Vector3 point, Vector3 size)
    {
        ground.Place((Vector2)point + Vector2.up * point.z, PixelMotion.Noise(seed, 3) < .5f);
        ground.SetWorldScale(size.x, size.y);
        flame.SetWorldScale(size.x, size.y);
    }

    /// <summary>炭片贴地，亮处收在内部。到期先冷掉缝里的红光，再原地消隐。</summary>
    /// <param name="fade">从超时开始回暗的进度，零为仍在等待。</param>
    internal void DrawMound(float fade)
    {
        ground.Clear();
        float remaining = 1f - fade;
        float warm = remaining * remaining;
        int top = (Size - CoalBed.Length) / 2;
        int left = (Size - CoalBed[0].Length) / 2;
        ground.SpellInk(PixelSpellInk.EmberBed, new Rect(left, top, CoalBed[0].Length, CoalBed.Length),
                new Vector4(left, top, remaining, warm), default, data: CoalRows);
        ground.Publish();
    }

    /// <summary>以实际触点压亮脚下，再翻出短焰，最后只留下几粒降温的碎屑。</summary>
    /// <param name="foot">翻焰瞬间的实际脚点和离地高度。</param>
    /// <param name="direction">从伏烬中心到实际触点的方向。</param>
    /// <param name="age">从翻焰开始算的世界秒数。</param>
    internal void DrawStrike(Vector3 foot, Vector2 direction, float age)
    {
        ground.Clear();
        flame.Clear();
        if (age < StrikeFor)
        {
            ground.Place(foot, false);
            float remaining = 1f - age / StrikeFor;
            ground.Poly(Char, remaining, Origin + new Vector2(-5f, 1f), Origin + new Vector2(-2f, -1.6f),
                Origin + new Vector2(2f, -1.4f), Origin + new Vector2(4.8f, .3f), Origin + new Vector2(1f, 2f),
                Origin + new Vector2(-2f, 1.6f));
            ground.Box(Origin.x - 2f, Origin.y, 4f, 1f, Brick, remaining * remaining);
            flame.Place((Vector2)foot + Vector2.up * foot.z, direction.x < 0f);
            if (age < FlameFor) DrawFold(age);
            DrawChips(age);
        }
        ground.Publish();
        flame.Publish();
    }

    /// <summary>焰芯连着脚底抬起，尖端先退，脚边的火口再由黄转红。</summary>
    /// <param name="age">实际接触后已经过去的世界秒数。</param>
    private void DrawFold(float age)
    {
        float lift = Clamp01(age / PeakAt);
        float fall = InverseLerp(PeakAt, FlameFor, age);
        float height = Lerp(2.8f, 9.6f, PixelMotion.EaseOut(lift)) * (1f - fall * .88f);
        float width = Lerp(4.5f, 3.6f, lift) * (1f - fall * .52f);
        float opacity = 1f - InverseLerp(.73f, 1f, fall);
        Vector2 At(float across, float up) => Origin + new Vector2(across * width, -up * height);

        flame.Poly(Red, opacity, At(-1f, -.16f), At(-.8f, .24f), At(-.49f, .52f), At(-.28f, .33f),
            At(.06f, .74f), At(.64f, 1f), At(.48f, .53f), At(.82f, .65f - .29f * fall),
            At(.97f, .21f), At(.6f, -.16f));
        flame.Poly(Orange, opacity, At(-.83f, -.15f), At(-.54f, .27f), At(-.37f, .21f), At(-.05f, .54f),
            At(.47f, .84f - .29f * fall), At(.37f, .43f), At(.69f, .34f), At(.61f, -.15f));
        if (fall < .76f)
            flame.Poly(fall < .31f ? Core : Amber, 1f, At(-.58f, -1f / height), At(-.43f, .18f),
                At(-.19f, .33f), At(.06f, .49f), At(.36f, .67f - .28f * fall), At(.29f, .32f),
                At(.49f, .14f), At(.28f, -1f / height));
    }

    /// <summary>几粒炭屑错时掀离火口，边分开边降温，落下前逐粒熄灭。</summary>
    /// <param name="age">实际接触后已经过去的世界秒数。</param>
    private void DrawChips(float age)
    {
        for (int index = 0; index < 6; index++)
        {
            float variation = PixelMotion.Noise(seed, 7 + index);
            float start = .034f + index * .009f;
            float life = Lerp(.078f, .13f, variation);
            float time = (age - start) / life;
            if (time < 0f || time >= 1f) continue;

            float side = index % 2 == 0 ? 1f : -1f;
            float across = side * Lerp(2.4f + variation, 6.1f + 4.1f * variation, PixelMotion.EaseOut(time));
            float rise = Lerp(.9f, 3.8f, variation) + 4f * time * (1f - time) * (1.3f + 3f * variation);
            float width = index % 3 == 0 && time < .48f ? 2f : 1f;
            string color = time < .25f ? Orange : time < .64f ? Red : Brick;
            flame.Box(Origin.x + across, Origin.y - rise, width, 1f, color, 1f - InverseLerp(.62f, 1f, time));
        }
    }

    /// <summary>收回本次使用的两个游戏画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        flame.Dispose();
    }
}
