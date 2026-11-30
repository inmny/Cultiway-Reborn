using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把伏影走过的地皮折成一串高暗叶，余形收回脚点后消失。</summary>
internal sealed class GroundShadeGrandDrawing(Transform root, Vector2 forward,
    Func<Vector2, bool> openGround, SpellAppearance appearance) : IDisposable
{
    /// <summary>规则结算结束后留给折叶从前向后退尽的时间。</summary>
    internal const float Fade = 1.38f;

    /// <summary>暗叶立稳后再从外向内折回，让相邻两翼能在同一画面完整出现。</summary>
    private const float Hold = .46f;

    /// <summary>远景保留折边上的厚像素，以及投到画布高处的完整叶尖。</summary>
    private const int Size = 196, Density = 7;

    /// <summary>离开受击中线后，两翼的装饰暗面最多各铺开的格数。</summary>
    private const float MaxWing = 5.65f;

    /// <summary>地皮与竖直暗面独立提交，只有贴地的一层随可通行地块裁剪。</summary>
    private readonly PixelWorldCanvas floor = new(root, "伏影 · 重幕暗根", RenderSortingLayerNames.Objects_4, -109,
        Size, Size, Density);
    private readonly PixelWorldCanvas upright = new(root, "伏影 · 重幕折脊", RenderSortingLayerNames.Objects_4, -107,
        Size, Size, Density);

    /// <summary>向两旁展叶所用的横向，以及每帧画布的落点。</summary>
    private readonly Vector2 side = new(-forward.y, forward.x);
    private Vector2 centre;

    /// <summary>沿实际滑行段铺地纹，随后根据每片暗叶的出土时间画出折脊。</summary>
    /// <param name="ending">实际经过的动作或止步原因。</param>
    /// <param name="origin">伏影离手脚点。</param>
    /// <param name="face">当前或止步时前缘。</param>
    /// <param name="width">当前或止步时真实前缘半宽。</param>
    /// <param name="age">走到当前前缘时的离手时长。</param>
    /// <param name="endAge">实际止步后经过的时间。</param>
    internal void Draw(GroundShadeDrawing.Ending ending, Vector2 origin, Vector2 face, float width,
        float age, float endAge, float flightHeight = 0f)
    {
        floor.Clear();
        upright.Clear();
        float length = Vector2.Dot(face - origin, forward);
        float settled = ending == GroundShadeDrawing.Ending.Gliding ? 0f : endAge;
        float folding = Mathf.InverseLerp(Hold, Fade, settled);
        centre = Vector2.Lerp(origin, face, .5f) + Vector2.up * 3.1f;
        floor.Place(centre, false);
        upright.Place(centre + Vector2.up * flightHeight, false);
        if (ending == GroundShadeDrawing.Ending.Gliding && age < 0f && openGround(origin))
        {
            float rising = Mathf.InverseLerp(-GroundShadeCast.ReleaseAt, 0f, age);
            DrawRib(origin, .44f * rising, .38f * rising, 1.5f * rising, rising);
        }
        if (age > 0f && length > .08f)
        {
            float grown = appearance.At(age + settled * .6f, appearance.Seconds);
            float reach = length * (1f - .92f * folding);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, 1f, folding));
            Vector2 tip = origin + forward * reach;
            float spread = Mathf.Lerp(width, MaxWing, Mathf.Clamp01((grown - 1f) / 7f)) *
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, 3.75f, reach));
            float phase = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .43f, age + settled));
            float lift = Mathf.Min(7.8f, grown * 1.03f) * phase * (1f - .86f * folding);
            Vector2 hinge = Vector2.Lerp(origin, tip, .60f);
            DrawWing(origin, hinge, tip, spread, lift, alpha);
            DrawWing(origin, hinge, tip, -spread, lift * .70f, alpha);
            floor.Poly("#ae8ab6", alpha * .85f, At(origin, 0f, 0f), At(tip, -width * .24f, 0f),
                At(tip, width * .24f, 0f));
            floor.CutTiles(centre, openGround);
        }
        floor.Publish();
        upright.Publish();
    }

    /// <summary>从中线向一侧铺三片错开的暗面，外片从自己的地根翻起，堵住的片收在同一地块前。</summary>
    /// <param name="origin">伏影的实际出手脚点。</param>
    /// <param name="hinge">靠里的地面折点。</param>
    /// <param name="tip">本拍前缘或真实止点。</param>
    /// <param name="spread">从中线向一个侧面的铺展距离。</param>
    /// <param name="lift">内侧暗幕抬升时的最高点。</param>
    /// <param name="alpha">暗面收势的透明程度。</param>
    private void DrawWing(Vector2 origin, Vector2 hinge, Vector2 tip, float spread, float lift, float alpha)
    {
        float inner = OpenWidth(hinge, spread * .48f);
        float edge = OpenWidth(tip, spread);
        floor.Poly("#2e203d", alpha * .80f, At(origin, 0f, 0f), At(hinge, inner, 0f),
            At(tip, edge, 0f), At(tip, 0f, 0f));
        floor.Poly("#8a6c97", alpha * .82f, At(origin, 0f, 0f), At(hinge, inner * .80f, 0f),
            At(tip, edge, 0f), At(hinge, inner, 0f));
        for (int panel = 0; panel < 3; panel++)
        {
            float from = panel / 3f, to = (panel + 1) / 3f;
            float baseInner = inner * from, baseOuter = edge * to;
            float height = lift * (1f - .20f * panel);
            if (height <= .12f || Mathf.Abs(baseOuter - baseInner) <= .12f) continue;

            Vector2 foot = At(hinge, baseInner, 0f);
            Vector2 toe = At(tip, baseOuter, 0f);
            Vector2 shoulder = At(tip, baseOuter * .94f, height * .46f);
            Vector2 crest = At(Vector2.Lerp(hinge, tip, .43f), Mathf.Lerp(baseInner, baseOuter, .68f), height);
            Vector2 fold = At(Vector2.Lerp(hinge, tip, .70f), Mathf.Lerp(baseInner, baseOuter, .53f), height * .44f);
            upright.Poly("#281c36", alpha, foot, toe, shoulder, crest);
            upright.Poly("#634d76", alpha, foot, fold, shoulder, crest);
            upright.Poly("#b38ebe", alpha * .92f, fold, crest, shoulder,
                At(Vector2.Lerp(hinge, tip, .68f), Mathf.Lerp(baseInner, baseOuter, .72f), height * .72f));
        }
    }

    /// <summary>从中线向侧面找连续的可通行地面，遇挡格就结束本侧装饰。</summary>
    /// <param name="root">沿真实滑行方向取的地面点。</param>
    /// <param name="wanted">要查的横向距离，正负分别为左右两侧。</param>
    private float OpenWidth(Vector2 root, float wanted)
    {
        float direction = Mathf.Sign(wanted);
        float length = Mathf.Abs(wanted);
        float open = 0f;
        for (float distance = .24f; distance < length; distance += .24f)
        {
            if (!openGround(root + side * (direction * distance))) return direction * open;
            open = distance;
        }
        return openGround(root + side * wanted) ? wanted : direction * open;
    }

    /// <summary>同一片暗叶有实色背面、折脊和反光边，新叶贴地出土，老叶举得更高。</summary>
    /// <param name="foot">暗叶根部的真实地面位置。</param>
    /// <param name="strip">这一片沿行进方向占据的长度。</param>
    /// <param name="tilt">向交替两侧翻起的宽度。</param>
    /// <param name="lift">该片的可见高度。</param>
    /// <param name="alpha">收势中剩余的可见程度。</param>
    private void DrawRib(Vector2 foot, float strip, float tilt, float lift, float alpha)
    {
        Vector2 near = At(foot, 0f, 0f);
        Vector2 heel = At(foot + forward * strip, tilt * .82f, 0f);
        float overhang = tilt * lift * .27f;
        Vector2 shoulder = At(foot + forward * (strip * .91f), tilt + overhang, lift * .56f);
        Vector2 crest = At(foot + forward * (strip * .32f), tilt * .62f + overhang, lift);
        Vector2 back = At(foot, -tilt * .40f, lift * .40f);
        Vector2 ridge = At(foot + forward * (strip * .59f), tilt * .49f + overhang * .35f, lift * .57f);
        upright.Poly("#20172d", alpha, near, heel, shoulder, crest, back);
        upright.Poly("#564168", alpha, back, near, ridge, crest);
        upright.Poly("#8e71a2", alpha, ridge, shoulder, crest,
            At(foot + forward * (strip * .39f), tilt * .57f + overhang * .53f, lift * .79f));
        upright.Poly("#d2b3d9", alpha * .93f, ridge, crest,
            At(foot + forward * (strip * .42f), tilt * .68f + overhang * .87f, lift * .92f));
    }

    /// <summary>把地面位置、横偏与离地高度送入像素画布。</summary>
    /// <param name="point">真实地面坐标。</param>
    /// <param name="across">向行进方向的两旁偏移。</param>
    /// <param name="height">离地的可见高度。</param>
    private Vector2 At(Vector2 point, float across, float height)
    {
        Vector2 local = point + side * across - centre;
        return new Vector2(Size * .5f + local.x * Density, Size * .5f - (local.y + height) * Density);
    }

    /// <summary>随本次暗片收势一同回收两层画布。</summary>
    public void Dispose()
    {
        floor.Dispose();
        upright.Dispose();
    }
}
