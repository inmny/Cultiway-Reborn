using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画出贴地的暗面、背后薄片和贴着身侧打开的亮缺口。</summary>
internal sealed class ArmorFadeDrawing : IDisposable
{
    /// <summary>每地块的像素数、画布大小和留给上折薄片的空间。</summary>
    private const int Density = 16, Width = 64, Height = 48, FootRow = 32;

    /// <summary>主片末梢相对身体高度的横向、脚前深度和折起高度。</summary>
    private const float ContactSide = .37f, ContactDepth = .10f, ContactRise = .54f;

    /// <summary>暗缘、背面、本色、窄亮面和实效缺口的两级亮色。</summary>
    private const string Edge = "#211731", BackFace = "#3b284d", Face = "#6e4c82",
        Bevel = "#ad85bf", Cut = "#cf9ee4", Glint = "#f6d7ff";

    /// <summary>脚下投影留在地面，只有近侧折片放到人物前面。</summary>
    private readonly PixelWorldCanvas ground, behind, near;

    /// <summary>建立透明的地面、身后和近侧三层画布。</summary>
    /// <param name="parent">本次世界施放的根物件。</param>
    internal ArmorFadeDrawing(Transform parent)
    {
        ground = new PixelWorldCanvas(parent, "蚀甲 · 脚下", RenderSortingLayerNames.Objects_4, -108, Width, Height, Density);
        behind = new PixelWorldCanvas(parent, "蚀甲 · 身后", RenderSortingLayerNames.Objects_4, -62, Width, Height, Density);
        near = new PixelWorldCanvas(parent, "蚀甲 · 身侧", RenderSortingLayerNames.EffectsTop_5, 1, Width, Height, Density);
    }

    internal void SetSize(Vector3 size)
    {
        ground.SetWorldScale(size.x, size.y);
        behind.SetWorldScale(size.x, size.y);
        near.SetWorldScale(size.x, size.y);
    }

    /// <summary>用与作画相同的比例定位主片抬到身侧的触点。</summary>
    /// <param name="side">受术者身侧的左右方向。</param>
    /// <param name="bodyHeight">原版人物的显示高度。</param>
    internal static Vector3 ContactOffset(float side, float bodyHeight) =>
        new Vector3(side * ContactSide, -ContactDepth, ContactRise) * bodyHeight;

    /// <summary>先压出贴地暗片，再翻出背面和近片，确认破甲后才露出两处局部亮口。</summary>
    /// <param name="foot">没有步跳偏移的真实脚点和离地高度。</param>
    /// <param name="bodyOffset">原版人物步跳和抖动的显示偏移。</param>
    /// <param name="bodyHeight">影片尺寸所依据的实际人物高度。</param>
    /// <param name="side">薄影折向人物的哪一侧。</param>
    /// <param name="rise">接触前的折起进度。</param>
    /// <param name="statusAge">从确认破甲起过了多久，负值表示还没有破甲。</param>
    /// <param name="retract">收影进度。</param>
    /// <param name="allowGlint">状态仍有效时才显示成功的亮色。</param>
    internal void Draw(Vector3 foot, Vector2 bodyOffset, float bodyHeight, float side, float rise, float statusAge,
        float retract, bool allowGlint)
    {
        Vector2 frameOffset = Vector2.up * ((FootRow - Height * .5f) / Density);
        Vector2 groundPosition = (Vector2)foot + frameOffset;
        Vector2 bodyPosition = groundPosition + bodyOffset + Vector2.up * foot.z;
        ground.Place(groundPosition, false);
        behind.Place(bodyPosition, false);
        near.Place(bodyPosition, false);
        ground.Clear();
        behind.Clear();
        near.Clear();

        bool applied = statusAge >= 0f;
        float close = SmoothStep(0f, 1f, retract);
        float fold = SmoothStep(0f, 1f, rise) * (1f - close);
        float settle = InverseLerp(.16f, .38f, statusAge);
        float heelGap = applied ? SmoothStep(0f, 1f, InverseLerp(0f, .065f, statusAge)) : 0f;
        float flankGap = SmoothStep(0f, 1f, InverseLerp(.035f, .14f, statusAge));
        float opacity = (1f - close) * Lerp(.96f, .42f, settle);
        float height = bodyHeight * Density;
        float spread = Lerp(1f, .38f, close);
        float lift = fold * Lerp(1f, .50f, settle);
        heelGap *= spread * Lerp(1f, .45f, settle);
        flankGap *= spread * Lerp(1f, .52f, settle);

        Vector2 At(float x, float y) => new(Width * .5f + side * x * height, FootRow + y * height);

        ground.Poly(Edge, opacity * .82f, At(-.39f * spread, .025f), At(-.19f * spread, -.105f),
            At(.19f * spread, -.11f), At(.63f * spread, .035f), At(.38f * spread, .17f),
            At(.08f * spread, .195f), At(-.28f * spread, .105f));
        ground.Poly(BackFace, opacity, At(-.28f * spread, .012f), At(.11f * spread, -.067f),
            At(.47f * spread, .024f), At(.21f * spread, .089f), At(-.08f * spread, .056f));

        if (lift > 0f)
        {
            Vector2 farRoot = At(-.05f, -.023f);
            Vector2 farFold = At(-.24f * spread, -.065f - lift * .16f);
            Vector2 farLip = At((-.46f + fold * .07f) * spread, -.04f - lift * .37f);
            DrawPlate(behind, farRoot, farFold, farLip, Max(.85f, height * .085f), opacity * .86f, false);

            Vector2 heel = At((.035f + heelGap * .064f) * spread, .12f);
            Vector2 knee = At((.25f + heelGap * .06f) * spread, .13f - lift * .36f);
            Vector2 split = knee + new Vector2(side * .105f, -.052f) * (height * flankGap);
            Vector2 lip = At((ContactSide + flankGap * .19f) * spread, ContactDepth - ContactRise * lift);
            float width = Max(.95f, height * Lerp(.10f, .071f, settle)) * spread;
            DrawPlate(near, heel, Vector2.Lerp(heel, knee, .56f) + new Vector2(side * width * .46f, 0f),
                knee, width, opacity, true);
            DrawPlate(near, split, Vector2.Lerp(split, lip, .56f) + new Vector2(-side * width * .32f, 0f),
                lip, width * Lerp(.95f, .66f, flankGap), opacity, false);

            if (applied && allowGlint)
            {
                float footFlash = 1f - InverseLerp(.04f, .15f, statusAge);
                float sideFlash = InverseLerp(.025f, .07f, statusAge) * (1f - InverseLerp(.12f, .24f, statusAge));
                DrawCut(At(.018f * spread, .09f), heel, side, width, footFlash);
                DrawCut(knee, split, side, width, sideFlash);
            }
        }

        ground.Publish();
        behind.Publish();
        near.Publish();
    }

    /// <summary>用一厚一薄的折边围住实色内面，亮面只留在翻向光的一边。</summary>
    /// <param name="layer">薄片所在的画层。</param>
    /// <param name="root">薄片根部。</param>
    /// <param name="fold">宽处的折线位置。</param>
    /// <param name="lip">缺角的外缘。</param>
    /// <param name="width">片宽，单位为像素。</param>
    /// <param name="opacity">当前可见程度。</param>
    /// <param name="lightFace">是否画较宽的朝光面。</param>
    private static void DrawPlate(PixelWorldCanvas layer, Vector2 root, Vector2 fold, Vector2 lip,
        float width, float opacity, bool lightFace)
    {
        Vector2 axis = (lip - root).normalized;
        Vector2 cross = new Vector2(-axis.y, axis.x) * width;
        Vector2 shoulder = fold + cross;
        Vector2 underside = fold - cross * .77f + axis * .63f;
        Vector2 notch = lip - axis * (width * .62f) + cross * .18f;
        Vector2 corner = lip + cross * .63f - axis * .65f;
        Vector2 heel = root + cross * .70f;
        Vector2 ridge = fold + cross * .17f;
        layer.Poly(Edge, opacity, root - cross * .31f, underside, lip, notch, corner, shoulder, heel);
        layer.Poly(BackFace, opacity, Vector2.Lerp(root, underside, .16f), ridge, notch, underside);
        layer.Poly(Face, opacity, heel, Vector2.Lerp(heel, shoulder, .87f), corner, notch, ridge);
        layer.Poly(Bevel, opacity * (lightFace ? .79f : .47f),
            Vector2.Lerp(heel, shoulder, .44f), Vector2.Lerp(shoulder, corner, .24f),
            Vector2.Lerp(corner, notch, .24f), ridge);
    }

    /// <summary>用短而不等宽的亮面从新露出的缺口向外走一拍。</summary>
    /// <param name="start">缺口内缘。</param>
    /// <param name="end">已经折开的外缘。</param>
    /// <param name="side">亮缘朝向。</param>
    /// <param name="width">旁边薄片的实际片宽。</param>
    /// <param name="strength">当前亮度。</param>
    private void DrawCut(Vector2 start, Vector2 end, float side, float width, float strength)
    {
        if (strength <= 0f) return;
        Vector2 curl = new(side * width * .74f, -width * .48f);
        Vector2 inner = Vector2.Lerp(start, end, .52f);
        near.Poly(Cut, strength, start + new Vector2(0f, .65f), inner - curl * .52f,
            end + curl * .68f, end + Vector2.up * .70f, inner + curl * .24f);
        near.Bar(start, inner + curl * .46f, .58f, Glint, strength);
    }

    /// <summary>归还本次画面使用的三张小画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        behind.Dispose();
        near.Dispose();
    }
}
