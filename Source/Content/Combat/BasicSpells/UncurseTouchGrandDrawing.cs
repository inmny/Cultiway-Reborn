using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class UncurseTouchCast
{
    /// <summary>两扇折屏依次掀开后回落所用的时长。</summary>
    private const float GrandPeelTime = .76f;
    /// <summary>远景用的像素密度及覆盖宽度。</summary>
    private const int GrandDensity = 9, GrandExtent = 300;
    /// <summary>折屏的地图路线与离地部分分别绘制。</summary>
    private PixelWorldCanvas grandGround, grandVolume;
    /// <summary>本阵位起势时实际施术者脚点。</summary>
    private Vector2 grandSource;

    /// <summary>保留贴地底纹和离地折屏的独立图层。</summary>
    private void CreateGrandDrawing()
    {
        grandSource = SpatialActorPose.Foot(Source);
        grandGround = Own(new PixelWorldCanvas(Root, "散咒 · 折屏底纹", RenderSortingLayerNames.Objects_4,
            -90, GrandExtent, GrandExtent, GrandDensity));
        grandVolume = Own(new PixelWorldCanvas(Root, "散咒 · 合胸折屏", RenderSortingLayerNames.EffectsTop_5,
            0, GrandExtent, GrandExtent, GrandDensity));
    }

    /// <summary>暖边从施术者脚下送向胸口。折屏成功合拢才逐翼掀起，失效时卷回低处。</summary>
    private void DrawGrandFold()
    {
        Vector2 foot = new(chest.x, chest.y);
        Vector2 path = GrandPixelOffset(foot - grandSource);
        Vector2 forward = path.normalized;
        if (forward == Vector2.zero) forward = Vector2.left * facing;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 middle = Vector2.one * (GrandExtent * .5f);
        Vector2 start = middle - path * GrandDensity;
        Vector2 lift = Vector2.down; // 画布的纵坐标向下，负值才在地图画面上抬高。
        Vector2 touch = middle + lift * (chest.z * GrandDensity);
        float grown = Min(12f, appearance.At(Min(time, ContactTime), appearance.Seconds)) * GrandDensity;
        float age = time - resolvedAt;
        float recoil = resolvedAt >= 0f && !cleared ? Clamp01(age / EmptyTime) : 0f;
        float travel = resolvedAt >= 0f && cleared ? 1f : closing;
        Vector2 hinge = Vector2.Lerp(start, middle, travel);
        grandGround.Place(foot, false);
        grandVolume.Place(foot, false);
        grandGround.Clear();
        grandVolume.Clear();
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float peel = cleared ? InverseLerp(wing < 0 ? 0f : .13f, GrandPeelTime, age) : 0f;
            float ink = (1f - recoil) * (1f - peel * peel) * Lerp(.55f, 1f, travel);
            float breadth = grown * Lerp(.32f, .48f, travel) * (1f - .34f * recoil);
            float height = grown * (.24f + .52f * travel) * (1f - .82f * recoil);
            Vector2 spread = side * (wing * breadth);
            Vector2 groundRoot = hinge - forward * (breadth * .46f) + spread * .31f;
            Vector2 groundEnd = hinge + forward * (breadth * (.18f + peel * .32f)) + spread * (1f + peel * .25f);
            grandGround.Poly(Ink, .58f * ink, start, groundRoot, groundEnd, hinge);
            Vector2 trace = Vector2.Lerp(groundRoot, groundEnd, .48f);
            Vector2 bend = Vector2.Lerp(start, trace, .40f) + spread * .10f;
            grandGround.Bar(start, bend, 3.4f, Back, .92f * ink);
            grandGround.Bar(bend, trace, 3.4f, Back, .92f * ink);
            grandGround.Bar(start, bend, 1.8f, Rim, .95f * ink);
            grandGround.Bar(bend, trace, 1.8f, Amber, .95f * ink);
            grandGround.Bar(groundRoot, groundEnd, 2.3f, Amber, .83f * ink);

            // 折棱与外角从各自地面投影抬起；成功以后内尖先离胸，外角再下折。
            float collapse = SmoothStep(0f, 1f, InverseLerp(.37f, 1f, peel));
            Vector2 root = hinge + (touch - middle) * travel + spread * (.04f + .36f * peel) +
                lift * (height * peel * .18f * (1f - collapse));
            Vector2 ridge = Vector2.Lerp(groundRoot, groundEnd, .39f) +
                lift * (height * (1f + .15f * peel - .86f * collapse));
            Vector2 tip = groundEnd + lift * (height * (.61f - .55f * collapse));
            Vector2 hem = Vector2.Lerp(groundRoot, groundEnd, .73f) + lift * (height * (.21f - .17f * collapse));
            grandVolume.Poly(Ink, ink, root, ridge, tip, hem, groundRoot);
            Vector2 spine = Vector2.Lerp(root, tip, .48f);
            grandVolume.Poly(Fold, ink * .96f, root, ridge, tip, spine);
            grandVolume.Poly(Back, ink * .96f, root, spine, tip, hem, groundRoot);
            grandVolume.Poly(Amber, ink, spine, tip, hem, groundRoot);
            grandVolume.Bar(root, ridge, Lerp(1f, 3.4f, travel), Rim, ink);
            grandVolume.Bar(ridge, tip, 2.3f, White, ink * .91f);
            for (int pleat = 1; pleat <= 3; pleat++)
            {
                float row = pleat * .2f;
                Vector2 fore = Vector2.Lerp(root, ridge, row);
                Vector2 aft = Vector2.Lerp(hem, tip, row);
                Vector2 seam = Vector2.Lerp(fore, aft, .57f) + lift * (height * (.08f - .07f * collapse));
                grandVolume.Bar(fore, seam, 1.8f, Ink, ink * .76f);
                grandVolume.Bar(seam, aft, 1.6f, Rim, ink * .80f);
            }
        }
        grandGround.Publish();
        grandVolume.Publish();
    }

    /// <summary>地图的北向在像素画布上向上，因此翻转纵向偏移。</summary>
    /// <param name="world">地图坐标中的相对位置。</param>
    private static Vector2 GrandPixelOffset(Vector2 world) => new(world.x, -world.y);
}
