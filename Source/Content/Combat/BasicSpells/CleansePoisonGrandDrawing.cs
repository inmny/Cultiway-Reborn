using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CleansePoisonDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CleansePoisonCast
{
    /// <summary>巨相保留地面和高处各自的画层，按每格十像素画出折面。</summary>
    private const int GrandSize = 512, GrandDensity = 10;

    /// <summary>净息大折面的中间色和回气后翻出的暖边。</summary>
    private const string FoldFace = "#63CCC0", BreathEdge = "#F8EAB8";

    /// <summary>毒云的底、厚暗面与被净息推卷时露出的浅面。</summary>
    private const string CloudBase = "#292C26", CloudBody = "#51583A", CloudCrest = "#8B9351";

    /// <summary>巨相画布的像素中心。</summary>
    private static readonly Vector2 GrandCentre = Vector2.one * (GrandSize * .5f);

    /// <summary>脚下展纹和离地折幕。</summary>
    private PixelWorldCanvas grandGround, grandFold;

    /// <summary>在普通掌前净息之外，为折幕的地面与高度分别建立一层。</summary>
    private void CreateGrandDrawing()
    {
        grandGround = Own(new PixelWorldCanvas(Root, "涤毒 · 净息余辉", RenderSortingLayerNames.Objects_4, -65,
            GrandSize, GrandSize, GrandDensity));
        grandFold = Own(new PixelWorldCanvas(Root, "涤毒 · 反卷毒云", RenderSortingLayerNames.EffectsTop_5, 3,
            GrandSize, GrandSize, GrandDensity));
    }

    /// <summary>蓄势时从掌前长成，飞行时送往真实人物，清毒确认后才翻开毒壳。</summary>
    /// <param name="reachable">原来的受术者是否仍可触及。</param>
    private void DrawGrand(bool reachable)
    {
        grandGround.Clear();
        grandFold.Clear();
        float size = Mathf.Min(8f, appearance.At(time, appearance.Seconds));
        if (resolvedAt < 0f && reachable)
        {
            float gather = Mathf.SmoothStep(0f, 1f, time / GatherTime);
            float flight = releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / FlightTime);
            Vector3 anchor = Vector3.Lerp(hand, touch, flight);
            grandGround.Place(anchor, false);
            grandFold.Place(Project(anchor), false);
            DrawIncomingWash(size, gather, flight);
        }
        else if (removed > 0)
        {
            float age = Mathf.Clamp01((time - resolvedAt) / GrandAfter);
            grandGround.Place(recipientFoot, false);
            grandFold.Place(Project(touch), false);
            DrawClearedCloud(size, age);
            if (recovered > 0) DrawGrandBreath(size, age);
        }
        grandGround.Publish();
        grandFold.Publish();
    }

    /// <summary>掌前的小片净息在飞行中压成有实面的短浪，亮面朝真实触点。</summary>
    /// <param name="size">当前外观倍率。</param>
    /// <param name="gather">聚息进度。</param>
    /// <param name="flight">飞向受术者的进度。</param>
    private void DrawIncomingWash(float size, float gather, float flight)
    {
        float alpha = Mathf.InverseLerp(.01f, .28f, gather);
        if (alpha <= 0f) return;
        float gatheringSize = Mathf.Lerp(size, Mathf.Min(8f, appearance.Target), .45f * gather);
        float span = gatheringSize * GrandDensity * Mathf.Lerp(.25f, .94f, gather);
        float height = span * Mathf.Lerp(.72f, .42f, flight);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        grandGround.Disc(GrandCentre, span * .92f, span * .39f, Deep, alpha * .72f);
        Vector2 tail = GrandCentre - axis * (span * .77f);
        Vector2 lip = GrandCentre + axis * (span * .62f);
        Vector2 wing = side * (span * .67f);
        Vector2 crest = lip - Vector2.up * height;
        grandFold.Poly(Deep, alpha, tail, GrandCentre - wing, crest - wing * .75f,
            crest + wing * .75f, GrandCentre + wing);
        grandFold.Poly(Teal, alpha, tail, GrandCentre - wing, crest - wing * .75f, lip, GrandCentre + wing);
        grandFold.Poly(FoldFace, alpha, GrandCentre - wing * .66f, crest - wing * .65f,
            crest + wing * .64f, lip);
        grandFold.Bar(crest - wing * .53f, crest + wing * .53f, Mathf.Max(2f, span * .12f), Glass, alpha);
    }

    /// <summary>贴地净息沿来路和实际触点铺成一道宽幕，折脊先展宽再沉到云脚。</summary>
    /// <param name="span">此处巨相的像素尺度。</param>
    /// <param name="axis">净息抵达受术者的屏幕方向。</param>
    /// <param name="side">净息在地图上的横向。</param>
    /// <param name="age">相对于收尾时间的进度。</param>
    private void DrawPressureSheet(float span, Vector2 axis, Vector2 side, float age)
    {
        float spread = PixelMotion.EaseOut(Mathf.InverseLerp(0f, .56f, age));
        float press = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.46f, .81f, age));
        float alpha = Mathf.InverseLerp(0f, .14f, age) * (1f - Mathf.InverseLerp(.77f, .99f, age));
        if (alpha <= 0f) return;

        float reach = span * Mathf.Lerp(.52f, 2.7f, spread);
        float depth = span * Mathf.Lerp(.22f, .84f, spread);
        float height = span * Mathf.Lerp(.46f * spread, .015f, press);
        Vector2 front = GrandCentre + axis * (reach * .81f);
        Vector2 tail = GrandCentre - axis * (reach * .76f);
        Vector2 far = side * (depth * .81f);
        Vector2 near = side * depth;
        Vector2 bridge = GrandCentre + axis * (reach * .18f);
        grandGround.Poly(Deep, alpha * .88f, tail, GrandCentre - far, front - far * .46f,
            front, front + near * .50f, bridge + near, tail + near * .35f);
        grandGround.Poly(Teal, alpha * .91f, tail, GrandCentre - far * .68f,
            front, bridge + near * .82f, GrandCentre + near * .49f);

        Vector2 raised = Vector2.up * height;
        Vector2 lip = front - raised * .53f;
        Vector2 mid = bridge - raised;
        Vector2 shoulder = GrandCentre - far - raised * .68f;
        grandFold.Poly(Deep, alpha * .92f, tail, shoulder, mid, lip, front, bridge + near * .63f);
        grandFold.Poly(Teal, alpha, tail, shoulder, mid, lip, bridge + near * .36f, GrandCentre);
        grandFold.Poly(FoldFace, alpha * .95f, tail, shoulder, mid, lip,
            mid + near * .26f, GrandCentre - far * .44f);

        // 刻在宽幕里的短折面从触点向两头错时展开，收势时随表面一起压低。
        for (int index = 0; index < 7; index++)
        {
            float along = index / 6f;
            float visible = Mathf.InverseLerp(.10f + along * .22f, .22f + along * .22f, age);
            Vector2 foot = Vector2.Lerp(tail, front, along);
            Vector2 fold = foot - raised * (.28f + Mathf.Sin(along * Mathf.PI) * .52f);
            Vector2 edge = fold - side * (depth * (.20f + (index % 3) * .08f));
            grandFold.Poly(Glass, alpha * visible * .72f, foot, fold + axis * 6f, edge, edge - axis * 8f);
        }
    }

    /// <summary>每次确认清毒后，从真实触点先推出中股，再错时推出两侧，留下逐段退去的地面余辉。</summary>
    /// <param name="size">当前外观倍率。</param>
    /// <param name="age">相对于巨相收尾时间的进度。</param>
    private void DrawClearedCloud(float size, float age)
    {
        float span = size * GrandDensity;
        float residue = Mathf.InverseLerp(.12f, .40f, age) * (1f - Mathf.InverseLerp(.68f, .98f, age));
        grandGround.Disc(GrandCentre, span * .72f, span * .40f, Deep, residue * .78f);
        grandGround.Disc(GrandCentre, span * .56f, span * .29f, FoldFace, residue * .60f);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        DrawPressureSheet(span, axis, side, age);
        float swell = Mathf.SmoothStep(0f, 1f, age / .22f);
        float sink = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.46f, .75f, age));
        float body = swell * (1f - Mathf.InverseLerp(.68f, .93f, age));
        Vector2 front = GrandCentre + axis * (span * Mathf.Lerp(.26f, .82f, swell));
        Vector2 shoulder = front - Vector2.up * (span * .44f * sink);
        Vector2 wing = side * (span * swell * .83f);

        // 三股共用同一片相连的云腰，前沿抬升后再压回仍然可见的底面。
        grandFold.Poly(CloudBase, body, GrandCentre - wing * .70f, front - wing,
            shoulder - wing * .53f, shoulder + wing * .63f, front + wing, GrandCentre + wing * .76f);
        grandFold.Poly(CloudBody, body, GrandCentre, shoulder - wing * .53f,
            shoulder + wing * .63f, front + wing * .76f, front);
        float heading = Mathf.Atan2(axis.y, axis.x);
        for (int lane = -1; lane <= 1; lane++)
        {
            float delay = lane == 0 ? 0f : lane < 0 ? .12f : .22f;
            float progress = (age - delay) / (.9f - delay);
            if (progress < 0f || progress >= 1f) continue;
            float angle = heading + lane * .82f;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            DrawCloudRoll(direction, span * (lane == 0 ? 1.12f : .94f), progress);
        }
    }

    /// <summary>一道云浪由贴地暗面、抬高的云肩和被反推时露亮的接缝叠成。</summary>
    /// <param name="direction">从接触点向外的画面方向。</param>
    /// <param name="span">此股云浪的像素尺度。</param>
    /// <param name="progress">此股从触点翻出到散尽的进度。</param>
    private void DrawCloudRoll(Vector2 direction, float span, float progress)
    {
        Vector2 side = new(-direction.y, direction.x);
        float shove = PixelMotion.EaseOut(progress);
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .28f, progress));
        float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.44f, .77f, progress));
        float alpha = 1f - Mathf.InverseLerp(.76f, .99f, progress);
        float width = span * (.36f + .25f * lift + .10f * settle);
        float height = span * Mathf.Lerp(.17f + .70f * lift, .04f, settle);
        Vector2 foot = GrandCentre + direction * (span * Mathf.Lerp(.08f, .98f, shove));
        Vector2 roof = foot - Vector2.up * height;
        Vector2 root = GrandCentre + direction * (span * Mathf.Lerp(-.12f, .55f, shove));
        Vector2 spread = side * (width * .63f);
        Vector2 front = foot + direction * (span * .33f);
        Vector2 rear = foot - direction * (span * .38f);
        grandGround.Poly(Deep, alpha * .90f, root, rear - spread, front - spread, front + spread, rear + spread);
        grandGround.Poly(Teal, alpha * .88f, root, rear - spread * .65f, front, rear + spread * .65f);

        // 沿来向拉长云肩，三个错开的卷峰在尾部连回云腰。
        Vector2 backRoll = roof - direction * (span * .49f) - spread * .66f;
        Vector2 nearRoll = roof + direction * (span * .42f) + spread * .53f;
        Vector2 liftedRoll = Vector2.Lerp(backRoll, nearRoll, .57f) - Vector2.up * (height * .31f);
        grandFold.Poly(CloudBase, alpha, rear - spread, backRoll, liftedRoll, nearRoll, front + spread, front - spread);
        float belly = Mathf.Max(width * .20f, height * .44f);
        grandFold.Disc(backRoll, width * .62f, belly * .9f, CloudBase, alpha);
        grandFold.Disc(liftedRoll, width * .79f, belly, CloudBase, alpha);
        grandFold.Disc(nearRoll, width * .62f, belly * .83f, CloudBase, alpha);
        Vector2 face = Vector2.Lerp(nearRoll, liftedRoll, .43f) + Vector2.up * (belly * .18f);
        grandFold.Poly(CloudBody, alpha, backRoll, liftedRoll, nearRoll, front + spread * .75f, face,
            backRoll + Vector2.up * (belly * .45f));
        grandFold.Disc(face, width * .67f, belly * .54f, CloudBody, alpha);
        grandFold.Poly(CloudCrest, alpha, backRoll + direction * (span * .14f), liftedRoll + direction * (span * .19f),
            nearRoll, face, Vector2.Lerp(backRoll, liftedRoll, .47f) + Vector2.up * (height * .11f));

        // 由一条实心的青边把云面向上托卷，亮边到地面才散去。
        Vector2 seam = Vector2.Lerp(rear, roof, .53f);
        Vector2 seamLift = Vector2.up * (height * .24f);
        grandFold.Poly(Teal, alpha, rear - spread, seam - spread - seamLift, seam + spread * .90f - seamLift,
            rear + spread, root);
        grandFold.Poly(FoldFace, alpha, seam - spread - seamLift, seam - seamLift * 1.32f,
            seam + spread * .90f - seamLift, seam + spread * .48f,
            seam - seamLift * .50f, seam - spread * .72f);
    }

    /// <summary>确认补到体力时才有两道暖边从落点的两侧向上提合。</summary>
    /// <param name="size">当前外观倍率。</param>
    /// <param name="age">相对于巨相收尾时间的进度。</param>
    private void DrawGrandBreath(float size, float age)
    {
        float phase = Mathf.InverseLerp(.30f, .87f, age);
        float fade = Mathf.Sin(phase * Mathf.PI);
        if (fade <= .01f) return;
        float span = size * GrandDensity * Mathf.Lerp(.7f, .09f, phase);
        float lift = size * GrandDensity * Mathf.Lerp(.12f, 1.37f, phase);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 root = GrandCentre + Vector2.right * (span * side);
            Vector2 ridge = GrandCentre + new Vector2(span * side * .64f, -lift * .56f);
            Vector2 tip = GrandCentre + new Vector2(span * side * .24f, -lift);
            grandFold.Poly(Teal, fade, root, ridge + Vector2.right * (side * 7f), tip, ridge);
            grandFold.Bar(ridge, tip, 3.2f, BreathEdge, fade);
        }
    }
}
