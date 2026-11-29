using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class HailFallCast
{
    /// <summary>巨相每地块的像素数，远景仍沿用与原版人物相近的绘制颗粒。</summary>
    private const int GrandDensity = 12;

    /// <summary>每簇冰冠的外观倍率上限，只用于绘制，实际落击圆单独计算。</summary>
    private const float GrandVisualLimit = 5f;

    /// <summary>云背、云腹和压痕的深色冰面，远景也能和浅水草地分开。</summary>
    private const string CloudBack = "#142B45", CloudBelly = "#234B61", CrushedIce = "#233C50";

    /// <summary>绘制和分配画布时使用同一个尺寸上限。</summary>
    private float GrandSize => Min(appearance.Target, GrandVisualLimit);

    /// <summary>云底的半宽，单位为地块。高空云底可伸出落击圆，贴地预警仍沿真实边界。</summary>
    private float GrandCloudHalfWidth => ImpactRadius * 2.62f + GrandSize * .42f;

    /// <summary>巨相地面层与空中层内同一个真实落点的位置。</summary>
    private Vector2 grandGroundOrigin, grandAirOrigin;

    /// <summary>云背在所有相邻冰冠的大雹块后面绘制。</summary>
    private PixelWorldCanvas grandCloud;

    /// <summary>按实际落击圆布置主晶和围成冰冠的侧晶，按最高起坠点为两层留足边界。</summary>
    private void CreateGrandDrawing()
    {
        float size = GrandSize;
        int satellites = Clamp(CeilToInt(2f * size), 4, 8);
        pellets = new Pellet[1 + satellites];
        float rotation = 2f * PI * PixelMotion.Noise(Seed, 1);
        pellets[0] = new Pellet(Vector2.zero, 3.35f * size, 6.5f, rotation);
        for (int index = 1; index < pellets.Length; index++)
        {
            int sample = 8 + index * 4;
            float angle = rotation + (index - 1) * (2f * PI / satellites);
            float breadth = ImpactRadius * Lerp(.64f, .93f, PixelMotion.Noise(Seed, sample));
            float height = size * ((index % 2 == 0 ? 2.55f : 1.86f) +
                .33f * PixelMotion.Noise(Seed, sample + 1));
            float width = Lerp(3.2f, 4.35f, PixelMotion.Noise(Seed, sample + 2));
            pellets[index] = new Pellet(Direction(angle) * breadth, height, width, angle);
        }

        pellets[1] = new Pellet(new Vector2(-.86f, .27f) * ImpactRadius, 2.84f * size, 5.1f, rotation);
        pellets[2] = new Pellet(new Vector2(.86f, -.22f) * ImpactRadius, 2.43f * size, 5.4f, rotation + PI);

        float groundReach = ImpactRadius + 1f + size * 1.15f;
        int groundHalf = CeilToInt(groundReach * GrandDensity);
        int airHalf = CeilToInt(Max(GrandCloudHalfWidth * 1.28f, groundReach) * GrandDensity);
        int top = CeilToInt((groundReach + size * 7.5f) * GrandDensity);
        grandGroundOrigin = new Vector2(groundHalf, groundHalf);
        grandAirOrigin = new Vector2(airHalf, top);
        ground = Own(new PixelWorldCanvas(Root, "雹落巨相 · 裂地", RenderSortingLayerNames.Objects_4,
            -104, groundHalf * 2, groundHalf * 2, GrandDensity));
        grandCloud = Own(new PixelWorldCanvas(Root, "雹落巨相 · 外翼云底", RenderSortingLayerNames.EffectsTop_5,
            0, airHalf * 2, top + groundHalf, GrandDensity));
        air = Own(new PixelWorldCanvas(Root, "雹落巨相 · 冰冠", RenderSortingLayerNames.EffectsTop_5,
            1, airHalf * 2, top + groundHalf, GrandDensity));
        ground.Place(centre, false);
        Vector2 raisedCentre = centre + Vector2.up * ((top - groundHalf) / (2f * GrandDensity));
        grandCloud.Place(raisedCentre, false);
        air.Place(raisedCentre, false);
    }

    /// <summary>先用裂纹标出地面落击圆，随后按冰冠的实际坠落与触地时钟作画。</summary>
    private void DrawGrand()
    {
        ground.Clear();
        grandCloud.Clear();
        air.Clear();
        float age = impactAt < 0f ? 0f : time - impactAt;
        float material = Min(appearance.At(time, appearance.Seconds), GrandVisualLimit);
        DrawGrandGround(material, age);
        DrawGrandCloud(age);
        if (impactAt >= 0f) DrawGrandImpactSheets(age);
        for (int index = 0; index < pellets.Length; index++)
        {
            Pellet pellet = pellets[index];
            Vector2 offset = new Vector2(pellet.Offset.x, -pellet.Offset.y) * GrandDensity;
            Vector2 foot = grandGroundOrigin + offset;
            Vector2 overhead = grandAirOrigin + offset;
            if (impactAt < 0f) DrawGrandCrystal(pellet, index, material, foot, overhead);
            else DrawGrandShatter(pellet, index, material, age, foot, overhead);
        }
        ground.Publish();
        grandCloud.Publish();
        air.Publish();
    }

    /// <summary>双翼从落点外缘向内扣拢，托住错层冰晶，触地后沿内侧断缝散去。</summary>
    /// <param name="age">触地以来的时间。坠落期间为零。</param>
    private void DrawGrandCloud(float age)
    {
        float formed = PixelMotion.EaseOut(InverseLerp(.005f, FallAt, time));
        float fold = SmoothStep(0f, 1f, InverseLerp(.055f, .36f, time));
        float fall = InverseLerp(FallAt, LandAt, time);
        float broken = PixelMotion.EaseOut(InverseLerp(0f, .19f, age));
        float alpha = formed * (1f - broken);
        if (alpha <= 0f) return;

        const int lobes = 4;
        float half = GrandCloudHalfWidth * GrandDensity;
        float thickness = GrandSize * GrandDensity * Lerp(.50f, .78f, formed);
        float baseHeight = GrandSize * GrandDensity * Lerp(2.81f, 2.34f, fall);
        for (int wing = 0; wing < 2; wing++)
        {
            float side = wing == 0 ? -1f : 1f;
            float inner = half * (Lerp(.57f, .015f, fold) + .12f * broken);
            float span = half * Lerp(.51f, .94f, fold) * (1f - .26f * broken);
            Vector2 back = grandAirOrigin + new Vector2(inner * side,
                -baseHeight - (.34f + .15f * side * (1f - fold)) * thickness);
            Vector2 At(float x, float y) => back + new Vector2(x * span * side, y * thickness);
            grandCloud.Poly(CloudBack, .98f * alpha, At(0f, -.51f), At(.30f, -.83f), At(.68f, -1.12f),
                At(.93f, -.77f), At(1f, -.23f), At(.75f, .34f), At(.37f, .62f), At(0f, .43f));
            grandCloud.Poly(CloudBelly, .96f * alpha, At(.04f, -.48f), At(.39f, -.63f), At(.72f, -.91f),
                At(.96f, -.42f), At(.71f, .13f), At(.37f, .33f), At(.02f, .12f));
            grandCloud.Poly(Blue, .82f * alpha, At(.13f, -.52f), At(.68f, -.97f), At(.83f, -.77f), At(.52f, -.38f));
            for (int layer = 0; layer < 3; layer++)
            {
                for (int index = 0; index < lobes; index++)
                {
                    int sample = 360 + wing * 16 + layer * lobes + index;
                    float width = span / lobes * Lerp(.40f, .64f, PixelMotion.Noise(Seed, sample));
                    float height = thickness * Lerp(.20f, .41f, PixelMotion.Noise(Seed, sample + 40));
                    float offset = (index + .5f) / lobes;
                    Vector2 root = At(offset, -.63f + layer * .41f - .29f * offset);
                    Vector2 Facet(float x, float y) => root + new Vector2(x * width * side, y * height);
                    Vector2 left = Facet(-1f, .16f), crest = Facet(-.45f, -.72f),
                        upper = Facet(.25f, -.86f), right = Facet(.96f, -.12f);
                    grandCloud.Poly(CloudBack, .94f * alpha, left, crest, upper, right,
                        Facet(.78f, .46f), Facet(-.29f, .61f));
                    grandCloud.Poly(layer == 2 ? CloudBelly : Blue, .90f * alpha,
                        left, crest, upper, Facet(.80f, -.15f), Facet(.02f, .40f));
                    if ((index + layer) % 3 == 0)
                        grandCloud.Poly(layer == 2 ? Blue : Ice, .81f * alpha,
                            Facet(-.72f, -.11f), crest, upper, Facet(.11f, -.22f));
                }
            }
        }
    }

    /// <summary>在实际落击圆内铺出成块的崩冰，亮面向外推开，暗色断口留到余屑收势。</summary>
    /// <param name="age">触地以来的世界秒数。</param>
    private void DrawGrandImpactSheets(float age)
    {
        const int sheets = 8;
        float reach = ImpactRadius * GrandDensity;
        float split = PixelMotion.EaseOut(InverseLerp(0f, .15f, age));
        float fade = 1f - InverseLerp(.21f, .43f, age);
        if (fade <= 0f) return;
        float bed = reach * Lerp(.78f, .94f, split);
        ground.Disc(grandGroundOrigin, bed, bed, CrushedIce, .87f * fade);
        for (int index = 0; index < sheets; index++)
        {
            float shape = PixelMotion.Noise(Seed, 440 + index);
            float angle = pellets[0].Angle + (index + .45f) * (2f * PI / sheets);
            Vector2 At(float offset, float distance) =>
                grandGroundOrigin + Direction(angle + offset) * (distance * reach);
            Vector2 heel = At(-.14f, Lerp(.08f, .39f, split)),
                left = At(-.36f, Lerp(.51f, .81f, split)),
                point = At(-.03f, Lerp(.84f, .97f, split) * Lerp(.91f, 1f, shape)),
                right = At(.32f, Lerp(.52f, .88f, split)),
                seam = At(.06f, Lerp(.50f, .73f, split));
            ground.Poly(Rim, .95f * fade, heel, left, point, right);
            ground.Poly(Ice, .87f * fade, heel, left, point, seam);
            ground.Poly(Blue, .83f * fade, heel, seam, point, right);
            ground.Poly(age < FlashFor ? Gleam : Edge, .92f * fade, left, point,
                Vector2.Lerp(seam, left, .23f));
            ground.Bar(heel, seam, 1.05f, Shadow, .95f * fade);
            ground.Bar(seam, At(.16f, Lerp(.67f, .90f, split)), .80f, CloudBack, .85f * fade);
        }
    }

    /// <summary>在落击圆内逐段铺出厚冰，触地时开裂，碎冰沿着落区内缘退去。</summary>
    /// <param name="material">本帧冰层的外观大小。</param>
    /// <param name="age">自整簇触地经过的世界秒数。</param>
    private void DrawGrandGround(float material, float age)
    {
        const int segments = 16;
        float reach = ImpactRadius * GrandDensity;
        float turn = pellets[0].Angle;
        float breakOpen = PixelMotion.EaseOut(InverseLerp(0f, .16f, age));
        for (int index = 0; index < segments; index++)
        {
            float progress = impactAt >= 0f ? 1f : InverseLerp(index * .003f, .105f + index * .003f, time);
            if (progress <= 0f) continue;
            float angle = turn + index * (2f * PI / segments);
            float shape = PixelMotion.Noise(Seed, 120 + index);
            float fade = impactAt < 0f ? 1f : 1f - InverseLerp(Lerp(.12f, .22f, shape), ScatterFor, age);
            float rim = reach * Lerp(.93f, 1f, progress) - breakOpen * Lerp(.4f, 2f, shape);
            float span = Lerp(.055f, .185f, progress) - breakOpen * Lerp(.035f, .065f, shape);
            float depth = reach * Lerp(.19f, .43f, progress) + Min(material, 4f) * Lerp(.24f, .60f, shape);
            Vector2 At(float offset, float distance) => grandGroundOrigin + Direction(angle + offset) * distance;
            Vector2 edge = At(0f, rim);
            Vector2 left = At(-span, rim - 1.2f);
            Vector2 right = At(span, rim - Lerp(1.7f, 3f, shape));
            Vector2 root = At(.07f, rim - depth);
            Vector2 heel = At(-span * .73f, rim - depth * .67f);
            Vector2 shelf = At(-.035f, rim - depth * .32f);
            float opacity = fade * progress;
            ground.Poly(Rim, .92f * opacity, root, heel, left, edge, right);
            ground.Poly(Blue, .88f * opacity, heel, left, shelf, root);
            ground.Poly(Ice, .82f * opacity, left, edge, right, shelf);
            ground.Poly(age < FlashFor && impactAt >= 0f ? Gleam : Edge, .87f * opacity,
                left, edge, At(span * .62f, rim - depth * .31f), shelf);
            if (age <= 0f) continue;
            Vector2 split = At(-.06f, Max(0f, rim - depth * Lerp(1f, 1.48f, breakOpen)));
            ground.Poly(Shadow, .7f * opacity, root, split, At(span * .45f, rim - depth * .69f));
            ground.Bar(root, split, .75f, Edge, .83f * opacity);
        }
    }

    /// <summary>主晶压下，两翼大冰块从外侧斜坠。所有冰尖最后和各自的地影接合。</summary>
    /// <param name="pellet">这枚冰晶的固定落点、原始高度和大小。</param>
    /// <param name="index">主晶为零，其余决定坠落的先后。</param>
    /// <param name="material">本帧随时间生长的外观倍率。</param>
    /// <param name="foot">贴地画面上的实际落点。</param>
    /// <param name="overhead">空中画面上的同一地面坐标。</param>
    private void DrawGrandCrystal(Pellet pellet, int index, float material, Vector2 foot, Vector2 overhead)
    {
        float start = FallAt + index * .013f;
        float form = InverseLerp(index * .009f, start, time);
        if (form <= 0f) return;
        float fall = InverseLerp(start, LandAt, time);
        float height = pellet.Height * (1f - fall * fall);
        float width = pellet.Size * material * Lerp(.35f, 1.1f, form);
        float tall = width * Lerp(1.8f, 2.7f, fall);
        float roll = Sin(pellet.Angle + fall * 3f) * width * .42f;
        float follow = 1f - Pow(fall, 1.65f);
        float slide = index is 1 or 2 ? 1.85f : .94f;
        Vector2 point = overhead + new Vector2(
            pellet.Offset.x * slide * follow, -height - pellet.Offset.y * .38f * follow) * GrandDensity;
        Vector2 At(float x, float y) => point + new Vector2(x * width + y * roll, -y * tall);

        ground.Disc(foot, width * .78f, width * .40f, Shadow, .40f + .43f * fall);
        ground.Bar(foot - Vector2.right * width * .44f, foot + Vector2.right * width * .44f,
            .64f, Edge, .86f * form);
        if (fall > .18f)
        {
            air.Bar(At(-.55f, .75f), At(-.72f, 1.55f + fall * .35f), width * .12f, Blue, .92f);
            air.Bar(At(.49f, .87f), At(.84f, 1.44f + fall * .44f), width * .065f, Edge, .80f);
            if (index <= 2)
            {
                float wake = fall * (index == 0 ? .67f : .42f);
                air.Poly(Blue, .88f * form, At(-.58f, .62f), At(-.67f, 1.26f),
                    At(-.91f, 1.28f + wake), At(-.24f, 1.16f + wake), At(.30f, 1.13f), At(.37f, .87f));
                air.Poly(Ice, .76f * form, At(-.42f, 1.23f), At(-.48f, 1.25f + wake),
                    At(-.24f, 1.16f + wake), At(.30f, 1.13f));
            }
        }

        Vector2 tip = At(0f, 0f), left = At(-.99f, .48f), crown = At(-.57f, 1.04f),
            ridge = At(.37f, 1.14f), right = At(.93f, .77f), heel = At(.67f, .37f);
        Vector2 seam = At(.08f, .66f);
        air.Poly(Rim, .96f * form, tip, left, crown, ridge, right, heel);
        air.Poly(Blue, form, At(.03f, .13f), seam, ridge, At(.75f, .73f), At(.54f, .39f));
        air.Poly(Ice, form, At(.03f, .13f), At(-.77f, .48f), crown, seam);
        air.Poly(Edge, form, At(-.76f, .65f), crown, ridge, seam);
        air.Bar(At(-.46f, .81f), At(-.18f, .93f), width * .075f, Gleam, .9f * form);
        air.Bar(At(.18f, .55f), At(.58f, .76f), width * .04f, Ice, .92f * form);
    }

    /// <summary>在真实触地点压碎冰晶，冰片贴地错开，离地的碎屑在更远的暗处落尽。</summary>
    /// <param name="pellet">决定这一处破面的大小与朝向。</param>
    /// <param name="index">碎屑取样的冰晶序号。</param>
    /// <param name="material">触地时的外观倍率。</param>
    /// <param name="age">自真实触地经过的世界秒数。</param>
    /// <param name="foot">贴地画面上的触地点。</param>
    /// <param name="overhead">空中画面上的同一地面坐标。</param>
    private void DrawGrandShatter(Pellet pellet, int index, float material, float age, Vector2 foot, Vector2 overhead)
    {
        float size = material * pellet.Size;
        float spread = PixelMotion.EaseOut(InverseLerp(0f, .27f, age));
        float fade = 1f - InverseLerp(.085f, ScatterFor, age);
        float scar = Min(size * .85f, (ImpactRadius - pellet.Offset.magnitude) * GrandDensity);
        ground.Disc(foot, scar, scar * .67f, CloudBack, .86f * fade);
        ground.Disc(foot, scar * .64f, scar * .36f, Edge, .71f * fade);
        Vector2 axis = Direction(pellet.Angle);
        DrawFace(foot, axis, size * .57f * spread, size * Lerp(1.72f, .87f, spread),
            size * Lerp(.66f, .38f, spread), age < FlashFor ? Gleam : Edge, fade);
        DrawFace(foot, -axis, size * .42f * spread, size * Lerp(1.34f, .69f, spread),
            size * Lerp(.59f, .29f, spread), Ice, fade);

        int chips = index == 0 ? 9 : 4;
        for (int chip = 0; chip < chips; chip++)
        {
            int sample = 160 + index * 48 + chip * 4;
            float delay = Lerp(0f, .05f, PixelMotion.Noise(Seed, sample));
            float duration = Lerp(.23f, .37f, PixelMotion.Noise(Seed, sample + 1));
            float travel = (age - delay) / duration;
            if (travel < 0f || travel >= 1f) continue;
            float angle = pellet.Angle + chip * (2f * PI / chips);
            Vector2 slide = Direction(angle) * (size * Lerp(.55f, 1.65f, PixelMotion.Noise(Seed, sample + 2)) *
                PixelMotion.EaseOut(travel));
            float rise = size * Lerp(.40f, 1.15f, PixelMotion.Noise(Seed, sample + 3)) * (4f * travel * (1f - travel));
            Vector2 point = overhead + slide - Vector2.up * rise;
            Vector2 edge = Direction(angle + travel * 5f) * size * Lerp(.25f, .10f, travel);
            Vector2 cross = new Vector2(-edge.y, edge.x) * .66f;
            float alpha = 1f - InverseLerp(.62f, 1f, travel);
            ground.Disc(foot + slide, size * .15f, size * .08f, Shadow, .64f * alpha);
            air.Poly(Rim, alpha, point + edge, point + cross, point - edge, point - cross);
            air.Poly(Edge, alpha, point + edge * .68f, point + cross * .72f, point - edge * .54f, point);
        }
    }
}
