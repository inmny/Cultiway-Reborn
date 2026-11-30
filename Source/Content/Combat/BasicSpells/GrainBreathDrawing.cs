using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画一口淡绿叶风，以及触及时贴着原株错时倒伏的浅金穗束。</summary>
internal sealed class GrainBreathDrawing : IDisposable
{
    /// <summary>风尖碰到麦株时距田面的高度。</summary>
    internal const float ContactHeight = .39f;

    /// <summary>画布像素密度、中心和叶风与穗束共用的色板。</summary>
    private const int Size = 40;
    private const float Density = 12f;
    private const string Edge = "#455137", Green = "#92ad63", Leaf = "#c0d891";
    private const string Ochre = "#a68948", Gold = "#e2c778", Light = "#fff0b1";
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>贴着风口移动的透明画布与风的屏幕朝向。</summary>
    private readonly PixelWorldCanvas canvas;
    private Vector2 along, across;
    private float lean;

    /// <summary>从地图来向取得屏幕上的风向和穗束倾倒的一侧。</summary>
    /// <param name="root">本次施放的游戏画层根节点。</param>
    /// <param name="direction">施术者到麦株的地面方向。</param>
    internal GrainBreathDrawing(Transform root, Vector2 direction)
    {
        canvas = new PixelWorldCanvas(root, "催穗 · 叶风穗线", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        Face(direction, Vector3.one);
    }

    internal void Face(Vector2 direction, Vector3 size)
    {
        along = new Vector2(direction.x, -direction.y).normalized;
        across = new Vector2(-along.y, along.x);
        lean = direction.x < 0f ? -1f : 1f;
        canvas.SetWorldScale(size.x, size.y);
    }

    /// <summary>由风尖拖出两道断续叶片，行进后半段向选中的一格收窄。</summary>
    /// <param name="point">风尖的实际屏幕平面位置。</param>
    /// <param name="travel">从手边到麦株的进度。</param>
    /// <param name="gather">出手前风条的展开程度。</param>
    internal void Wind(Vector2 point, float travel, float gather)
    {
        canvas.Clear();
        canvas.Place(point, false);
        float length = Mathf.Lerp(3f, 11f, gather) * Mathf.Lerp(1f, .76f, travel);
        float fan = Mathf.Lerp(2.1f, .65f, travel);
        Brush(Centre, length, fan, gather * .90f);
        Vector2 chip = Centre - along * (length * .62f + 2f) + across * (2f + Mathf.Sin(travel * 7f));
        Nib(chip, along, 2.4f, Green, gather * (1f - .35f * travel));
        canvas.Publish();
    }

    /// <summary>空收时只让叶风合拢，推进后让实色穗头随弯曲的茎秆落下。</summary>
    /// <param name="foot">原株在地图上的根部位置。</param>
    /// <param name="age">当前收势的进度。</param>
    /// <param name="grew">原版是否确认推进了一阶段。</param>
    internal void Settle(Vector2 foot, float age, bool grew)
    {
        canvas.Clear();
        canvas.Place(foot, false);
        Vector2 touch = Centre + Vector2.down * (ContactHeight * Density);
        float wind = 1f - Mathf.InverseLerp(0f, grew ? .44f : 1f, age);
        if (wind > 0f)
            Brush(touch + along * (age * 3f), 3f + wind * 5f, .55f + wind, wind * .76f);

        if (grew)
        {
            Stalk(Centre + new Vector2(-lean * 1.8f, 0f), 10f, -.13f, age, .09f);
            Stalk(Centre + new Vector2(lean * 1.9f, .8f), 8.6f, .16f, age, .16f);
            Stalk(Centre, 12.3f, .04f, age, 0f);
            for (int index = 0; index < 3; index++)
            {
                float drift = Mathf.InverseLerp(.32f + index * .045f, .92f, age);
                if (drift <= 0f) continue;
                Vector2 start = touch + new Vector2(lean * (2f + index), -2f - index);
                Vector2 end = start + new Vector2(lean * (2.2f + index), 1.5f + index);
                Nib(Vector2.Lerp(start, end, drift), along, 1.6f, index == 1 ? Gold : Leaf, (1f - drift) * .84f);
            }
        }
        canvas.Publish();
    }

    /// <summary>画有深缘的叶风前沿和一条分开的叶尾。</summary>
    /// <param name="tip">风尖所在像素。</param>
    /// <param name="length">从风尖到叶尾的长度。</param>
    /// <param name="fan">风条前后的开合宽度。</param>
    /// <param name="alpha">当前可见度。</param>
    private void Brush(Vector2 tip, float length, float fan, float alpha)
    {
        Vector2 shoulder = tip - along * (length * .33f) + across * (.6f + fan);
        Vector2 belly = tip - along * (length * .37f) - across * (1.2f + fan * .23f);
        Vector2 notch = tip - along * (length * .57f) + across * .52f;
        Vector2 tail = tip - along * length - across * (fan * .8f);
        canvas.Poly(Edge, alpha, tip, shoulder, tail, notch, belly);
        canvas.Poly(Leaf, alpha, tip - along * .8f, shoulder - across * .85f,
            tail + along * 1.1f, notch - across * .6f, belly + across * .63f);
        canvas.Bar(shoulder - across * .65f, tip - along * 1.4f, .48f, Light, alpha * .88f);
        canvas.Bar(tail - across * 1.8f, belly - across * 1.9f, .53f, Green, alpha * .8f);
    }

    /// <summary>画一条有两段弧度的茎，并用两对交错的实色芒粒勾出麦穗。</summary>
    /// <param name="root">这一条穗线的脚点。</param>
    /// <param name="length">完整抽出后的高度。</param>
    /// <param name="spread">与同束其他茎的横向分差。</param>
    /// <param name="age">收势进度。</param>
    /// <param name="delay">这一茎相较于第一茎的起落时差。</param>
    private void Stalk(Vector2 root, float length, float spread, float age, float delay)
    {
        float beat = Mathf.InverseLerp(delay, .96f, age);
        float arch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .68f, beat));
        float trail = Mathf.InverseLerp(.52f, .96f, beat);
        float alpha = 1f - Mathf.InverseLerp(.53f, .91f, beat);
        if (alpha <= 0f) return;

        float size = length * Mathf.Lerp(.53f, 1f, Mathf.SmoothStep(0f, 1f, beat * 6f)) * (1f - trail * .29f);
        Vector2 knot = root + new Vector2(lean * size * (.08f + spread * .4f + arch * .26f), -size * (.41f - arch * .20f));
        Vector2 head = root + new Vector2(lean * size * (.12f + spread + arch * .79f), -size * (.76f - arch * .48f));
        Vector2 axis = (head - knot).normalized;
        Vector2 side = new(-axis.y, axis.x);
        Vector2 tip = head + axis * (size * .25f);
        canvas.Bar(root, knot, 1.05f, Edge, alpha);
        canvas.Bar(knot, head, 1.05f, Edge, alpha);
        canvas.Bar(root, knot, .54f, Green, alpha);
        canvas.Bar(knot, head, .60f, Leaf, alpha);
        canvas.Bar(head - axis * 1.6f, tip, .76f, Gold, alpha);
        for (int index = 0; index < 2; index++)
        {
            Vector2 joint = Vector2.Lerp(head - axis * 1.15f, tip, index * .45f);
            float width = index == 0 ? 2.05f : 1.55f;
            canvas.Poly(Ochre, alpha, joint - axis * 1.2f, joint - side * width + axis * .8f,
                joint + axis * 2.35f, joint + side * width + axis * 1.35f);
            canvas.Poly(index == 0 ? Gold : Light, alpha, joint - axis * .45f,
                joint - side * (width - .55f) + axis, joint + axis * 2.3f, joint + side * .55f + axis);
        }
        canvas.Bar(tip - axis * .6f, tip + axis * 1.2f, .51f, Light, alpha);
    }

    /// <summary>画从风条或穗尖分出去的小叶片。</summary>
    /// <param name="centre">叶片中心像素。</param>
    /// <param name="axis">叶尖方向。</param>
    /// <param name="size">叶片的半长。</param>
    /// <param name="color">叶片的本色。</param>
    /// <param name="alpha">叶片的可见度。</param>
    private void Nib(Vector2 centre, Vector2 axis, float size, string color, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        canvas.Poly(color, alpha, centre - axis * size, centre + side, centre + axis * size, centre - side);
    }

    /// <summary>收去这次施放唯一的画布。</summary>
    public void Dispose() => canvas.Dispose();
}
