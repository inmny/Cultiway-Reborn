using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两翼共用一根亮肩，飞行时先后翻面，触身后贴着实际触点合起。</summary>
internal sealed partial class GleamMendDrawing : IDisposable
{
    /// <summary>小块动态画布的像素密度和边长。</summary>
    private const int Density = 16, Size = 40;

    /// <summary>暖暗边、折起的暗面、淡金实面和局部亮肩。</summary>
    private const string Rim = "#583B31", Shade = "#A36542", Honey = "#DDA463",
        WingLight = "#F9D894", Shoulder = "#FFF4D0";

    /// <summary>萤身和几粒余光共用的画层。</summary>
    private readonly PixelWorldCanvas wings;

    /// <summary>双翼和可选巨相使用的共同父画层。</summary>
    private readonly Transform root;

    /// <summary>巨相翼影开始处，取该份萤身的真实出手点。</summary>
    internal Vector3 Launch { get; set; }

    /// <summary>实际位置在本帧画布的投影中心和沿飞行方向的像素坐标轴。</summary>
    private Vector2 canvasCentre, axis, sideAxis;

    /// <summary>使用原版效果层，保留原版人物的完整贴图。</summary>
    /// <param name="root">由旧术或四代画笔管理的父画层。</param>
    internal GleamMendDrawing(Transform root)
    {
        this.root = root;
        wings = new PixelWorldCanvas(root, "萤合双翼", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>起手时亮肩连上两翼，飞行时露出不同侧面，最后按实际结果收掉。</summary>
    /// <param name="gleam">实际萤身位置。</param>
    /// <param name="forward">沿实际轨迹的三维朝向。</param>
    /// <param name="clock">翻翼取样的时间，退场时定在停下的一拍。</param>
    /// <param name="gather">合翼准备的完成比例。</param>
    /// <param name="flight">实际飞行进度，离手前为负数。</param>
    /// <param name="scale">当前画面大小倍率。</param>
    /// <param name="age">已进入收尾的秒数，仍活动时为负数。</param>
    /// <param name="healed">是否已经确认实际增加生命。</param>
    /// <param name="touch">确认后的接触位置及高度。</param>
    internal void Draw(Vector3 gleam, Vector3 forward, float clock, float gather, float flight, float scale,
        float age = -1f, bool healed = false, Vector3 touch = default)
    {
        Vector2 centre = Project(age < 0f ? gleam : touch);
        canvasCentre = new Vector2(Round(centre.x * Density), Round(centre.y * Density)) / Density;
        wings.Place(canvasCentre, false);
        wings.Clear();
        Vector2 heading = new(forward.x, -forward.y - forward.z);
        if (heading.sqrMagnitude > .0001f) axis = heading.normalized;
        sideAxis = new Vector2(-axis.y, axis.x);

        float turn = clock * 28f;
        float wingScale = Min(1f, scale);
        float far = (.34f + .53f * (.5f + .5f * Sin(turn + .62f))) * wingScale;
        float near = (.52f + .56f * (.5f + .5f * Cos(turn))) * wingScale;
        if (age < 0f)
        {
            float opening = SmoothStep(.27f, 1f, gather);
            float tuck = Lerp(1f, .68f, InverseLerp(.68f, 1f, flight));
            DrawWings(Pixel(gleam), far * opening * tuck, near * opening * tuck, opening * wingScale, opening);
        }
        else
        {
            float fold = SmoothStep(0f, 1f, age / (healed ? .10f : .13f));
            Vector3 centreAt = healed ? Vector3.Lerp(gleam, touch, fold) : gleam;
            if (fold < 1f)
                DrawWings(Pixel(centreAt), far * (1f - fold), near * (1f - fold * .91f),
                    (1f - fold * .57f) * wingScale, 1f - fold);
            if (healed) DrawGrains(touch, age);
        }
        wings.Publish();
        DrawGrandWings(gleam, forward, clock, gather, flight, scale, age, healed, touch);
    }

    /// <summary>先画背翼和近翼，再以短短的实色亮肩将两片接起来。</summary>
    /// <param name="centre">萤身目前的像素位置。</param>
    /// <param name="far">背翼当前展开的幅度。</param>
    /// <param name="near">近翼当前展开的幅度。</param>
    /// <param name="span">两翼共同的长度。</param>
    /// <param name="opacity">主形当前的显色。</param>
    private void DrawWings(Vector2 centre, float far, float near, float span, float opacity)
    {
        Vector2 joint = centre + axis * (.65f * span);
        DrawWing(joint, -.92f * far, span * .85f, opacity, far);
        DrawWing(joint, near, span, opacity, near);
        wings.Bar(joint - axis * (1.65f * span), joint + axis * (.95f * span), .80f, Rim, opacity);
        wings.Bar(joint - axis * (1.10f * span), joint + axis * (.85f * span), .51f, Shoulder, opacity);
    }

    /// <summary>用折面改变剪影，暗侧留在尖端，近白色只在靠肩的短边露出。</summary>
    /// <param name="joint">两翼的共同亮肩。</param>
    /// <param name="opening">一侧向外翻开的程度，负值表示背翼。</param>
    /// <param name="span">从亮肩向后伸展的长度比例。</param>
    /// <param name="opacity">整片的显色。</param>
    /// <param name="light">正面转向光线的程度。</param>
    private void DrawWing(Vector2 joint, float opening, float span, float opacity, float light)
    {
        Vector2 At(float along, float across) => joint + axis * (along * span) + sideAxis * (across * opening);

        wings.Poly(Rim, opacity, At(.6f, -.45f), At(.2f, 2f), At(-1.35f, 4.2f),
            At(-3.55f, 4.85f), At(-5.6f, 3.12f), At(-4.62f, 1.86f), At(-2.5f, .30f));
        wings.Poly(Shade, opacity, At(-.1f, .1f), At(-.6f, 2.65f), At(-2.4f, 4.15f),
            At(-3.52f, 4.05f), At(-5.05f, 3f), At(-3.65f, 1.78f));
        wings.Poly(light > .62f ? WingLight : Honey, opacity, At(.18f, .12f), At(-.2f, 2.02f),
            At(-1.55f, 3.65f), At(-3.9f, 3.42f), At(-2.85f, 1.22f));
        wings.Poly(Shoulder, opacity, At(.05f, .13f), At(-.32f, 1.94f), At(-1.45f, 2.74f),
            At(-2.17f, 2.18f), At(-1.12f, .46f));
    }

    /// <summary>只在实际加血后从同一触点错时脱落几粒光，先合翼再散尽。</summary>
    /// <param name="touch">实际恢复发生处。</param>
    /// <param name="age">从确认触身起经过的世界秒数。</param>
    private void DrawGrains(Vector3 touch, float age)
    {
        Vector2 contact = Pixel(touch);
        for (int index = 0; index < 5; index++)
        {
            float delay = index * .016f;
            float progress = (age - delay) / (.20f - index * .009f);
            if (progress < 0f || progress >= 1f) continue;
            float ease = 1f - (1f - progress) * (1f - progress);
            float side = (index % 2 == 0 ? -1f : 1f) * (1.2f + index * .69f);
            Vector2 dot = contact - axis * (ease * (1.1f + index * .87f)) +
                sideAxis * (side * ease) + Vector2.up * (ease * .85f);
            float size = index < 2 && progress < .43f ? 2f : 1f;
            wings.Box(Round(dot.x - size * .5f), Round(dot.y - size * .5f), size, size,
                progress < .25f ? Shoulder : Honey, 1f - SmoothStep(0f, 1f, InverseLerp(.34f, 1f, progress)));
        }
    }

    /// <summary>按原版投影把离地高度加到画面纵坐标。</summary>
    /// <param name="point">含离地高度的地图位置。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>把真实世界位置换成本帧画布像素。</summary>
    /// <param name="point">当前萤身或实际触点。</param>
    private Vector2 Pixel(Vector3 point)
    {
        Vector2 offset = (Project(point) - canvasCentre) * Density;
        return new Vector2(Size * .5f + offset.x, Size * .5f - offset.y);
    }

    /// <summary>回收本份萤身及巨相画稿。</summary>
    public void Dispose()
    {
        wings.Dispose();
        DisposeGrandDrawing();
    }
}
