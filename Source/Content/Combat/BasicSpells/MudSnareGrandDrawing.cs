using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相把湿泥卷成成片的褶脊，触脚后从泥根扇开并逐层塌落。</summary>
internal sealed class MudSnareGrandDrawing : IDisposable
{
    /// <summary>透明画布尺寸和每格像素数。</summary>
    private const int Size = 160, Density = 8;
    /// <summary>湿泥的边缘、暗侧、泥面、断层和反光。</summary>
    private const string Rim = "#342922", Dark = "#574032", Mud = "#896549",
        Fold = "#b18a63", Wet = "#dbc29c";
    /// <summary>画布上对应世界脚点的位置。</summary>
    private static readonly Vector2 Middle = new(Size * .5f, Size * .66f);

    /// <summary>本阵位的画布、生长参数和泥褶取样种子。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly SpellAppearance appearance;
    private readonly int seed;

    /// <summary>从触脚到最后一片泥脊翻起的世界秒数。</summary>
    internal float GrowthTime => Mathf.Clamp(appearance.Seconds, .16f, 2f);
    /// <summary>给已确认触脚的画面留出生长、停顿及收泥时间。</summary>
    internal float ImpactTime => GrowthTime + 1.04f;

    /// <summary>准备人物背后的独立画布。</summary>
    /// <param name="parent">本次施法的地图画层。</param>
    /// <param name="seed">本次阵位的固定种子。</param>
    /// <param name="appearance">巨相倍率和生长时间。</param>
    internal MudSnareGrandDrawing(Transform parent, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        canvas = new PixelWorldCanvas(parent, "黏泥巨相", RenderSortingLayerNames.EffectsBack_3,
            0, Size, Size, Density);
    }

    /// <summary>在真实飞行位置画出压紧的泥卷，撞墙时缩回当前停点。</summary>
    /// <param name="point">泥卷实际位置和高度。</param>
    /// <param name="forward">泥卷的来向。</param>
    /// <param name="age">本阵位已经过的世界秒数。</param>
    /// <param name="flight">实际飞行比例。</param>
    /// <param name="miss">落空收拢比例。</param>
    internal void DrawClump(Vector3 point, Vector2 forward, float age, float flight, float miss)
    {
        Place(point);
        float size = Min(8f, appearance.At(age, GrowthTime));
        float curl = 1f - SmoothStep(0f, 1f, miss);
        float fold = Sin(PI * flight);
        float length = (.38f + .29f * size + .45f * fold) * curl;
        float width = (.24f + .17f * size) * curl;
        float height = (.15f + .36f * size) * curl;
        Vector2 Ground(float x, float y) => At(forward, x * length, y * width, point.z);
        canvas.Poly(Dark, curl, At(forward, -length, 0), At(forward, 0, -width),
            At(forward, length, 0), At(forward, 0, width));
        float drag = (.36f + flight * 1.35f) * curl;
        canvas.Poly(Mud, curl * .86f, At(forward, -length - drag, 0f),
            At(forward, -length * .42f, -width * .58f), At(forward, length * .15f, -.16f),
            At(forward, -length * .82f, width * .56f));
        DrawFold(Ground(-1f, .16f), Ground(.10f, -.82f), Ground(1f, 0f), height, curl);
        DrawFold(Ground(-.92f, .44f), Ground(.02f, .88f), Ground(.85f, .32f), height * .64f, curl);
        canvas.Publish();
    }

    /// <summary>由确实落泥的脚点铺开泥面，五道错拍湿褶向上翻卷后依次塌下。</summary>
    /// <param name="point">减速得到确认的实际脚点。</param>
    /// <param name="forward">泥块的来向。</param>
    /// <param name="age">自触脚后的世界秒数。</param>
    /// <param name="threadEnd">本次黏泥实际牵到的位置。</param>
    /// <param name="breakAge">泥丝断开后的时间，仍相连时为负值。</param>
    /// <returns>当前画出的横向宽度和最高翻泥高度。</returns>
    internal (float Span, float Height) DrawImpact(Vector2 point, Vector2 forward, float age, Vector2 threadEnd,
        float breakAge)
    {
        Place(point);
        float size = Min(8f, appearance.At(age, GrowthTime));
        float retreat = SmoothStep(0f, 1f, InverseLerp(GrowthTime + .46f, ImpactTime, age));
        float alpha = 1f - retreat;
        float width = (.38f + size * .39f) * Lerp(1f, .22f, retreat);
        float depth = (.25f + size * .58f) * Lerp(1f, .32f, retreat);
        Vector2 Ground(float x, float y) => At(forward, x * depth, y * width);
        canvas.Poly(Rim, alpha, Ground(-.67f, -.14f), Ground(-.38f, -.74f), Ground(.35f, -1),
            Ground(.88f, -.51f), Ground(.97f, .19f), Ground(.63f, .48f), Ground(.52f, .96f),
            Ground(-.23f, .76f), Ground(-.53f, .45f));
        canvas.Poly(Mud, alpha, Ground(-.51f, -.11f), Ground(-.21f, -.63f), Ground(.38f, -.80f),
            Ground(.75f, -.39f), Ground(.80f, .16f), Ground(.52f, .36f), Ground(.41f, .75f),
            Ground(-.16f, .59f), Ground(-.36f, .32f));

        // 两侧的泥舌先贴地滑开，保留泥脊之间的露底和真实根部。
        float flow = SmoothStep(0f, 1f, InverseLerp(.03f, GrowthTime, age));
        for (int side = -1; side <= 1; side += 2)
        {
            float reach = Lerp(.38f, 1.24f, flow);
            canvas.Poly(Rim, alpha, Ground(-.38f, .16f * side), Ground(-.25f, .72f * reach * side),
                Ground(.04f, reach * side), Ground(.37f, .85f * reach * side), Ground(.21f, .46f * side));
            canvas.Poly(Fold, alpha, Ground(-.24f, .31f * side), Ground(-.12f, .72f * reach * side),
                Ground(.07f, .91f * reach * side), Ground(.26f, .81f * reach * side),
                Ground(.12f, .44f * side));
            canvas.Bar(Ground(-.07f, .61f * reach * side), Ground(.09f, .84f * reach * side),
                .81f, Wet, alpha * .8f);
        }

        float toe = Lerp(.38f, 1.24f, flow);
        canvas.Poly(Rim, alpha, Ground(.11f, -.43f), Ground(.66f * toe, -.53f),
            Ground(toe, -.26f), Ground(1.05f * toe, .12f), Ground(.80f * toe, .32f), Ground(.43f, .38f));
        canvas.Poly(Mud, alpha, Ground(.25f, -.27f), Ground(.67f * toe, -.40f),
            Ground(.95f * toe, -.22f), Ground(.99f * toe, .07f), Ground(.75f * toe, .22f), Ground(.37f, .21f));
        canvas.Bar(Ground(.69f * toe, -.28f), Ground(.91f * toe, -.15f), .84f, Fold, alpha);
        canvas.Bar(Ground(.59f * toe, .10f), Ground(.81f * toe, .14f), .65f, Wet, alpha * .83f);

        float highest = 0f;
        for (int index = 0; index < 5; index++)
        {
            int band = index - 2;
            float side = band * .38f;
            float delay = Abs(band) * GrowthTime * .17f;
            float curl = SmoothStep(0f, 1f, InverseLerp(delay, GrowthTime, age));
            float collapse = SmoothStep(0f, 1f,
                InverseLerp(GrowthTime + .39f + (2 - Abs(band)) * .075f, ImpactTime, age));
            float uneven = .83f + PixelMotion.Noise(seed, index) * .27f;
            float height = (.28f + size * .69f) * (1f - Abs(band) * .12f) * uneven * curl * (1f - collapse);
            highest = Max(highest, height);
            float edge = Abs(side);
            DrawFold(Ground(-.39f + edge * .63f, side * .42f),
                Ground(.21f + edge * .42f, side - .13f),
                Ground(.80f - edge * .25f, side + .16f), height, alpha);
        }

        Vector2 step = threadEnd - point;
        float snap = SmoothStep(0f, 1f, InverseLerp(0f, .11f, breakAge));
        if (step.sqrMagnitude > .03f && snap < 1f)
        {
            Vector2 end = Middle + new Vector2(step.x, -step.y) * Density;
            Vector2 bend = Vector2.Lerp(Middle, end, .54f) + Vector2.down;
            canvas.Bar(Middle, bend, .72f, Rim, 1f - snap);
            canvas.Bar(bend, Vector2.Lerp(end, bend, snap), .63f, Wet, 1f - snap);
        }
        canvas.Publish();
        return (width * 2f * Lerp(.38f, 1.24f, flow), highest);
    }

    /// <summary>从泥褶的暗侧折到亮顶，再画一条随褶尖中断的湿断层。</summary>
    /// <param name="root">与泥面的连接点。</param>
    /// <param name="basePoint">泥脊中段的地面位置。</param>
    /// <param name="tip">褶脊朝外的一端。</param>
    /// <param name="height">当前世界高度。</param>
    /// <param name="alpha">随整片泥收尽的可见度。</param>
    private void DrawFold(Vector2 root, Vector2 basePoint, Vector2 tip, float height, float alpha)
    {
        if (height <= .03f) return;
        Vector2 rise = Vector2.down * (height * Density);
        Vector2 crest = basePoint + rise;
        Vector2 lip = Vector2.Lerp(basePoint, tip, .62f) + rise * .76f;
        canvas.Poly(Rim, alpha, root, basePoint, tip, lip, crest, root + rise * .36f);
        canvas.Poly(Dark, alpha, root, basePoint, tip, lip - rise * .18f,
            crest - rise * .16f, root + rise * .29f);
        canvas.Poly(Fold, alpha, root + rise * .36f, crest, lip, tip, lip - rise * .24f,
            crest - rise * .22f, root + rise * .15f);
        canvas.Bar(Vector2.Lerp(root + rise * .36f, crest, .47f), crest, .72f, Wet, alpha);
        canvas.Bar(Vector2.Lerp(crest, lip, .18f), Vector2.Lerp(crest, lip, .64f), .54f, Wet, alpha * .8f);
    }

    /// <summary>将地图朝向的平面偏移和真实向上的画面高度换到本地画布。</summary>
    /// <param name="forward">阵位来向。</param>
    /// <param name="along">沿来向的地面偏移。</param>
    /// <param name="across">横过来向的地面偏移。</param>
    /// <param name="height">地图上方的高度。</param>
    private static Vector2 At(Vector2 forward, float along, float across, float height = 0f) =>
        Middle + new Vector2(forward.x * along - forward.y * across,
            -forward.y * along - forward.x * across - height) * Density;

    /// <summary>清空上一拍画面，把绘制脚点对准当前地图位置。</summary>
    /// <param name="point">泥卷或泥根的地图位置。</param>
    private void Place(Vector2 point)
    {
        canvas.Place(point + Vector2.up * ((Middle.y - Size * .5f) / Density), false);
        canvas.Clear();
    }

    /// <summary>回收本阵位画布。</summary>
    public void Dispose() => canvas.Dispose();
}
