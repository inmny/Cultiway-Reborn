using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把贴地圆弧抬成几段向心翻倒的水墙，再沿同一片水面排走余水。</summary>
internal sealed class UndertowBreakerDrawing : IDisposable
{
    /// <summary>真实回抽之后留给卷浪和水沫的世界秒数。</summary>
    internal const float EbbTime = .82f;

    /// <summary>保持相同像素密度，远景由水的实体面积辨认。</summary>
    private const int Density = 16, Ribs = 9, Cells = 5;

    /// <summary>压在地面的暗水、升起的水壁和沿折口滑下的白沫。</summary>
    private const string Bed = "#102e47", Deep = "#165276", Body = "#207e9f",
        Shelf = "#3eacc3", Edge = "#8ddfe0", Foam = "#e6fff3";

    /// <summary>同一圆心的水面、人物身后的水墙和人物身前的水墙。</summary>
    private readonly PixelWorldCanvas ground, rear, front;

    /// <summary>固定的水缘大小、增长目标、画布原点和实例种子。</summary>
    private readonly float radius, angleOffset;
    private readonly SpellAppearance appearance;
    private readonly Vector2 origin;
    private readonly int seed;

    /// <summary>按实际作用半径留足平面，额外留出水墙抬高所需的画布。</summary>
    /// <param name="parent">本次施放使用的世界画层根。</param>
    /// <param name="centre">实际选中的水圈中心。</param>
    /// <param name="seed">本圈固定的纹理种子。</param>
    /// <param name="radius">实际能拉动敌人的地面半径。</param>
    /// <param name="appearance">水墙高度与长成所需的时间。</param>
    internal UndertowBreakerDrawing(Transform parent, Vector2 centre, int seed, float radius, SpellAppearance appearance)
    {
        this.seed = seed;
        this.radius = radius;
        this.appearance = appearance;
        angleOffset = PixelMotion.Noise(seed, 0) * 2f * PI;
        int size = 2 * CeilToInt((radius + 6.8f) * Density);
        origin = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(parent, "绊流 · 暗湾底", RenderSortingLayerNames.EffectsBack_3, 1,
            size, size, Density);
        rear = new PixelWorldCanvas(parent, "绊流 · 远侧倒潮", RenderSortingLayerNames.EffectsBack_3, 4,
            size, size, Density);
        front = new PixelWorldCanvas(parent, "绊流 · 近侧倒潮", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
        Place(centre);
    }

    internal void Place(Vector3 centre)
    {
        Vector2 point = (Vector2)centre + Vector2.up * centre.z;
        ground.Place(point, false);
        rear.Place(point, false);
        front.Place(point, false);
    }

    /// <summary>先从地面画出整圈边界，回抽后让各段卷口错时翻向中心。</summary>
    /// <param name="elapsed">本水圈起手以来的世界秒数。</param>
    /// <param name="after">实际回抽后的世界秒数，负值表示还在预警。</param>
    /// <param name="prepareTime">实际回抽前的预警时间。</param>
    internal void Draw(float elapsed, float after, float prepareTime)
    {
        ground.Clear();
        rear.Clear();
        front.Clear();
        float ready = Clamp01(elapsed / prepareTime);
        float lift = Min(5.6f, .82f + appearance.At(elapsed, appearance.Seconds) * 1.17f);
        for (int index = 0; index < Ribs; index++)
        {
            float angle = angleOffset + index * (2f * PI / Ribs);
            float width = 2f * PI / Ribs * Lerp(.82f, 1.02f, Grain(index, 0));
            float age = after < 0f ? after : after - (index % 3) * .026f;
            DrawRib(index, angle, width, ready, age, lift);
        }
        ground.Cut(new Vector4(origin.x, origin.y, radius * Density, -3f));
        ground.Publish();
        rear.Publish();
        front.Publish();
    }

    /// <summary>绘一段错时翻卷的水墙，暗水留在原来的作用边界以内。</summary>
    /// <param name="index">当前水墙在圆周上的顺序。</param>
    /// <param name="angle">水墙一端的地面方向。</param>
    /// <param name="width">该段在圆周上占的角度。</param>
    /// <param name="ready">贴地水缘的蓄势比例。</param>
    /// <param name="age">该段水墙的卷浪时间。</param>
    /// <param name="lift">当前能抬起的最大高度。</param>
    private void DrawRib(int index, float angle, float width, float ready, float age, float lift)
    {
        float run = SmoothStep(0f, 1f, InverseLerp(0f, .56f, age));
        float ebb = SmoothStep(0f, 1f, InverseLerp(.40f, .79f, age));
        float crest = age < 0f ? Lerp(.06f, .49f, ready * ready) :
            SmoothStep(.49f, 1f, InverseLerp(0f, .10f, age)) * (1f - .95f * run);
        float opacity = (1f - ebb) * Lerp(.43f, 1f, ready);
        float toe = Lerp(radius * .92f, radius * .16f, run);
        float wake = Lerp(radius * .997f, radius * .45f, run * run);
        float root = Max(radius * .035f, toe - Lerp(radius * .13f, radius * .35f, crest));
        float twist = run * .28f;
        for (int cell = 0; cell < Cells; cell++)
        {
            float a = cell / (float)Cells, b = (cell + 1f) / Cells;
            float from = angle + width * a, to = angle + width * b;
            float uneven = Lerp(.73f, 1f, Grain(index, 1));
            float h0 = lift * crest * uneven * Lerp(.23f, 1f, Sin(a * PI));
            float h1 = lift * crest * uneven * Lerp(.23f, 1f, Sin(b * PI));
            Vector2 toeA = Point(toe, from + twist), toeB = Point(toe, to + twist);
            Vector2 wakeA = Point(wake, from), wakeB = Point(wake, to);
            Vector2 rootA = Point(root, from + twist), rootB = Point(root, to + twist);
            ground.Poly(Bed, opacity * .75f, wakeA, wakeB, rootB, rootA);
            ground.Poly(Body, opacity * .77f, toeA, toeB, rootB, rootA);
            ground.Poly(Shelf, opacity * .78f, wakeA, wakeB,
                Vector2.Lerp(wakeB, toeB, .65f), Vector2.Lerp(wakeA, toeA, .65f));

            PixelWorldCanvas water = Sin((from + to) * .5f + twist) < 0f ? rear : front;
            Vector2 lipA = Point(Lerp(toe, root, crest), from + twist, h0);
            Vector2 lipB = Point(Lerp(toe, root, crest), to + twist, h1);
            Vector2 foldA = Point(root + .12f, from + twist, h0 * .63f);
            Vector2 foldB = Point(root + .12f, to + twist, h1 * .63f);
            water.Poly(Deep, opacity * .95f, toeA, toeB, foldB, foldA);
            water.Poly(Body, opacity * .97f, toeA, toeB, lipB, lipA);
            water.Poly(Shelf, opacity * .95f, foldA, foldB, lipB, lipA);
            water.Bar(lipA, lipB, Lerp(1.3f, 3.6f, crest), Edge, opacity);
            if (cell % 2 == index % 2 && age >= 0f)
            {
                water.Bar(lipA, Vector2.Lerp(lipA, foldB, .6f), 1.7f, Foam, opacity * .87f);
                DrawFoam(water, index, cell, lipA, rootA, age, opacity);
            }
        }
    }

    /// <summary>在卷口留下短沫，脱离水墙后向同一圈内落回。</summary>
    /// <param name="water">卷口所在的远侧或近侧画层。</param>
    /// <param name="index">水墙编号。</param>
    /// <param name="cell">短沫出生的水墙分段。</param>
    /// <param name="lip">当下卷口的像素位置。</param>
    /// <param name="foot">与卷口相对应的地面位置。</param>
    /// <param name="age">从实际回抽开始的时间。</param>
    /// <param name="opacity">所在水墙仍可见的程度。</param>
    private void DrawFoam(PixelWorldCanvas water, int index, int cell, Vector2 lip, Vector2 foot,
        float age, float opacity)
    {
        float flight = InverseLerp(.04f + .019f * cell, .53f, age);
        float spray = Sin(flight * PI);
        float drift = (Grain(index, cell + 2) - .5f) * .56f;
        Vector2 drop = Vector2.Lerp(lip, foot, flight) +
            new Vector2(drift * spray, -.72f * spray) * Density;
        water.Bar(drop, drop + new Vector2(drift * 6f, 1.8f + flight * 4f),
            1.7f + spray, Foam, opacity * spray);
    }

    /// <summary>沿地面圆弧取点，再把离地高度换到屏幕竖轴。</summary>
    /// <param name="distance">离水圈圆心的地面距离。</param>
    /// <param name="angle">地面圆弧上的位置。</param>
    /// <param name="height">相对地面的实际作画高度。</param>
    private Vector2 Point(float distance, float angle, float height = 0f) =>
        origin + new Vector2(Cos(angle) * distance, Sin(angle) * distance - height) * Density;

    /// <summary>取得一处在整次施放中固定的水纹起伏。</summary>
    /// <param name="index">水墙编号。</param>
    /// <param name="part">水墙内的纹理位置。</param>
    private float Grain(int index, int part) => PixelMotion.Noise(seed, index * 11 + part + 1);

    /// <summary>收尽地面水和两层水墙，归还画布。</summary>
    public void Dispose()
    {
        front.Dispose();
        rear.Dispose();
        ground.Dispose();
    }
}
