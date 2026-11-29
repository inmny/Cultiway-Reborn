using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用实色画低抛的泥块、确认后压扁的泥面和一截松脱的泥丝。</summary>
internal sealed class MudSnareDrawing : IDisposable
{
    /// <summary>无效收拢和命中泥面各自的最长世界秒数。</summary>
    internal const float MissTime = .17f, ImpactTime = .38f;

    /// <summary>脚下的每格像素数和透明画布尺寸。</summary>
    private const int Density = 12, Size = 40;

    /// <summary>泥缘、泥土本色、翻起的湿面，以及只用在一小块上的反光。</summary>
    private const string Rim = "#322C29", Dark = "#483B32", Mud = "#604C3C",
        Fold = "#78634F", Wet = "#9A846E", Glint = "#B5A38A";

    /// <summary>所有形状相对于这次真实泥块或脚点绘制。</summary>
    private static readonly Vector2 Middle = new(Size * .5f, Size * .5f);

    /// <summary>在完整人物背后绘制，翻泥的一侧由本次施放编号决定。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly float foldSide;

    /// <summary>创建一张随施放回收的人物背后画层。</summary>
    /// <param name="parent">本次地图的画层根。</param>
    /// <param name="seed">由本次施放编号取得的固定种子。</param>
    internal MudSnareDrawing(Transform parent, int seed)
    {
        canvas = new PixelWorldCanvas(parent, "黏泥", RenderSortingLayerNames.EffectsBack_3, 0,
            Size, Size, Density);
        foldSide = PixelMotion.Noise(seed, 0) < .5f ? -1f : 1f;
    }

    /// <summary>收起时挤紧、送出时前尖后厚，落空则从当前位置缩成一小点。</summary>
    /// <param name="point">泥块当前地图位置及高度。</param>
    /// <param name="forward">当前运动方向。</param>
    /// <param name="load">收泥完成比例。</param>
    /// <param name="flight">送出进度，负值表示尚未出手。</param>
    /// <param name="miss">无效收拢的进度，负值表示仍在运动。</param>
    internal void DrawClump(Vector3 point, Vector2 forward, float load, float flight, float miss)
    {
        canvas.Place(new Vector2(point.x, point.y + point.z), false);
        canvas.Clear();
        float curl = SmoothStep(0f, 1f, Max(0f, miss));
        float stretch = flight < 0f ? 0f : Sin(PI * flight);
        float width = Lerp(2.9f, 3.85f, load) + .68f * stretch;
        float thickness = Lerp(2.5f, 3.25f, load) - .5f * stretch;
        width *= Lerp(1f, .22f, curl);
        thickness *= Lerp(1f, .30f, curl);
        float alpha = 1f - InverseLerp(.43f, 1f, miss);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 At(float along, float across) => Middle + axis * (along * width) + side * (across * thickness);

        if (point.z < .9f)
            canvas.Disc(Middle + Vector2.up * (Max(0f, point.z) * Density + 1f),
                width * .8f, thickness * .41f, Rim, alpha * .24f * (1f - point.z / .9f));

        canvas.Poly(Rim, alpha, At(-1f, .13f), At(-.78f, -.63f), At(-.2f, -.94f), At(.51f, -.79f),
            At(1f, -.20f), At(.76f, .52f), At(.23f, .83f), At(-.42f, .96f), At(-.83f, .58f));
        canvas.Poly(Mud, alpha, At(-.79f, .08f), At(-.57f, -.55f), At(-.07f, -.72f), At(.47f, -.56f),
            At(.79f, -.18f), At(.54f, .32f), At(-.18f, .68f), At(-.56f, .52f));
        canvas.Poly(Fold, alpha, At(-.55f, -.31f), At(-.04f, -.70f),
            At(.48f, -.48f), At(.61f, -.17f), At(.19f, -.16f), At(-.17f, .12f));

        float glint = flight < 0f ? Lerp(-.35f, -.10f, load) : Lerp(-.10f, .40f, flight);
        canvas.Bar(At(glint - .21f, -.31f), At(glint + .15f, -.39f + .11f * stretch),
            .54f, Wet, alpha * (1f - curl));
        canvas.Publish();
    }

    /// <summary>从触脚位置压出低矮的泥面，较慢的外侧泥舌随后贴地收窄。</summary>
    /// <param name="point">减速确认时的真实脚点。</param>
    /// <param name="forward">泥块抵达时的方向。</param>
    /// <param name="age">确认后经过的世界秒数。</param>
    /// <param name="threadEnd">实际脚步最后拉到的位置。</param>
    /// <param name="breakAge">泥丝断开后的世界秒数，负值时仍相连。</param>
    internal void DrawImpact(Vector2 point, Vector2 forward, float age, Vector2 threadEnd, float breakAge)
    {
        canvas.Place(point, false);
        canvas.Clear();
        float press = SmoothStep(0f, 1f, age / .068f);
        float spread = SmoothStep(0f, 1f, InverseLerp(.025f, .14f, age));
        float wilt = SmoothStep(0f, 1f, InverseLerp(.14f, ImpactTime, age));
        float opacity = 1f - InverseLerp(.22f, ImpactTime, age);
        float length = Lerp(3.45f, 5.85f, press) * Lerp(1f, .62f, wilt);
        float breadth = Lerp(3.0f, 5.2f, press) * Lerp(1f, .56f, wilt);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 At(float along, float across)
        {
            Vector2 offset = axis * (along * length - .95f * press) + side * (across * breadth);
            return Middle + new Vector2(offset.x, offset.y * .67f);
        }

        DrawThread((threadEnd - point) * Density, breakAge, opacity);
        float toe = Lerp(.72f, 1.26f, spread) * Lerp(1f, .74f, wilt);
        canvas.Poly(Rim, opacity, At(-1f, .10f), At(-.79f, -.54f), At(-.23f, -.85f),
            At(.29f, -.72f), At(.54f, -.39f), At(toe, -.19f * foldSide),
            At(toe - .19f, .21f), At(.50f, .42f), At(.19f, .83f), At(-.44f, .69f), At(-.79f, .50f));
        canvas.Poly(Dark, opacity, At(-.81f, .03f), At(-.51f, -.59f), At(.04f, -.64f),
            At(.43f, -.33f), At(toe - .20f, -.11f * foldSide), At(.52f, .26f),
            At(.08f, .61f), At(-.43f, .51f));
        canvas.Poly(Mud, opacity, At(-.70f, -.07f), At(-.43f, -.55f), At(.09f, -.52f),
            At(.49f, -.20f), At(.44f, .16f), At(.01f, .48f), At(-.27f, .29f), At(-.51f, .34f));
        canvas.Poly(Fold, opacity * (1f - .55f * wilt), At(-.46f, -.22f), At(-.16f, -.40f),
            At(.35f, -.22f), At(.38f, .04f), At(-.12f, .09f), At(-.35f, .20f));

        float slide = Lerp(-.32f, .15f, press) + .07f * foldSide * spread;
        float sheen = 1f - SmoothStep(0f, 1f, InverseLerp(.08f, .23f, age));
        if (sheen > 0f)
        {
            canvas.Bar(At(slide - .25f, -.16f), At(slide + .11f, -.32f + .09f * spread),
                .56f, Wet, opacity * sheen);
            Vector2 bright = At(slide - .09f, -.24f);
            canvas.Box(bright.x, bright.y, 1f, 1f, Glint, opacity * sheen * .8f);
        }
        canvas.Publish();
    }

    /// <summary>只沿真实脚步伸出泥丝；断开后两个线头各缩回一端。</summary>
    /// <param name="offset">最后脚点相对落泥位置的像素偏移，纵向为地图方向。</param>
    /// <param name="breakAge">泥丝断开后的世界秒数。</param>
    /// <param name="opacity">当前泥面可见程度。</param>
    private void DrawThread(Vector2 offset, float breakAge, float opacity)
    {
        float length = offset.magnitude;
        if (length < 2.1f || breakAge >= .11f) return;

        Vector2 axis = new(offset.x / length, -offset.y / length);
        Vector2 side = new Vector2(-axis.y, axis.x);
        Vector2 root = Middle + axis * 1.35f;
        Vector2 end = Middle + axis * length;
        if (breakAge < 0f)
        {
            Vector2 bend = Vector2.Lerp(root, end, .44f) + side * (.8f * foldSide);
            canvas.Poly(Dark, opacity, root - side, root + side, bend + side * .57f,
                end, bend - side * .53f);
            canvas.Bar(root, bend, .52f, Mud, opacity);
            return;
        }

        float retreat = SmoothStep(0f, 1f, breakAge / .11f);
        float alpha = opacity * (1f - retreat);
        Vector2 loose = Vector2.Lerp(root, end, Lerp(.43f, .17f, retreat)) + side * (.6f * foldSide);
        canvas.Poly(Dark, alpha, root - side, root + side, loose);
        Vector2 chip = end - axis * Lerp(.85f, .45f, retreat);
        canvas.Bar(chip, end, .65f, Mud, alpha);
    }

    /// <summary>让共用施放回收这张画布。</summary>
    public void Dispose() => canvas.Dispose();
}
