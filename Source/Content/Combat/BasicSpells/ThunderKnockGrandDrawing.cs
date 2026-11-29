using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相把叩雷的压面折成几片有厚度的铜雷，两翼由同一条贴地前唇托起。</summary>
internal sealed class ThunderKnockGrandDrawing(Transform root, Vector2 forward, Func<Vector2, bool> openGround,
    SpellAppearance appearance) : IDisposable
{
    /// <summary>停下后，铜雷从高处依次折回脚下。</summary>
    internal const float Fade = .78f;

    /// <summary>画布保留足够的头顶空间，并维持原版像素的粗细。</summary>
    private const int Size = 128, Density = 5;

    /// <summary>底纹随脚底的地块裁切，抬起的铜面另占一层。</summary>
    private readonly PixelWorldCanvas ground = new(root, "叩雷 · 铜闩底纹", RenderSortingLayerNames.Objects_4, -109,
        Size, Size, Density);
    private readonly PixelWorldCanvas crown = new(root, "叩雷 · 铜闩折屏", RenderSortingLayerNames.Objects_4, -107,
        Size, Size, Density);

    /// <summary>朝向的横轴和本帧的画布投影中心。</summary>
    private readonly Vector2 side = new(-forward.y, forward.x);
    private Vector2 centre;

    /// <summary>根据实际的脚点与止点画出低前唇和向上张开的厚面。</summary>
    /// <param name="foot">离手时的实际脚点。</param>
    /// <param name="tip">当前雷面或已确认的实际止点。</param>
    /// <param name="halfWidth">贴地边界的半宽。</param>
    /// <param name="age">巨相从脚前开始折叠以来的秒数。</param>
    /// <param name="fade">止步后的回折进度。</param>
    internal void Draw(Vector2 foot, Vector2 tip, float halfWidth, float age, float fade)
    {
        centre = Vector2.Lerp(foot, tip, .5f) + Vector2.up * 3.3f;
        ground.Place(centre, false);
        crown.Place(centre, false);
        ground.Clear();
        crown.Clear();

        float length = Mathf.Max(0f, Vector2.Dot(tip - foot, forward));
        float fold = Mathf.SmoothStep(0f, 1f, fade);
        float scale = appearance.At(age, appearance.Seconds);
        float lift = Mathf.Min(8.2f, 1.17f * scale) * (1f - fold);
        // 出手前先展开脚边两片铜楔，离手后才铺开完整的铜肩。
        float opening = .17f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / .07f));
        float thrust = Mathf.Max(opening, Mathf.Clamp01(length / 1.55f));
        float breadth = Mathf.Min(4.6f, .69f * scale) * thrust * (1f - .90f * fold);
        float alpha = 1f - Mathf.SmoothStep(0f, 1f, fade * fade);
        float reach = length * (1f - .66f * fold);
        Vector2 lip = foot + forward * reach;
        DrawFootprint(foot, lip, halfWidth, breadth, alpha);
        for (int panel = 2; panel >= 0; panel--)
        {
            float delay = .037f * panel;
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - delay) / .12f));
            float panelFold = Mathf.Clamp01(fade * (1f + .24f * panel));
            Vector2 hinge = lip - forward * (.2f + reach * .26f * panel);
            if (open > 0f && openGround(hinge))
                DrawPanel(hinge, halfWidth * (1f - .17f * panel), lift * open * (1f - .19f * panel),
                    breadth * open * (1f - panelFold), alpha * (1f - .14f * panel));
        }
        ground.CutTiles(centre, openGround);
        ground.Publish();
        crown.Publish();
    }

    /// <summary>铺开铜肩投下的扁阔地影，用折纹指向贴地雷唇。</summary>
    /// <param name="foot">雷面原先的脚点。</param>
    /// <param name="lip">当前压面的推进位置。</param>
    /// <param name="width">实际贴地雷唇的半宽。</param>
    /// <param name="breadth">升起的铜肩投下的地影宽度。</param>
    /// <param name="alpha">收势中尚可见的程度。</param>
    private void DrawFootprint(Vector2 foot, Vector2 lip, float width, float breadth, float alpha)
    {
        Vector2 heel = foot - forward * (.18f + breadth * .32f);
        Vector2 left = At(lip, -width), right = At(lip, width);
        Vector2 backLeft = At(foot, -breadth), backRight = At(foot, breadth);
        ground.Poly("#2e2941", .80f * alpha, left, backLeft, At(heel, -breadth * .57f),
            At(heel, breadth * .51f), backRight, right);
        ground.Poly("#95604a", .72f * alpha, left, backLeft, At(heel, -breadth * .34f), At(foot, 0f));
        ground.Poly("#c68954", .76f * alpha, right, backRight, At(heel, breadth * .34f), At(foot, 0f));
        ground.Poly("#ffdda0", alpha, left, At(lip + forward * .12f, -width * .48f),
            At(lip + forward * .13f, width * .58f), right, At(lip - forward * .18f, 0f));
    }

    /// <summary>折面有低压唇、前肩、后背和横贯的金边，向下回扣时先合两翼。</summary>
    /// <param name="hinge">这一片扎进地面的铰边。</param>
    /// <param name="width">贴地铰边的半宽。</param>
    /// <param name="lift">肩峰的高度。</param>
    /// <param name="flare">肩峰翻开时的横向宽度。</param>
    /// <param name="alpha">收势时面片的可见程度。</param>
    private void DrawPanel(Vector2 hinge, float width, float lift, float flare, float alpha)
    {
        Vector2 tail = hinge - forward * (.26f + flare * .66f);
        Vector2 back = tail - forward * (.12f + flare * .45f);
        Vector2 left = At(hinge, -width), right = At(hinge, width);
        Vector2 leftCrest = At(tail, -flare, lift * .75f);
        Vector2 rightCrest = At(tail, flare * .85f, lift * .89f);
        Vector2 crest = At(back, -flare * .15f, lift);
        Vector2 leftNotch = At(back, -flare * .58f, lift * .60f);
        Vector2 rightNotch = At(back, flare * .50f, lift * .69f);
        Vector2 keel = At(hinge - forward * (flare * .55f), 0f, lift * .18f);
        crown.Poly("#392a40", alpha, left, leftCrest, leftNotch, crest, rightNotch, rightCrest, right, keel);
        crown.Poly("#995846", alpha, left, leftCrest, leftNotch, crest, keel);
        crown.Poly("#cd814d", alpha, keel, crest, rightNotch, rightCrest, right);
        crown.Poly("#e2a66a", alpha, leftCrest, leftNotch, crest,
            At(tail, -flare * .22f, lift * .78f), At(tail, -flare * .64f, lift * .60f));
        crown.Poly("#ffd798", alpha, crest, rightNotch, rightCrest, At(tail, flare * .51f, lift * .71f),
            At(tail, flare * .14f, lift * .71f));
        crown.Poly("#ffd99c", alpha, left, At(hinge, -width * .48f, lift * .14f), keel,
            At(hinge, width * .42f, lift * .10f), right, At(hinge + forward * .10f, 0f));
    }

    /// <summary>将地面坐标与真实来向、显示高度投到俯视像素画布。</summary>
    /// <param name="point">所在的地面位置。</param>
    /// <param name="across">沿横向的偏移。</param>
    /// <param name="height">离地显示高度。</param>
    private Vector2 At(Vector2 point, float across, float height = 0f)
    {
        Vector2 local = point + side * across - centre;
        return new Vector2(Size * .5f + local.x * Density, Size * .5f - (local.y + height) * Density);
    }

    /// <summary>随着雷面收尽一起回收地纹与立面。</summary>
    public void Dispose()
    {
        crown.Dispose();
        ground.Dispose();
    }
}
