using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SunbeamCast
{
    /// <summary>远景使用的画布尺寸和每格像素数。</summary>
    private const int GrandSize = 288, GrandDensity = 10;

    /// <summary>从闪通到余光收尽的世界秒数。</summary>
    private const float GrandAfter = .77f;

    /// <summary>分别画在贴地与离地画层的金梭和折面。</summary>
    private PixelWorldCanvas grandFloor, grandLight;

    /// <summary>两层画布共用的地图中心。</summary>
    private Vector2 grandCentre;

    /// <summary>为地面阳纹及离地光壁准备画层。</summary>
    private void CreateGrandLight()
    {
        grandFloor = Own(new PixelWorldCanvas(Root, "曦光 · 地上金梭", RenderSortingLayerNames.Objects_4, -104,
            GrandSize, GrandSize, GrandDensity));
        grandLight = Own(new PixelWorldCanvas(Root, "曦光 · 折光长壁", RenderSortingLayerNames.EffectsTop_5, 1,
            GrandSize, GrandSize, GrandDensity));
    }

    /// <summary>先描亮地面条带，再由近到远立起折面，最后收回地面。</summary>
    /// <param name="warning">已经经过的预告比例。</param>
    /// <param name="age">距离闪通的秒数，负数表示预告。</param>
    private void DrawGrandLight(float warning, float age)
    {
        grandCentre = (BandStart + BandEnd) * .5f;
        grandFloor.Place(grandCentre, false);
        grandLight.Place(grandCentre, false);
        grandFloor.Clear();
        grandLight.Clear();
        const int sections = 7;
        float size = Min(8f, appearance.At(Max(0f, age), appearance.Seconds));
        for (int index = 0; index < sections; index++)
        {
            float progress = (float)index / sections;
            Vector2 first = Vector2.Lerp(BandStart, BandEnd, progress);
            Vector2 last = Vector2.Lerp(BandStart, BandEnd, (index + .94f) / sections);
            Vector2 middle = (first + last) * .5f;
            Vector2 wing = side * BandHalfWidth;
            float local = age - progress * .18f;
            float rise = SmoothStep(.14f, 1f, InverseLerp(0f, .16f, local));
            float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.24f, GrandAfter - .18f, local));
            float floorLight = age < 0f ? Lerp(.45f, 1f, Clamp01((warning - progress) * 5f)) : fade;
            grandFloor.Poly("#7c421e", floorLight * .86f, GroundPixel(first), GroundPixel(middle + wing),
                GroundPixel(last), GroundPixel(middle - wing));
            grandFloor.Bar(GroundPixel(first), GroundPixel(last), .10f * GrandDensity, "#ffe3a0", floorLight);
            if (local < 0f || fade <= 0f || !AllowedAt(middle)) continue;

            wing *= index % 2 == 0 ? 1f : -1f;
            float lift = (.85f + size * 1.06f) * rise * fade * (.77f + .23f * Sin(progress * PI));
            Vector2 foot = GroundPixel(first - wing * .66f, height);
            Vector2 heel = GroundPixel(last + wing * .68f, height);
            Vector2 ridge = GroundPixel(middle - wing * .42f, height + lift);
            Vector2 shoulder = GroundPixel(last - wing * .22f, height + lift * .64f);
            grandLight.Poly("#c66b28", fade * .86f, foot, ridge, shoulder, heel);
            grandLight.Poly("#ffcc70", fade * .92f, foot, ridge,
                GroundPixel(middle + wing * .34f, height + lift * .41f), heel);
            Vector2 crest = GroundPixel(middle + wing * .16f, height + lift * .91f);
            grandLight.Poly("#ffe59c", fade * .97f, foot, ridge, crest,
                GroundPixel(middle + wing * .32f, height + lift * .44f));
            grandLight.Bar(foot, ridge, GrandDensity * .10f, "#fff5bb", fade);
        }

        if (age >= 0f && age < .27f)
        {
            float spark = 1f - age / .27f;
            foreach (var fact in Facts)
            {
                if (fact.Phase != "曦光接触") continue;
                Vector2 point = fact.Point;
                grandLight.Poly("#fffae6", spark, GroundPixel(point - side * .51f, height),
                    GroundPixel(point, height + .15f + 2.65f * spark), GroundPixel(point + side * .51f, height),
                    GroundPixel(point, height - .16f));
            }
        }

        grandFloor.CutTiles(grandCentre, AllowedAt);
        grandFloor.Publish();
        grandLight.Publish();
    }

    /// <summary>把地面点和离地高度投到同一像素网格上。</summary>
    /// <param name="point">地面坐标。</param>
    /// <param name="lift">离地高度。</param>
    private Vector2 GroundPixel(Vector2 point, float lift = 0f)
    {
        Vector2 local = point - grandCentre;
        return new Vector2(GrandSize * .5f + local.x * GrandDensity,
            GrandSize * .5f - (local.y + lift) * GrandDensity);
    }
}
