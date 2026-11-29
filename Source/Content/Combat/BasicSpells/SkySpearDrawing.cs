using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用浅亮厚刃、错开的两片风和真实脚下投影画一根短风矛。</summary>
internal sealed class SkySpearDrawing : IDisposable
{
    /// <summary>风矛沿途各自的收尾形状。</summary>
    internal enum End { Open, Body, Wall, Barrier }

    /// <summary>同一像素密度下，巨相需要更大的画布容纳展开的风脊。</summary>
    private const int Density = 16;
    private const int GrandDensity = 12, GrandSize = 640;
    private const float GrandSpanLimit = 22f;
    private static readonly Vector2 Center = Vector2.one * 32f;
    private static readonly Vector2 GrandCenter = Vector2.one * (GrandSize * .5f);
    private readonly SpellAppearance appearance;

    /// <summary>巨相另用一对画布。暗面和高光在固定远景中仍能和草地分开。</summary>
    private readonly PixelWorldCanvas grandGround, grandAir;
    private const string Deep = "#192947", Blue = "#355CB0", Ice = "#82D7EF", White = "#F2F7FF";

    /// <summary>偏灰绿的暗缘和风面，亮度留给短刃芯和真实触点。</summary>
    private const string Shade = "#243638", Rim = "#345B5F", Wind = "#719D98",
        Edge = "#A6C9B9", Pale = "#D7E8CF", Core = "#F1F1D9";

    /// <summary>地面、人物后方和人物前方各用一张原版画布。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>两种独立对齐的画布中心，地面只使用平面坐标。</summary>
    private Vector2 groundCenter, airCenter;

    /// <summary>按原版人物前后层放置画布，地面投影留在脚下。</summary>
    /// <param name="root">本次施放所用的原版世界画布根。</param>
    /// <param name="appearance">巨相倍数及生长时间。</param>
    internal SkySpearDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "举矛 · 地面投影", RenderSortingLayerNames.Objects_4, -108, 64, 64, Density);
        back = new PixelWorldCanvas(root, "举矛 · 人物后方", RenderSortingLayerNames.Objects_4, -62, 64, 64, Density);
        front = new PixelWorldCanvas(root, "举矛 · 人物前方", RenderSortingLayerNames.EffectsTop_5, 1, 64, 64, Density);
        if (appearance.Target > 1f)
        {
            grandGround = new PixelWorldCanvas(root, "举矛 · 风脊掠影", RenderSortingLayerNames.Objects_4, -107,
                GrandSize, GrandSize, GrandDensity);
            grandAir = new PixelWorldCanvas(root, "举矛 · 天风断脊", RenderSortingLayerNames.Objects_4, -61,
                GrandSize, GrandSize, GrandDensity);
        }
    }

    /// <summary>先显出短而厚的风团，绕过掌边的风片逐步收向矛芯。</summary>
    /// <param name="tip">当前实际手中尖端。</param>
    /// <param name="axis">掌位指向起手目标的三维方向。</param>
    /// <param name="progress">收势进度。</param>
    /// <param name="behind">主体是否处于施术者背后。</param>
    /// <param name="elapsed">从该阵位起手算起的时间。</param>
    internal void Gather(Vector3 tip, Vector3 axis, float progress, bool behind, float elapsed)
    {
        Place(tip);
        float form = SmoothStep(0f, 1f, progress);
        float length = SkySpearCast.BladeLength * Lerp(.38f, 1f, form);
        float fade = Lerp(.37f, 1f, form);
        PaintGrand(tip, axis, elapsed, Lerp(.63f, 1f, form), progress * .09f, 0f);
        PaintShadow(tip, axis, length, fade);
        PaintWind(back, tip, axis, length, .53f + progress * .44f, .45f * fade, .57f - .25f * form);
        PaintBlade(behind ? back : front, tip, axis, length, Lerp(1.20f, 1f, form), fade, form);
        Publish();
    }

    /// <summary>风矛保留短厚实体，风片交替卷开，影子沿真实地面移动。</summary>
    /// <param name="tip">碰撞和画面共同使用的实际尖端。</param>
    /// <param name="axis">离手后固定的三维方向。</param>
    /// <param name="age">离手后经过的世界秒数。</param>
    /// <param name="behind">主刃是否在人物背后。</param>
    /// <param name="elapsed">从该阵位起手算起的时间。</param>
    internal void Flight(Vector3 tip, Vector3 axis, float age, bool behind, float elapsed)
    {
        Place(tip);
        float phase = age * 10f;
        float flare = 1f - SmoothStep(0f, 1f, age / .075f);
        PaintGrand(tip, axis, elapsed, 1f, age + .09f, 0f);
        PaintShadow(tip, axis, SkySpearCast.BladeLength, 1f);
        PaintWind(back, tip, axis, SkySpearCast.BladeLength, phase, .69f, .6f + flare * .15f);
        PaintBlade(behind ? back : front, tip, axis, SkySpearCast.BladeLength, 1f, 1f, flare);
        Publish();
    }

    /// <summary>碰撞时风芯从触点折散，掠空时只把刃后的两片风收细。</summary>
    /// <param name="tip">飞行真正停下的矛尖。</param>
    /// <param name="contact">触身或墙面上的实际接触位置。</param>
    /// <param name="axis">风矛的原飞行轴。</param>
    /// <param name="result">飞行结束的真实原因。</param>
    /// <param name="age">飞行结束后经过的世界秒数。</param>
    /// <param name="stoppedAt">矛尖真正停止的时点，用来冻结已展开的尺寸。</param>
    internal void Settle(Vector3 tip, Vector3 contact, Vector3 axis, End result, float age, float stoppedAt)
    {
        Place(tip);
        float fade = 1f - SmoothStep(0f, 1f, age / .19f);
        bool impact = result != End.Open;
        Vector3 trailing = tip - axis * (age * (impact ? 1.4f : .4f));
        float grandFade = 1f - SmoothStep(0f, 1f, (age - .045f) / .145f);
        PaintGrand(impact ? contact : trailing, axis, stoppedAt, grandFade, age + .19f, impact ? age + .02f : 0f);
        PaintShadow(trailing, axis, SkySpearCast.BladeLength * fade, fade * .79f);
        PaintWind(back, trailing, axis, SkySpearCast.BladeLength * Lerp(.67f, 1f, fade),
            .4f + age * 5f, fade * .78f, .76f);
        if (impact)
        {
            Vector2 head = OnAir(contact);
            Vector2 direction = ScreenAxis(axis).normalized;
            Vector2 side = new(-direction.y, direction.x);
            float flare = 1f - SmoothStep(0f, 1f, age / .075f);
            PixelWorldCanvas layer = axis.y < -.16f ? back : front;
            if (flare > 0f)
            {
                layer.Poly(Rim, flare, head, head - direction * 5f + side * 3f, head - direction * 9f,
                    head - direction * 4f - side * 2f);
                layer.Poly(Pale, flare, head, head - direction * 4f + side * 1.6f, head - direction * 7f,
                    head - direction * 4f - side);
                layer.Box(head.x - 1f, head.y - 1f, 2f, 2f, Core, flare);
            }

            float spread = 2f + age * 31f;
            for (int index = -1; index <= 1; index += 2)
            {
                Vector2 fold = head - direction * (spread * .83f) + side * (index * spread);
                layer.Poly(Wind, fade * .81f, fold, fold - direction * 4f + side * (index * 1.5f),
                    fold - direction * 7f, fold - direction * 3f - side * (index * .8f));
            }
        }
        else PaintBlade(back, trailing, axis, SkySpearCast.BladeLength * fade, fade, fade * .76f, 0f);
        Publish();
    }

    /// <summary>掌前长出三片风脊。低翼滑过地面，高脊向上翻折，触身后沿各自的折线解体。</summary>
    /// <param name="point">真实矛尖或触点。</param><param name="axis">当前三维矛轴。</param>
    /// <param name="elapsed">本阵位已经生长的时间。</param><param name="strength">当前明暗与退场程度。</param>
    /// <param name="phase">连续的翼面翻动时钟。</param><param name="breakAge">触身后风脊断开的时钟，未接触时为零。</param>
    private void PaintGrand(Vector3 point, Vector3 axis, float elapsed, float strength, float phase, float breakAge)
    {
        if (grandAir == null) return;
        var forward = new Vector2(axis.x, axis.y).normalized;
        if (forward == Vector2.zero) forward = Vector2.right;
        Vector3 side = new(-forward.y, forward.x, 0f);
        float fullSpan = Min(GrandSpanLimit, (appearance.Target - 1f) * 5f);
        float growthTime = Min(appearance.Seconds, .115f);
        float growth = growthTime <= 0f ? 1f : InverseLerp(1f, appearance.Target, appearance.At(elapsed, growthTime));
        float span = fullSpan * Lerp(.49f, 1f, growth);
        float breaking = Clamp01(breakAge / .19f);
        Vector2 groundOrigin = SnapGrand((Vector2)point - forward * (span * .39f));
        Vector2 airOrigin = SnapGrand(groundOrigin + Vector2.up * (point.z + span * .10f));
        grandGround.Place(groundOrigin, false);
        grandAir.Place(airOrigin, false);
        grandGround.Clear();
        grandAir.Clear();

        // 先铺两条真实平面掠影。上抬的风脊另行投影，厚侧面保留树海上也看得出的暗轮廓。
        Vector3 Crest(float back, float across, float height) => point - (Vector3)forward * (back * span) +
            side * (across * span) + Vector3.forward * (height * span);
        Vector2 Air(Vector3 vertex) => GrandCenter + new Vector2(vertex.x - airOrigin.x,
            airOrigin.y - vertex.y - vertex.z) * GrandDensity;
        Vector2 Ground(Vector3 vertex) => GrandCenter + new Vector2(vertex.x - groundOrigin.x,
            groundOrigin.y - vertex.y) * GrandDensity;
        for (int wing = -1; wing <= 1; wing += 2)
        {
            float roll = Sin(phase * 18f + wing * 1.4f) * .055f;
            float spread = .14f * breaking;
            Vector3 head = Crest(.17f * breaking, wing * spread, .05f * breaking);
            Vector3 shoulder = Crest(.31f + .13f * breaking, wing * (.37f + roll + spread), .12f + roll);
            Vector3 hook = Crest(.66f + .16f * breaking, wing * (.40f + spread), .09f - roll);
            Vector3 tail = Crest(.91f + .12f * breaking, wing * (.24f + spread), -.035f);
            Vector3 keel = Crest(.43f + .15f * breaking, wing * (.09f + spread), -.04f);
            grandGround.Poly(Deep, strength * .63f, Ground(head), Ground(shoulder), Ground(hook), Ground(tail), Ground(keel));
            grandGround.Poly(Ice, strength * .67f, Ground(head), Ground(shoulder), Ground(hook),
                Ground(Vector3.Lerp(hook, keel, .18f)), Ground(Vector3.Lerp(shoulder, keel, .21f)));
            grandAir.Poly(Deep, strength * .94f, Air(head), Air(shoulder), Air(hook), Air(tail), Air(keel));
            grandAir.Poly(Blue, strength * .96f, Air(head), Air(shoulder), Air(hook), Air(Vector3.Lerp(tail, keel, .24f)), Air(keel));
            grandAir.Poly(Ice, strength, Air(head), Air(shoulder), Air(hook), Air(Vector3.Lerp(hook, keel, .22f)),
                Air(Vector3.Lerp(shoulder, keel, .26f)));
        }

        // 高脊有独立的峰、折口与暗腹，撞击后从实际触点往后剥开，前端先崩为窄碎片。
        Vector3 nose = Crest(.20f * breaking, .035f * breaking, .16f * breaking);
        Vector3 peak = Crest(.35f + .07f * breaking, -.06f, .43f + .11f * breaking);
        Vector3 notch = Crest(.63f + .09f * breaking, -.08f, .22f + .10f * breaking);
        Vector3 spur = Crest(.81f + .12f * breaking, .01f, .27f + .05f * breaking);
        Vector3 last = Crest(1f + .12f * breaking, .05f, .02f);
        Vector3 belly = Crest(.52f + .13f * breaking, .13f, -.13f - .04f * breaking);
        grandAir.Poly(Deep, strength, Air(nose), Air(peak), Air(notch), Air(spur), Air(last), Air(belly));
        grandAir.Poly(Blue, strength, Air(nose), Air(peak), Air(notch), Air(spur), Air(last), Air(belly),
            Air(Vector3.Lerp(belly, notch, .28f)));
        grandAir.Poly(Ice, strength, Air(nose), Air(peak), Air(notch), Air(Vector3.Lerp(last, belly, .53f)),
            Air(Vector3.Lerp(nose, belly, .63f)));
        grandAir.Poly(White, strength, Air(nose), Air(peak), Air(Vector3.Lerp(peak, notch, .50f)),
            Air(Vector3.Lerp(nose, belly, .33f)));
        for (int index = 0; index < 7; index++)
        {
            // 明暗相近的格纹跟着折面移动，断裂时各片再分别向外掉落。
            float run = index / 7f;
            float outward = (index % 2 == 0 ? -.1f : .15f) * (1f + breaking);
            Vector3 shard = Crest(.23f + run * .74f + .20f * breaking,
                outward + Sin(index * 3f + phase * 10f) * (.06f + .09f * breaking),
                .12f + run * .06f + breaking * (.28f - .07f * (index % 3)));
            Vector3 sweep = (Vector3)forward * (span * Lerp(.10f, .048f, breaking));
            Vector3 fall = side * (span * (.025f + .014f * (index % 3))) - Vector3.forward * (span * .045f);
            grandAir.Poly(index % 2 == 0 ? White : Ice, strength * .92f, Air(shard), Air(shard - sweep),
                Air(shard - sweep + fall), Air(shard + fall * .65f));
        }
        if (breakAge > 0f)
        {
            float flare = 1f - SmoothStep(0f, 1f, breakAge / .11f);
            Vector3 crown = Crest(.11f, .04f, .13f + .13f * breaking);
            grandAir.Poly(White, flare, Air(point), Air(crown), Air(Crest(.35f, 0f, .15f)), Air(Crest(.13f, .12f, -.045f)));
        }
        grandGround.Publish();
        grandAir.Publish();
    }

    /// <summary>让巨相的两张画布对齐世界像素。</summary>
    /// <param name="point">画布中心。</param>
    private static Vector2 SnapGrand(Vector2 point) =>
        new(Round(point.x * GrandDensity) / GrandDensity, Round(point.y * GrandDensity) / GrandDensity);

    /// <summary>尖端、厚肩、收腰连成实色轮廓，高光只在前半段露出。</summary>
    /// <param name="layer">真实遮挡关系所用的空气层。</param>
    /// <param name="tip">本帧真实矛尖。</param>
    /// <param name="axis">三维矛轴。</param>
    /// <param name="length">实际刃长或尚未成形的长度。</param>
    /// <param name="thickness">收势或消散导致的厚度变化。</param>
    /// <param name="opacity">刃芯透明度。</param>
    /// <param name="glint">锋面在出手一拍露出的亮芯。</param>
    private void PaintBlade(PixelWorldCanvas layer, Vector3 tip, Vector3 axis, float length,
        float thickness, float opacity, float glint)
    {
        Vector2 head = OnAir(tip);
        Vector2 travel = ScreenAxis(axis) * (Density * length);
        Vector2 side = new Vector2(-travel.y, travel.x).normalized *
            (Density * SkySpearCast.BladeRadius * thickness);
        Vector2 At(float backset, float spread) => head - travel * backset + side * spread;
        layer.Poly(Rim, opacity, At(0f, 0f), At(.32f, 1f), At(.68f, .81f), At(1f, -.06f),
            At(.63f, -.76f), At(.34f, -.91f));
        layer.Poly(Wind, opacity, At(.08f, 0f), At(.34f, .76f), At(.75f, .54f), At(.87f, -.08f),
            At(.57f, -.58f), At(.32f, -.67f));
        layer.Poly(Pale, opacity, At(.07f, -.05f), At(.37f, -.63f), At(.73f, -.30f),
            At(.46f, .21f), At(.30f, .55f));
        if (glint > 0f)
            layer.Poly(Core, opacity * glint, At(.06f, -.05f), At(.36f, -.37f), At(.55f, -.17f), At(.35f, .22f));
    }

    /// <summary>矛后两侧先鼓起再向内收，转到亮面时才铺出短浅边。</summary>
    /// <param name="layer">脱出的风片所在的空气层。</param>
    /// <param name="tip">真实矛尖。</param>
    /// <param name="axis">三维矛轴。</param>
    /// <param name="length">用来摆放风片的刃长。</param>
    /// <param name="phase">连续随时间变化的卷动相位。</param>
    /// <param name="opacity">风片透明度。</param>
    /// <param name="wings">风片展开的程度。</param>
    private void PaintWind(PixelWorldCanvas layer, Vector3 tip, Vector3 axis, float length,
        float phase, float opacity, float wings)
    {
        Vector2 head = OnAir(tip);
        Vector2 travel = ScreenAxis(axis) * (Density * length);
        Vector2 side = new(-travel.normalized.y, travel.normalized.x);
        for (int index = -1; index <= 1; index += 2)
        {
            float turn = Sin(phase * 4f + index * 1.12f);
            Vector2 open = side * (index * (2.4f + 3.2f * wings + turn * .9f));
            Vector2 start = head - travel * (.38f + turn * .07f) + open * .23f;
            Vector2 bend = head - travel * (.76f + turn * .08f) + open;
            Vector2 fork = head - travel * 1.12f + open * .87f;
            Vector2 tail = head - travel * (1.47f + index * .10f) + open * .38f;
            layer.Poly(Rim, opacity, start, bend + open * .19f, fork, tail,
                fork - open * .35f, bend - open * .38f);
            layer.Poly(turn > 0f ? Edge : Wind, opacity, start, bend + open * .09f, fork,
                bend - open * .24f);
        }
    }

    /// <summary>把矛芯的地面轴压成短暗斑，悬得越高影子越淡。</summary>
    /// <param name="tip">矛尖在地图中的真实位置和高度。</param>
    /// <param name="axis">风矛的三维方向。</param>
    /// <param name="length">当前可见刃长。</param>
    /// <param name="opacity">影子自身和画面的消退程度。</param>
    private void PaintShadow(Vector3 tip, Vector3 axis, float length, float opacity)
    {
        Vector2 head = Center + new Vector2(tip.x - groundCenter.x, groundCenter.y - tip.y) * Density;
        Vector2 travel = new Vector2(axis.x, -axis.y) * (Density * length);
        float alpha = opacity * Lerp(.55f, .23f, InverseLerp(.28f, 2f, tip.z));
        Vector2 centre = head - travel * .46f;
        if (travel.sqrMagnitude < 4f)
        {
            ground.Disc(centre, 2f, 1.25f, Shade, alpha);
            return;
        }
        Vector2 side = new Vector2(-travel.y, travel.x).normalized * 1.55f;
        ground.Poly(Shade, alpha, head, head - travel * .29f + side, head - travel * .73f + side * .72f,
            head - travel, head - travel * .72f - side * .65f, head - travel * .31f - side);
    }

    /// <summary>按原版屏幕方向抬高空中像素，保留原版以地图坐标画出的影子。</summary>
    /// <param name="point">当前矛尖的三维位置。</param>
    private void Place(Vector3 point)
    {
        groundCenter = Snap(point);
        airCenter = Snap(new Vector2(point.x, point.y + point.z));
        ground.Place(groundCenter, false);
        back.Place(airCenter, false);
        front.Place(airCenter, false);
        ground.Clear();
        back.Clear();
        front.Clear();
    }

    /// <summary>取空气层上的原版投影，纵向像素从上往下数。</summary>
    private Vector2 OnAir(Vector3 point) =>
        Center + new Vector2(point.x - airCenter.x, airCenter.y - point.y - point.z) * Density;

    /// <summary>取得矛轴的屏幕走向，正对镜头时保留少量锋厚。</summary>
    private static Vector2 ScreenAxis(Vector3 axis)
    {
        Vector2 screen = new(axis.x, -axis.y - axis.z);
        if (screen.sqrMagnitude >= .16f) return screen;
        return (screen.sqrMagnitude > .0001f ? screen.normalized : Vector2.down) * .4f;
    }

    /// <summary>让连续移动的像素画布对齐同一世界像素网格。</summary>
    private static Vector2 Snap(Vector2 point) => new(Round(point.x * Density) / Density, Round(point.y * Density) / Density);

    /// <summary>把完成的像素层交给原版相机。</summary>
    private void Publish()
    {
        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>施放退出时回收三张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
        grandGround?.Dispose();
        grandAir?.Dispose();
    }
}
