using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两条扭起的实色风翎从滑动前方贴低合拢，折边沿来路退暗。</summary>
internal sealed class SteadyStepDrawing(Transform root, SpellAppearance appearance) : IDisposable
{
    /// <summary>以人物身高和原版地块为参照建立贴地像素画层。</summary>
    private const int Extent = 80, Density = 20;
    private static readonly Vector2 Center = Vector2.one * (Extent * .5f);
    private readonly PixelWorldCanvas canvas = new(root, "扶稳 · 贴脚风翎",
        RenderSortingLayerNames.EffectsBack_3, -19, Extent, Extent, Density);
    /// <summary>巨相另用有纵向余量的画布，以固定像素密度绘制风脊。</summary>
    private readonly PixelWorldCanvas crown = appearance.Target > 1f
        ? new(root, "扶稳 · 双翎压浪", RenderSortingLayerNames.EffectsTop_5, 1, 1024, 1024, 10f)
        : null;
    /// <summary>巨相画布的中心像素。</summary>
    private static readonly Vector2 CrownCentre = new(512f, 512f);
    /// <summary>为任意滑向的抬翎和裂片保留画布边距。</summary>
    private const float CrownLimit = 22f;
    /// <summary>巨翎抬高时露出的冷白风脊和扣紧时压向脚边的浅青折面。</summary>
    private const string CrownRidge = "#C1ECE0", CrownFace = "#78C5B9";

    /// <summary>阴边、暗折面、青灰实色和只在触脚时露出的冷亮边。</summary>
    private const string Hem = "#24373D", Fold = "#3B585D", Face = "#648889",
        Ridge = "#82A6A1", Contact = "#BBCCC0";

    /// <summary>从实际滑速定风翎的来路，按同一脚点重画远近两条折边。</summary>
    /// <param name="foot">本拍原版人物的实际地图脚点。</param>
    /// <param name="slide">读到的水平滑速，中止后采用最后有效的值。</param>
    /// <param name="size">原版人物身高换算出的尺度。</param>
    /// <param name="closing">风翎已经压到脚边的程度。</param>
    /// <param name="retreat">风翎退回与碎开的进度。</param>
    /// <param name="contact">是否确实触脚并停下横滑。</param>
    /// <param name="growthTime">起势后经过的世界秒数，收势时固定在合拢点。</param>
    internal void Draw(Vector2 foot, Vector2 slide, float size, float closing, float retreat, bool contact,
        float growthTime)
    {
        canvas.Place(foot, false);
        canvas.Clear();
        Vector2 direction = slide.normalized;
        Vector2 along = new(direction.x, -direction.y * .57f);
        Vector2 across = new(-direction.y, -direction.x * .57f);
        if (across.y < 0f) across = -across;

        float pixels = size * Density;
        float recoil = Lerp(.38f, .72f, Clamp01(slide.magnitude / 8f));
        Feather(along, -across, pixels * .94f, SmoothStep(0f, 1f, closing), retreat, recoil, contact, true);
        Feather(along, across, pixels, SmoothStep(0f, 1f, InverseLerp(.09f, 1f, closing)),
            retreat, recoil, contact, false);
        canvas.Publish();
        if (crown == null) return;
        crown.Place(foot, false);
        crown.Clear();
        float target = Min(CrownLimit, appearance.Target);
        float scale = Min(target, appearance.At(growthTime, appearance.Seconds));
        float opening = Min(5f, target);
        float reach = 10f * Lerp(opening, target, InverseLerp(1f, target, scale)) * Clamp(size, .82f, 1.06f);
        Crest(along, -across, reach, closing, retreat, contact, true);
        Crest(along, across, reach, closing, retreat, contact, false);
        crown.Publish();
    }

    /// <summary>高折面带着数道分叉翎骨压向滑动脚点，背后的片先到，靠镜头的片随后伏低。</summary>
    /// <param name="along">真实滑向在像素画面上的方向。</param>
    /// <param name="side">本片风翎的外侧。</param>
    /// <param name="reach">当前在画布上长出的像素长度。</param>
    /// <param name="closing">原术合脚的进度。</param>
    /// <param name="retreat">原术收势的进度。</param>
    /// <param name="contact">是否已实际止滑。</param>
    /// <param name="far">是否为画面后侧先合的一片。</param>
    private void Crest(Vector2 along, Vector2 side, float reach, float closing, float retreat, bool contact, bool far)
    {
        float press = SmoothStep(0f, 1f, InverseLerp(far ? 0f : .16f, 1f, closing));
        float fall = SmoothStep(0f, 1f, retreat);
        Vector2 root = CrownCentre + reach * (along * ((1f - press) * .35f + fall * .22f) +
                                             side * ((1f - press) * .24f + fall * .13f));
        float length = reach * Lerp(.95f, .59f, fall);
        float height = reach * (far ? .82f : .62f) * Lerp(1f, .17f, press) * (1f - fall);
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.16f, .92f, retreat));
        // 抬翎时把薄风根牵到滑向后方，压脚时沿同一路径收断。
        float drawBack = reach * Lerp(1.02f, .68f, press) * (1f - fall);
        Vector2 endRoot = CrownCentre - along * drawBack + side * (reach * .12f);
        Vector2 bend = Vector2.Lerp(root, endRoot, .53f) + side * (reach * .21f * (1f - fall));
        Vector2 underside = Vector2.Lerp(root, endRoot, .60f) - side * (reach * .04f);
        Vector2 raisedBend = bend + Vector2.down * (height * .26f);
        crown.Poly(Hem, fade * .87f, root, underside, endRoot, bend);
        crown.Poly(Fold, fade, root, bend, endRoot, raisedBend);
        crown.Bar(raisedBend, Vector2.Lerp(raisedBend, endRoot, .72f), 1.65f, CrownRidge, fade * .72f);
        Vector2 heel = root + along * (length * .90f) + side * (length * .40f);
        Vector2 rim = root + along * (length * .51f) + side * (length * .64f);
        Vector2 top = rim + Vector2.down * height;
        Vector2 spine = root + along * (length * .38f) + side * (length * .28f) + Vector2.down * (height * .42f);
        crown.Poly(Hem, fade, root, rim, top, heel, spine);
        crown.Poly(far ? Face : CrownFace, fade, root, top, heel, spine);
        crown.Poly(Fold, fade, root, rim, top, spine);
        crown.Poly(CrownFace, fade, Vector2.Lerp(root, spine, .32f), spine, top,
            Vector2.Lerp(top, heel, .28f));
        crown.Bar(Vector2.Lerp(spine, top, .22f), top, 1.5f, CrownRidge, fade);

        // 相邻翎骨在高度、折返点和消退时刻各有差别，端部先裂开再回暗。
        int ribs = Clamp(FloorToInt(reach / 12f), 2, 18);
        for (int index = 0; index < ribs; index++)
        {
            float step = (index + 1f) / (ribs + 1f);
            Vector2 basePoint = Vector2.Lerp(root, heel, step);
            float ribLength = (Sin(step * PI) * .65f + .25f) * length;
            Vector2 elbow = basePoint + side * (ribLength * .28f) + Vector2.down * (height * (1f - step * .46f));
            Vector2 barb = elbow + side * (ribLength * .28f) + along * (ribLength * .24f);
            Vector2 breakaway = along * (fall * reach * step * .30f);
            crown.Poly(index % 2 == 0 ? CrownFace : Ridge, fade * (1f - fall * step), basePoint,
                elbow + breakaway, barb + breakaway, elbow + breakaway + along * (1.4f + reach * .042f));
        }
        if (contact && retreat < .62f)
        {
            float pressure = retreat / .62f;
            Vector2 foot = CrownCentre + side * (reach * (.025f + .21f * pressure));
            Vector2 end = foot + along * (reach * Lerp(.48f, .31f, pressure));
            Vector2 knot = Vector2.Lerp(foot, end, .36f) + side * (reach * .11f);
            crown.Poly(Hem, 1f - pressure, foot, knot, end,
                Vector2.Lerp(foot, end, .66f) - side * (reach * .06f));
            crown.Bar(foot, knot, 2.6f, CrownRidge, 1f - pressure);
        }
    }

    /// <summary>风翎拧出青灰侧面，尖端先到脚边，较长的外折边随后向来路裂成小段。</summary>
    /// <param name="along">滑向在原版画布上的投影。</param>
    /// <param name="side">这一片从脚点向外的方向。</param>
    /// <param name="pixels">人物尺寸对应的像素数。</param>
    /// <param name="tight">这一边实际合拢到的程度。</param>
    /// <param name="retreat">收势进度。</param>
    /// <param name="recoil">沿来路撤回的距离。</param>
    /// <param name="contact">是否出现真实触脚亮边。</param>
    /// <param name="far">在脚后方较薄、较早合拢的一片。</param>
    private void Feather(Vector2 along, Vector2 side, float pixels, float tight, float retreat,
        float recoil, bool contact, bool far)
    {
        float withdraw = 1f - (1f - retreat) * (1f - retreat);
        float gap = Lerp(.66f, 0f, tight) + withdraw * .22f;
        float reach = Lerp(.86f, .64f, tight) * Lerp(1f, .40f, withdraw);
        Vector2 tip = Center + pixels * (along * (gap + recoil * withdraw) +
            side * (Lerp(.58f, .025f, tight) + withdraw * .15f));
        Vector2 At(float length, float width) => tip + pixels * (along * (length * reach) + side * width);
        float twist = Lerp(.66f, .32f, tight) * Lerp(1f, .55f, withdraw);
        Vector2 turn = At(.34f, twist * .68f);
        Vector2 shoulder = At(.71f, twist);
        Vector2 tail = At(far ? 1.14f : 1.0f, twist * .55f);
        Vector2 notch = At(.59f, twist * .43f);
        Vector2 heel = At(.84f, twist * .08f);
        Vector2 crease = At(.43f, twist * .33f);
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.15f, .9f, retreat));

        if (retreat < (far ? .46f : .54f))
        {
            canvas.Poly(Hem, fade, tip, turn, shoulder, tail, notch, heel);
            canvas.Poly(far ? Fold : Face, fade, Vector2.Lerp(tip, crease, .12f),
                Vector2.Lerp(turn, crease, .22f), Vector2.Lerp(shoulder, notch, .18f), tail, notch, crease);
            canvas.Poly(Fold, fade, tip, crease, notch, heel);
            canvas.Bar(turn, Vector2.Lerp(turn, shoulder, .80f), .54f, Ridge, fade * Lerp(.25f, .85f, tight));
        }

        if (contact && retreat < .29f)
            canvas.Bar(tip, Vector2.Lerp(turn, shoulder, .27f), .71f, Contact, 1f - retreat / .29f);

        if (retreat > .19f)
        {
            float chip = Clamp01((retreat - .19f) / .81f);
            Vector2 first = tail + along * (pixels * chip * .22f);
            Vector2 second = notch + pixels * chip * (along * .40f + side * .18f);
            canvas.Bar(first, first + along * (2.7f - chip * 1.4f), .70f, Fold, 1f - chip);
            canvas.Bar(second, second + along * (1.8f - chip), .58f, Face, (1f - chip) * .75f);
        }
    }

    /// <summary>回收贴地画层。</summary>
    public void Dispose()
    {
        crown?.Dispose();
        canvas.Dispose();
    }
}
