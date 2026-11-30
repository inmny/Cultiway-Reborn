using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画一片折光以及触地后错时退去的浅亮裂边和紫褐暗根。</summary>
internal sealed class ClearCorruptionDrawing : IDisposable
{
    /// <summary>地面以一格为边界，光片画布留出飞行轮廓的空间。</summary>
    private const int Density = 20, FlightSize = 44;

    /// <summary>光片的深折面、淡绿色主体和短亮尖。</summary>
    private const string Fold = "#485D54", Face = "#9FC5A0", Crest = "#CDE0B1", Glint = "#F6ECC2";

    /// <summary>分别放置飞行薄片和一格内的暗根。</summary>
    private readonly PixelWorldCanvas flight, surface;

    /// <summary>只在巨相下持有的折光画层。像素密度保持固定，整片光按世界尺寸作画。</summary>
    private const int FoldSize = 720, FoldDensity = 16;
    private readonly PixelWorldCanvas raisedFold;

    /// <summary>该格中心相对于实际触点的位置和光片的两个轴。</summary>
    private Vector2 offset;
    private readonly Vector2 direction, side;

    /// <summary>让触地后的像素全部裁在该格，保留原版地面和人物的遮挡。</summary>
    /// <param name="parent">本次施放的画布根。</param>
    /// <param name="centre">待洗格的中心。</param>
    /// <param name="touch">光片的触地点。</param>
    /// <param name="direction">实际出手来向。</param>
    /// <param name="grand">是否需要在确认清洗后画巨相。</param>
    internal ClearCorruptionDrawing(Transform parent, Vector2 centre, Vector2 touch, Vector2 direction, bool grand)
    {
        offset = centre - touch;
        this.direction = direction;
        side = new Vector2(-direction.y, direction.x);
        flight = new PixelWorldCanvas(parent, "洗蚀 · 浅光", RenderSortingLayerNames.EffectsTop_5, 0,
            FlightSize, FlightSize, Density);
        surface = new PixelWorldCanvas(parent, "洗蚀 · 裂根", RenderSortingLayerNames.EffectsBack_3, 0,
            Density, Density, Density);
        surface.Place(centre, false);
        if (grand)
            raisedFold = new PixelWorldCanvas(parent, "洗蚀 · 升折", RenderSortingLayerNames.EffectsTop_5, 1,
                FoldSize, FoldSize, FoldDensity);
    }

    /// <summary>用实际碰到的格心和触点摆放洗净画层。</summary>
    internal void PlaceTarget(Vector2 centre, Vector2 touch)
    {
        offset = centre - touch;
        surface.Place(centre, false);
    }

    /// <summary>以深折面托住一段浅光，越贴近地面就越薄、越宽。</summary>
    /// <param name="tip">光片前端的实际位置和离地高度。</param>
    /// <param name="length">从尖端到暗尾的长度。</param>
    /// <param name="width">折面的半宽。</param>
    /// <param name="opacity">当前可见程度。</param>
    internal void Sliver(Vector3 tip, float length, float width, float opacity)
    {
        flight.Clear();
        flight.Place((Vector2)tip + Vector2.up * tip.z, false);
        Vector2 At(float along, float across, float lift = 0f)
        {
            Vector2 point = direction * (length * along) + side * (width * across) + Vector2.up * lift;
            return new Vector2(FlightSize * .5f + point.x * Density, FlightSize * .5f - point.y * Density);
        }

        float rise = Min(.15f, tip.z * .26f);
        Vector2 nose = At(0f, 0f), toe = At(-.21f, -.72f),
            heel = At(-.80f, -.55f), tail = At(-1f, .22f);
        Vector2 lip = At(-.30f, .79f, rise), back = At(-.64f, .94f, rise), pleat = At(-.50f, .04f, rise * .5f);
        flight.Poly(Fold, opacity, tail, back, lip, nose, toe, heel);
        flight.Poly(Face, opacity, tail, back, lip, nose, toe, pleat);
        flight.Poly(Crest, opacity, back, lip, nose, toe, pleat);
        flight.Poly(Glint, opacity, Vector2.Lerp(back, lip, .65f), lip, nose, Vector2.Lerp(nose, pleat, .45f));
        flight.Publish();
    }

    /// <summary>光片触地后压成破碎亮边，随暗根退开，透出原版草皮的颜色和纹理。</summary>
    /// <param name="touch">光片实际接触的位置。</param>
    /// <param name="age">实际洗净后的世界秒数。</param>
    internal void Wash(Vector3 touch, float age)
    {
        float crush = InverseLerp(0f, .085f, age);
        Sliver(touch, Lerp(.73f, .27f, crush), Lerp(.23f, .10f, crush), 1f - crush);
        surface.Clear();
        float travel = SmoothStep(0f, 1.13f, InverseLerp(0f, .23f, age));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.15f, .32f, age));
        surface.SpellInk(PixelSpellInk.CorruptionWash, new Rect(0, 0, Density, Density),
                new Vector4(offset.x, offset.y, direction.x, direction.y), new Vector4(Density, travel, fade, crush));
        surface.Publish();
    }

    /// <summary>巨相起手时，从实际手位向本格触点铺开低伏的双层折光。</summary>
    /// <param name="hand">本次折光的实际出发位置。</param>
    /// <param name="touch">仍在等待作用的原格触点。</param>
    /// <param name="progress">本片光从起手到触地的时间占比。</param>
    internal void ApproachFold(Vector3 hand, Vector3 touch, float progress)
    {
        raisedFold.Clear();
        raisedFold.Place(touch, false);
        Vector2 center = Vector2.one * (FoldSize * .5f);
        Vector2 At(Vector2 point) => center + new Vector2(point.x, -point.y) * FoldDensity;
        Vector2 root = (Vector2)(hand - touch);
        Vector2 edge = Vector2.Lerp(root, Vector2.zero, progress);
        Vector2 join = Vector2.Lerp(root, edge, .58f);
        float opening = SmoothStep(0f, 1f, progress);
        Vector2 sweep = new(3.8f * opening, .64f * opening);
        raisedFold.Poly(Fold, opening, At(root - direction * .35f), At(join - sweep),
            At(edge), At(join + sweep + Vector2.up * .72f));
        raisedFold.Poly(Crest, opening, At(root), At(join + sweep * .66f + Vector2.up * .68f),
            At(edge), At(join - sweep * .55f - Vector2.up * .34f));
        raisedFold.Publish();
    }

    /// <summary>实际落点作废时收掉等待中的折光。</summary>
    internal void ClearApproach()
    {
        raisedFold?.Clear();
        raisedFold?.Publish();
    }

    /// <summary>从已洗净格的真实触点翻起光片。翼梢先攀高，折脊随后展宽，最后依次卷回触点。</summary>
    /// <param name="touch">实际触地的位置，用作全部折面的根。</param>
    /// <param name="progress">巨相从翻起到收尽的时间占比。</param>
    /// <param name="growth">随时间生长的配方外观倍率。</param>
    internal void LiftFold(Vector3 touch, float progress, float growth)
    {
        raisedFold.Clear();
        raisedFold.Place(touch, false);
        float open = SmoothStep(0f, 1f, InverseLerp(0f, .41f, progress));
        float close = SmoothStep(0f, 1f, InverseLerp(.56f, 1f, progress));
        float height = (1.3f + .70f * Min(growth, 13f)) * open * (1f - close);
        float spread = (1.5f + 1.06f * Min(growth, 13f)) * open * (1f - close * close);
        float reach = (.65f + .18f * Min(growth, 13f)) * open * (1f - close);
        float opacity = InverseLerp(0f, .05f, progress) * (1f - close);

        Vector2 At(float ahead, float across, float rise)
        {
            Vector2 point = direction * (ahead * reach) +
                new Vector2(across * spread, -.13f * Abs(across) * spread + rise * height);
            return new Vector2(FoldSize * .5f + point.x * FoldDensity, FoldSize * .5f - point.y * FoldDensity);
        }

        Vector2 root = At(0f, 0f, 0f);
        Vector2 spine = At(.47f, .04f, .57f);
        Vector2 crown = At(.72f, .02f, 1f);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float upper = wing < 0 ? .84f : 1f;
            float curl = close * .26f + Sin(progress * PI) * .05f;
            Vector2 heel = At(-.72f, wing * .46f, -.14f);
            Vector2 tail = At(-.85f, wing * (.91f - curl), .12f * upper);
            Vector2 edge = At(.13f, wing * (1f - curl), .49f * upper);
            Vector2 tip = At(.51f, wing * (.79f - curl), .83f * upper);
            Vector2 ridge = At(.22f, wing * .56f, .45f * upper);
            raisedFold.Poly("#304C47", opacity, root, heel, tail, edge, tip, crown, spine);
            raisedFold.Poly(Face, opacity, heel, tail, edge, ridge, spine, root);
            raisedFold.Poly(Fold, opacity, root, heel, tail, Vector2.Lerp(tail, edge, .36f), ridge);
            raisedFold.Poly(Crest, opacity, edge, tip, crown, spine, ridge);
            raisedFold.Poly(Glint, opacity, Vector2.Lerp(edge, tip, .59f), tip, crown,
                Vector2.Lerp(crown, spine, .36f));
            for (int rib = 1; rib <= 4; rib++)
            {
                float along = rib / 5f;
                Vector2 start = Vector2.Lerp(heel, spine, along);
                Vector2 end = Vector2.Lerp(tail, tip, along);
                raisedFold.Bar(start, Vector2.Lerp(start, end, .72f), 2.2f,
                    rib % 2 == 0 ? Fold : Glint, opacity * .46f);
            }
        }
        raisedFold.Publish();
    }

    /// <summary>施放结束或换世界时回收两张临时画布。</summary>
    public void Dispose()
    {
        flight.Dispose();
        surface.Dispose();
        raisedFold?.Dispose();
    }
}
