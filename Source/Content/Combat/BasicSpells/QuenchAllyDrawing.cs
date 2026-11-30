using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.QuenchAllyCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed class QuenchAllyDrawing : IDisposable
{
    /// <summary>每格像素数、画布边长与画布中心。</summary>
    private const int Density = 12, Size = 104;
    private const float GrandScaleLimit = 8f;
    private Vector2 middle;

    /// <summary>水体的暗缘、本色、透亮面和一闪即退的白沫。</summary>
    private const string Deep = "#234C63", Water = "#3A87A5", ClearWater = "#77C5CF", Foam = "#E1FBF2";

    /// <summary>身后的水面和水束，与少量经过人物近侧的水片分开画。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly SpellAppearance appearance;
    private readonly int seed;
    private Vector3 sourceFoot, hand, foot;
    private Vector2 incoming;
    private float recipientHeight, time;
    private Func<float, Vector3> route;

    /// <summary>建立与本次施放同时回收的画层。</summary>
    internal QuenchAllyDrawing(Transform root, int seed, SpellAppearance appearance = default)
    {
        this.seed = seed;
        this.appearance = appearance;
        int canvasSize = appearance.Target > 1f
            ? Mathf.CeilToInt(Size + Density * Min(appearance.Target, GrandScaleLimit) * 3.65f)
            : Size;
        middle = Vector2.one * (canvasSize * .5f);
        back = new PixelWorldCanvas(root, "凉泉 · 身后水面", RenderSortingLayerNames.Objects_4, -62,
            canvasSize, canvasSize, Density);
        front = new PixelWorldCanvas(root, "凉泉 · 身前水沫", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSize, canvasSize, Density);
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }

    /// <summary>掌前聚成水珠，离手后拉成短束，随后在脚边翻落成扇。</summary>
    /// <param name="gather">聚水进度。</param>
    /// <param name="travel">离手后的行进比例，负值表示仍在聚水。</param>
    /// <param name="after">水到脚边后的世界秒数，负值表示还未抵达。</param>
    internal void Draw(Vector3 sourceFoot, Vector3 hand, Vector3 foot, Vector2 incoming, float recipientHeight,
        float time, float gather, float travel, float after, bool cooled, bool restored, Func<float, Vector3> route = null)
    {
        this.sourceFoot = sourceFoot;
        this.hand = hand;
        this.foot = foot;
        this.incoming = incoming;
        this.recipientHeight = recipientHeight;
        this.time = time;
        this.route = route;
        Vector2 centre = appearance.Target > 1f && after >= 0f
            ? Project(foot)
            : (Project(hand) + Project(foot)) * .5f;
        back.Place(centre, false);
        front.Place(centre, false);
        back.Clear();
        front.Clear();

        if (appearance.Target > 1f && after < 0f)
            DrawRaisedSpring(centre, travel);
        if (appearance.Target > 1f && after >= 0f && cooled)
            DrawSpringFall(centre, after);

        if (after >= 0f)
        {
            if (after < SplashTime) DrawSplash(centre, after);
            if (cooled) DrawSteam(centre, after);
            if (restored) DrawCoolingStream(centre, after);
        }
        else if (travel > .03f)
        {
            DrawJet(centre, travel);
        }
        else
        {
            Vector2 bead = PixelAt(hand, centre);
            PixelWorldCanvas layer = OnNearSide(hand, sourceFoot) ? front : back;
            float width = Lerp(1.15f, 2.4f, gather);
            layer.Disc(bead, width, width * .78f, Deep, .9f);
            layer.Disc(bead + new Vector2(0f, -.5f), width * .74f, width * .57f, ClearWater, .91f);
        }

        back.Publish();
        front.Publish();
    }

    private Vector3 WaterPoint(float progress) => route?.Invoke(progress) ?? QuenchAllyCast.WaterPoint(hand, foot, progress);

    /// <summary>水从持术者身旁抬起，以短泉为明亮前锋，让宽阔的水背沿同一来向跟进。</summary>
    /// <param name="centre">当前画布中心。</param>
    /// <param name="travel">水头行进比例，负值表示仍在聚水。</param>
    private void DrawRaisedSpring(Vector2 centre, float travel)
    {
        float growth = Min(appearance.At(time, appearance.Seconds), GrandScaleLimit);
        float head = Clamp01(travel);
        float tail = Max(0, head - .64f);
        Vector2 lateral = new(-incoming.y, incoming.x);
        float spread = Max(growth, Min(appearance.Target, GrandScaleLimit) * SmoothStep(0f, .83f, time / GatherTime));
        Vector3 root = Vector3.Lerp(sourceFoot, WaterPoint(tail), .58f);
        Vector3 waterHead = WaterPoint(head);
        Vector3 left = root + (Vector3)((lateral * .68f - incoming * .45f) * spread);
        Vector3 right = root + (Vector3)((-lateral * .58f - incoming * .34f) * spread);
        Vector3 shoulder = left + (Vector3)(incoming * (.28f * spread)) + Vector3.forward * (.52f * spread);
        Vector3 ridge = Vector3.Lerp(root, waterHead, .65f) + Vector3.forward * (.83f * spread * (1f - .44f * head));
        Vector3 fold = right + Vector3.forward * (.32f * spread);
        back.Poly(Deep, .96f, PixelAt(left, centre), PixelAt(shoulder, centre), PixelAt(ridge, centre),
            PixelAt(fold, centre), PixelAt(right, centre), PixelAt(waterHead, centre));
        back.Poly(Water, .96f, PixelAt(left, centre), PixelAt(shoulder, centre), PixelAt(ridge, centre),
            PixelAt(waterHead, centre), PixelAt(root, centre));
        back.Poly(ClearWater, .92f, PixelAt(shoulder, centre), PixelAt(ridge, centre),
            PixelAt(Vector3.Lerp(ridge, waterHead, .24f), centre), PixelAt(Vector3.Lerp(shoulder, root, .36f), centre));
        for (int crease = 1; crease <= 3; crease++)
        {
            float part = crease * .21f;
            Vector3 seam = Vector3.Lerp(shoulder, ridge, part);
            Vector3 pull = Vector3.Lerp(seam, waterHead, .42f + .3f * head);
            back.Bar(PixelAt(seam, centre), PixelAt(pull, centre), 1.8f, Foam, .56f);
        }
    }

    /// <summary>只在真实清火点铺开叉形水脚，从水脚抬出三叶弧面，再依次折回地面。</summary>
    /// <param name="centre">当前画布中心。</param>
    /// <param name="after">实际清火后经过的秒数。</param>
    private void DrawSpringFall(Vector2 centre, float after)
    {
        Vector2 lateral = new(-incoming.y, incoming.x);
        float growth = Min(appearance.At(time, appearance.Seconds), GrandScaleLimit);
        Vector2 basePoint = PixelAt(foot, centre);
        float sheet = SmoothStep(.35f, 1f, after / .29f) * (1f - SmoothStep(0f, 1f, (after - .67f) / .59f));
        Vector3 outerLeft = foot + (Vector3)((-incoming * .38f + lateral * 1.10f) * (growth * sheet));
        Vector3 outerRight = foot + (Vector3)((-incoming * .38f - lateral * 1.10f) * (growth * sheet));
        float runout = growth * sheet * Lerp(.93f, 1.68f, PixelMotion.EaseOut(after / .66f));
        Vector3 toe = foot + (Vector3)(incoming * runout);
        Vector2 leftPixel = PixelAt(outerLeft, centre), rightPixel = PixelAt(outerRight, centre), toePixel = PixelAt(toe, centre);
        back.Poly(Deep, .86f * sheet, leftPixel, Vector2.Lerp(leftPixel, toePixel, .64f), toePixel,
            Vector2.Lerp(rightPixel, toePixel, .64f), rightPixel, basePoint);
        back.Poly(Water, .81f * sheet, Vector2.Lerp(leftPixel, basePoint, .20f), toePixel,
            Vector2.Lerp(rightPixel, basePoint, .20f), basePoint);
        // 波顶压低后，水沫沿着落水方向跑过前方草地。每段的前沿和暗面一起前移。
        for (int ripple = 0; ripple < 3; ripple++)
        {
            float age = (after - .23f - ripple * .13f) / .65f;
            if (age <= 0f || age >= 1f) continue;
            float progress = PixelMotion.EaseOut(age);
            Vector3 centreFoam = foot + (Vector3)(incoming * (runout * Lerp(.17f, .96f, progress)));
            Vector3 side = (Vector3)lateral * (growth * sheet * (.44f - progress * .30f));
            Vector2 leftFoam = PixelAt(centreFoam + side, centre);
            Vector2 rightFoam = PixelAt(centreFoam - side, centre);
            Vector2 tipFoam = PixelAt(centreFoam + (Vector3)incoming * (growth * .10f * sheet), centre);
            float fade = Sin(PI * age) * sheet;
            back.Poly(ClearWater, .87f * fade, leftFoam, tipFoam, rightFoam,
                PixelAt(centreFoam - (Vector3)incoming * .42f, centre));
            back.Bar(leftFoam, tipFoam, 1.55f, Foam, fade);
        }
        for (int leaf = -1; leaf <= 1; leaf++)
        {
            float age = (after - (leaf + 1) * .075f) / 1.08f;
            if (age <= 0f || age >= 1f) continue;
            float width = growth * Lerp(.56f, 1.16f, PixelMotion.EaseOut(age));
            float height = growth * (.70f + (1 - Abs(leaf)) * .47f) * Sin(PI * Sqrt(age));
            float alpha = Min(age * 13f, 1f) * (1f - SmoothStep(0f, 1f, (age - .58f) / .42f));
            Vector3 edge = foot + (Vector3)((incoming * .78f + lateral * .82f * leaf) * width);
            Vector3 lip = edge + (Vector3)(incoming * (.22f * width)) + Vector3.forward * height;
            Vector3 cleft = Vector3.Lerp(foot, edge, .33f) + Vector3.forward * (height * .72f);
            Vector3 rim = edge - (Vector3)(lateral * (.42f * width));
            Vector2 edgePixel = PixelAt(edge, centre), lipPixel = PixelAt(lip, centre);
            Vector2 cleftPixel = PixelAt(cleft, centre), rimPixel = PixelAt(rim, centre);
            Vector2 returnLip = Vector2.Lerp(lipPixel, rimPixel, .40f);
            back.Poly(Deep, alpha, basePoint, cleftPixel, lipPixel, returnLip, rimPixel, edgePixel);
            back.Poly(Water, alpha, basePoint, cleftPixel, lipPixel, Vector2.Lerp(returnLip, edgePixel, .31f), rimPixel);
            back.Poly(ClearWater, alpha, cleftPixel, lipPixel, returnLip, Vector2.Lerp(cleftPixel, basePoint, .30f));
            Vector2 creaseStart = Vector2.Lerp(cleftPixel, basePoint, .32f);
            Vector2 creaseTip = Vector2.Lerp(lipPixel, edgePixel, .42f + .35f * age);
            back.Poly(ClearWater, .57f * alpha, creaseStart, creaseTip,
                Vector2.Lerp(creaseTip, rimPixel, .34f), Vector2.Lerp(creaseStart, rimPixel, .22f));
            front.Bar(Vector2.Lerp(cleftPixel, lipPixel, .52f), lipPixel, 2f, Foam, alpha);
            for (int bead = 0; bead < 3; bead++)
            {
                float along = (bead + 1f) * .2f;
                Vector2 tip = Vector2.Lerp(lipPixel, edgePixel, along);
                Vector2 foam = tip - new Vector2(incoming.x, -incoming.y) * ((bead + 1) * (1f - age) * 1.8f);
                back.Bar(foam, tip, .7f, ClearWater, alpha * .8f);
            }
        }
    }

    /// <summary>成功恢复生命后，两片水沿实际受术者的身侧上托，再折成短流向中间收束。</summary>
    /// <param name="centre">当前画布中心。</param>
    /// <param name="after">实际恢复生命后经过的世界秒数。</param>
    private void DrawCoolingStream(Vector2 centre, float after)
    {
        float progress = (after - .04f) / .30f;
        if (progress <= 0f || progress >= 1f) return;
        Vector2 basePoint = PixelAt(foot, centre);
        float lift = recipientHeight * Density * Lerp(.09f, .65f, progress);
        float spread = Lerp(5.5f, 1.7f, progress);
        float alpha = Sin(PI * progress);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 root = basePoint + new Vector2(side * (spread + 1f), -lift + 2f);
            Vector2 crest = basePoint + new Vector2(side * (spread + .4f), -lift - 1.4f);
            Vector2 tip = basePoint + new Vector2(side * (spread - 2f), -lift - 3f);
            front.Poly(Water, alpha, root, crest, tip, tip + new Vector2(side * 1f, 2f));
            front.Bar(crest, tip, .65f, Foam, alpha);
        }
    }

    /// <summary>从细尾到圆厚的水头画一小段弯曲水束，亮沫只随水头前进。</summary>
    /// <param name="centre">当前画布中心。</param>
    /// <param name="travel">水头当前行进比例。</param>
    private void DrawJet(Vector2 centre, float travel)
    {
        const int sections = 6;
        float head = Clamp01(travel);
        float tail = Max(0f, head - .43f);
        for (int section = 0; section < sections; section++)
        {
            float first = (float)section / sections;
            float next = (float)(section + 1) / sections;
            Vector3 start = WaterPoint(Lerp(tail, head, first));
            Vector3 end = WaterPoint(Lerp(tail, head, next));
            Vector2 from = PixelAt(start, centre), to = PixelAt(end, centre);
            Vector2 along = to - from;
            Vector2 side = along.sqrMagnitude > .001f ? new Vector2(-along.y, along.x).normalized : Vector2.up;
            Vector2 startRim = side * JetWidth(first, head);
            Vector2 endRim = side * JetWidth(next, head);
            Vector3 sample = (start + end) * .5f;
            PixelWorldCanvas layer = OnNearSide(sample, sourceFoot) || OnNearSide(sample, foot) ? front : back;
            layer.Poly(Deep, .96f, from + startRim, to + endRim, to - endRim, from - startRim);
            layer.Bar(from, to, JetWidth((first + next) * .5f, head) * .60f, Water);
            if (section >= 2)
                layer.Bar(from + startRim * .36f, to + endRim * .43f, .52f, ClearWater);

            if (section == sections - 1)
            {
                layer.Disc(to, 1.55f, 1.25f, Water, .95f);
                layer.Disc(to + side * .52f, .96f, .72f, Foam, .96f);
            }
        }
    }

    /// <summary>蓝色水腹先鼓起来，水头到了最前端再收圆。</summary>
    /// <param name="part">从水尾到水头的比例。</param>
    /// <param name="travel">当前行进比例。</param>
    private static float JetWidth(float part, float travel) =>
        Lerp(.7f, 1.5f, part) + 1.25f * Sin(part * PI) + .28f * Sin(part * 10f - travel * 14f);

    /// <summary>水在脚边压低，沿来向分出错开的扇沿，翻起的白边随后碎成水滴。</summary>
    /// <param name="centre">当前画布中心。</param>
    /// <param name="after">实际抵达后经过的世界秒数。</param>
    private void DrawSplash(Vector2 centre, float after)
    {
        Vector2 lateral = new(-incoming.y, incoming.x);
        float scale = Clamp(recipientHeight * .72f, .80f, 1.30f);
        float spread = Lerp(.36f, 1f, PixelMotion.EaseOut(after / .15f)) * scale;
        float fade = 1f - InverseLerp(.07f, .23f, after);
        float lip = .29f * Sin(PI * Sqrt(Clamp01(after / .16f)));
        Vector2 basePoint = PixelAt(foot, centre);
        Vector2 left = PixelAt(foot + (Vector3)((incoming * .36f - lateral * .67f) * spread), centre);
        Vector2 right = PixelAt(foot + (Vector3)((incoming * .62f + lateral * .53f) * spread), centre);
        Vector2 tip = PixelAt(foot + (Vector3)((incoming * .98f - lateral * .14f) * spread), centre);
        Vector2 notch = Vector2.Lerp(tip, basePoint, .21f);

        if (fade > 0f)
        {
            back.Poly(Deep, .82f * fade, basePoint, left, tip, notch, right);
            back.Poly(Water, .90f * fade, basePoint, Vector2.Lerp(basePoint, left, .92f),
                Vector2.Lerp(basePoint, tip, .88f), notch, Vector2.Lerp(basePoint, right, .87f));
        }

        float crest = 1f - InverseLerp(.035f, .13f, after);
        for (int lobe = 0; lobe < 2 && crest > 0f; lobe++)
        {
            Vector2 edge = lobe == 0 ? left : right;
            Vector2 raised = edge + Vector2.down * (lip * Density * (lobe == 0 ? 1f : .65f));
            PixelWorldCanvas layer = edge.y > basePoint.y + .5f ? front : back;
            layer.Poly(ClearWater, crest, Vector2.Lerp(basePoint, edge, .20f), edge, raised,
                Vector2.Lerp(tip, raised, .35f));
            layer.Bar(raised, Vector2.Lerp(tip, raised, .61f), .7f, Foam, crest);
        }

        for (int drop = 0; drop < 7; drop++)
        {
            float variant = PixelMotion.Noise(seed, drop);
            float age = (after - .025f - variant * .04f) / Lerp(.12f, .20f, variant);
            if (age <= 0f || age >= 1f) continue;

            float sideways = (drop - 3f + .5f * variant) / 3.5f;
            Vector2 offset = (incoming * Lerp(.52f, .95f, variant) + lateral * sideways * .81f) *
                (scale * Lerp(.24f, 1.22f, PixelMotion.EaseOut(age)));
            float lift = age * (1f - age) * Lerp(.64f, 1.34f, variant);
            Vector3 position = foot + (Vector3)offset + Vector3.forward * lift;
            Vector2 pixel = PixelAt(position, centre);
            PixelWorldCanvas layer = OnNearSide(position, foot) ? front : back;
            layer.Disc(pixel, Lerp(1.28f, .68f, age), Lerp(.96f, .58f, age), Deep, 1f - age);
            layer.Box(pixel.x, pixel.y - 1f, 1f, 1f, age < .32f ? Foam : ClearWater, 1f - age);
        }
    }

    /// <summary>实收后的两缕薄汽错开上浮，沿水的来向稍稍弯开。</summary>
    /// <param name="centre">当前画布中心。</param>
    /// <param name="after">实际熄火后经过的世界秒数。</param>
    private void DrawSteam(Vector2 centre, float after)
    {
        Vector2 drift = incoming * .34f;
        for (int wisp = 0; wisp < 2; wisp++)
        {
            float delay = .055f + wisp * .065f;
            float life = (after - delay) / (SteamTime - delay);
            if (life <= 0f || life >= 1f) continue;

            float alpha = SmoothStep(0f, .86f, life / .19f) * (1f - life);
            float lean = wisp == 0 ? 1f : -1f;
            Vector3 start = foot + (Vector3)(drift * life + Vector2.right * (lean * .17f)) +
                Vector3.forward * Lerp(.14f, .96f, life);
            Vector2 root = PixelAt(start, centre);
            Vector2 bend = root + new Vector2(lean * (1.1f + life), -2.4f);
            Vector2 tip = bend + new Vector2(-lean * 1.2f, -2.1f - 1.5f * life);
            back.Bar(root, bend, 1.18f, "#859FA8", alpha);
            back.Bar(bend, tip, .88f, "#C8DAD7", alpha);
            back.Bar(root + Vector2.right, bend, .57f, "#E6EEEA", alpha * .77f);
        }
    }

    /// <summary>只有从人物近侧经过的水片盖住衣摆，其余留在原版人物背后。</summary>
    /// <param name="point">水片的真实地图位置。</param>
    /// <param name="actorFoot">被遮挡人物的脚点。</param>
    private static bool OnNearSide(Vector3 point, Vector3 actorFoot)
    {
        Vector2 offset = (Vector2)(point - actorFoot);
        return offset.y < -.025f && offset.sqrMagnitude < .72f * .72f;
    }

    /// <summary>原版高度向屏幕上方抬起，地面来向保持原地图方向。</summary>
    /// <param name="point">地图坐标和离地高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>将原版投影换成向下计行的画布坐标。</summary>
    /// <param name="point">画面上实际取样的世界点。</param>
    /// <param name="centre">画布的投影中心。</param>
    private Vector2 PixelAt(Vector3 point, Vector2 centre)
    {
        Vector2 offset = Project(point) - centre;
        return middle + new Vector2(offset.x, -offset.y) * Density;
    }
}
