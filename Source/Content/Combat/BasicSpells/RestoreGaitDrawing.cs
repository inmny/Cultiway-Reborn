using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.RestoreGaitCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让两片带暗折面的暖金短带在原版人物的脚前脚后合上。</summary>
internal sealed partial class RestoreGaitCast
{
    private RestoreGaitDrawing drawing;
    private PixelWorldCanvas back, front;

    private void CreateDrawing() => drawing = Own(new RestoreGaitDrawing(Root));

    private void Draw()
    {
        if (IsGrand)
        {
            DrawGrand();
            return;
        }
        drawing.Draw(heel, scale, facing, time, closing, settledAt < 0f ? -1f : time - settledAt, restored, hastened,
            Vector3.one);
    }
}

internal sealed class RestoreGaitDrawing : IDisposable
{
    /// <summary>近景里接近原版人物的像素密度和画布边长。</summary>
    private const int Density = 16, Size = 40;

    /// <summary>折带的暗边、背面、淡金正面和触脚时的暖白亮边。</summary>
    internal const string Edge = "#7F5A36", Fold = "#B58C52", Gold = "#F1D286", White = "#FFF0CA", Glint = "#FFF9E6";

    /// <summary>脚后沿用人物遮挡，脚前只画低处的近侧折面。</summary>
    private readonly PixelWorldCanvas back, front;
    private float scale, facing, time;

    /// <summary>建立伴随本次施放回收的两个小画层。</summary>
    internal RestoreGaitDrawing(Transform root)
    {
        back = new PixelWorldCanvas(root, "续步 · 跟后", RenderSortingLayerNames.Objects_4, -62, Size, Size, Density);
        front = new PixelWorldCanvas(root, "续步 · 跟前", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    /// <summary>两片折带错时翻入，合上亮一拍，再各自卷细。</summary>
    internal void Draw(Vector3 heel, float scale, float facing, float time, float closing, float age, bool restored,
        bool hastened, Vector3 size)
    {
        this.scale = scale;
        this.facing = facing;
        this.time = time;
        float plane = Sqrt(size.x * size.y);
        Vector2 anchor = new(Round(heel.x * Density) / Density, Round((heel.y + heel.z) * Density) / Density);
        back.SetWorldScale(plane, size.z);
        front.SetWorldScale(plane, size.z);
        back.Place(anchor, false);
        front.Place(anchor, false);
        back.Clear();
        front.Clear();

        float retreat = Clamp01(age / (restored ? FoldTime : EmptyTime));
        float flash = restored ? 1f - InverseLerp(.02f, .085f, age) : 0f;
        DrawFold(back, -1f, SmoothStep(0f, 1f, closing), retreat, flash);
        DrawFold(front, 1f, SmoothStep(0f, 1f, InverseLerp(.16f, 1f, closing)), retreat, flash);
        if (hastened) DrawQuickStep(retreat);

        back.Publish();
        front.Publish();
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }

    /// <summary>两道短折线从触跟处错时掠向脚尖，表示这次真的加上了疾行。</summary>
    /// <param name="retreat">触跟后折带卷细的进度。</param>
    private void DrawQuickStep(float retreat)
    {
        for (int index = 0; index < 2; index++)
        {
            float progress = Clamp01((retreat - index * .25f) / .75f);
            float alpha = Sin(PI * progress);
            if (alpha <= 0f) continue;

            float distance = Lerp(.02f, .74f, progress);
            float level = -.09f - index * .07f;
            Vector2 tip = At(distance, level);
            front.Bar(At(distance - .26f, level + .09f), tip, .9f, White, alpha);
            front.Bar(tip, At(distance - .18f, level - .06f), .72f, Gold, alpha);
        }
    }

    /// <summary>画一片短带的尖端、亮面和下折的暗面，退场时先缩短再转暗。</summary>
    /// <param name="layer">脚前或脚后的画层。</param>
    /// <param name="side">脚跟两侧的方向。</param>
    /// <param name="close">本片翻到脚跟的进度。</param>
    /// <param name="retreat">结算后卷细的进度。</param>
    /// <param name="flash">成功触脚时短促的暖白亮度。</param>
    private void DrawFold(PixelWorldCanvas layer, float side, float close, float retreat, float flash)
    {
        float alpha = SmoothStep(0f, 1f, time / .075f) * (1f - SmoothStep(.0f, 1f, retreat));
        if (alpha <= 0f) return;

        float length = Lerp(.24f, .40f, close) * Lerp(1f, .28f, retreat);
        float gap = Lerp(.26f, .018f, close) + retreat * .14f;
        float level = side > 0f ? -.10f : .050f;
        float lip = Lerp(.22f, .12f, close) * (1f - retreat);
        float depth = Lerp(.095f, .055f, retreat);

        Vector2 tip = At(side * gap, Lerp(level + .035f, 0f, close));
        Vector2 ridge = At(side * (gap + length * .49f), level + lip);
        Vector2 tail = At(side * (gap + length), level + lip * .43f);
        Vector2 fold = At(side * (gap + length * .58f), level - depth);
        Vector2 crease = At(side * (gap + length * .45f), level + lip * .34f);
        layer.Poly(Edge, alpha, tip, ridge, tail, fold);
        layer.Poly(Fold, alpha, tip, crease, tail, Vector2.Lerp(fold, crease, .26f));
        layer.Poly(Gold, alpha, tip, ridge, tail, crease);
        layer.Bar(Vector2.Lerp(tip, ridge, .18f), Vector2.Lerp(ridge, tail, .26f),
            Lerp(.38f, .64f, flash), White, alpha * Lerp(.62f, 1f, flash));
        if (flash > 0f)
            layer.Bar(tip, Vector2.Lerp(tip, ridge, .62f), .81f, Glint, flash * alpha);
    }

    /// <summary>把相对脚跟的位置换成画布像素，方向随原版人物翻面。</summary>
    /// <param name="across">沿脚跟到脚尖的方向移动多少。</param>
    /// <param name="up">在画面里向上移动多少。</param>
    private Vector2 At(float across, float up) =>
        new(Size * .5f + across * scale * facing * Density, Size * .5f - up * scale * Density);
}
