using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画出飞行短珠和碰脚时先后展开的两片低烟，原版人物照常绘制。</summary>
internal sealed class SmokePearlDrawing : IDisposable
{
    /// <summary>每地块的像素数和两张局部画布的尺寸。</summary>
    private const int Density = 14, Size = 44;

    /// <summary>巨相沿用原像素密度，留出横展和竖起的空间。</summary>
    private const int CurtainSize = 592;

    /// <summary>墨黑轮廓、冷暗内面、翻起的冷灰面和小幅高光。</summary>
    private const string Ink = "#181824", Fold = "#30314A", Face = "#505777", Edge = "#7A8DA9", Glint = "#A5BCCB";

    /// <summary>画布中心以及人物前后的两层原版画布。</summary>
    private readonly Vector2 middle;
    private readonly PixelWorldCanvas back, near;
    private readonly bool curtain;
    private Vector2 veilForward;
    private bool liveScale;

    /// <summary>两层共用本次施放的寿命，近层只提交少量脚边的实色边。</summary>
    /// <param name="root">本次施放的原版画层父物件。</param>
    /// <param name="curtain">是否在各触点抬起多层烟幕。</param>
    /// <param name="veilDirection">整列烟幕共同铺展的地图方向。</param>
    internal SmokePearlDrawing(Transform root, bool curtain, Vector2 veilDirection)
    {
        this.curtain = curtain;
        veilForward = new Vector2(veilDirection.x, -veilDirection.y);
        int artworkSize = curtain ? CurtainSize : Size;
        middle = Vector2.one * (artworkSize * .5f);
        back = new PixelWorldCanvas(root, "烟珠 · 远烟", RenderSortingLayerNames.Objects_4, -108,
            artworkSize, artworkSize, Density);
        near = new PixelWorldCanvas(root, "烟珠 · 珠与近缘", RenderSortingLayerNames.EffectsTop_5, 1,
            artworkSize, artworkSize, Density);
    }

    /// <summary>按珠子最后走到的位置或实际受术的脚点绘制。</summary>
    /// <param name="position">当前珠心。</param>
    /// <param name="contact">确认的实际触点。</param>
    /// <param name="foot">碰触时受术者实际脚点。</param>
    /// <param name="direction">珠体的来向。</param>
    /// <param name="time">本次施放经过的世界秒数。</param>
    /// <param name="age">停飞后经过的秒数，负数表示仍在飞行。</param>
    /// <param name="applied">是否已施加真实隐匿。</param>
    /// <param name="size">这一拍真实增长到的外观倍率。</param>
    internal void Draw(Vector3 position, Vector3 contact, Vector3 foot, Vector2 direction, float time,
        float age, bool applied, float size, bool runtimeSize = false)
    {
        back.Clear();
        near.Clear();
        Vector2 forward = new(direction.x, -direction.y);
        liveScale = runtimeSize;
        if (runtimeSize) veilForward = forward;
        bool useCurtain = curtain || runtimeSize && size > 1f;
        if (applied)
        {
            if (useCurtain)
            {
                DrawVeil(foot, age, size);
                DrawCurtain(foot, forward, age, size);
            }
            DrawSplit(contact, foot, forward, age);
        }
        else
        {
            DrawPearl(position, forward, time, age);
            if (useCurtain && age < 0f)
                DrawStreamer(forward, time, size);
        }
        back.Publish();
        near.Publish();
    }

    /// <summary>让五处脚边翻起的烟共同向场地远端滚铺，落下时从远端逐段断开。</summary>
    /// <param name="foot">确认隐匿的真实脚点。</param>
    /// <param name="age">碰脚后经过的世界秒数。</param>
    /// <param name="size">当前外观倍率。</param>
    private void DrawVeil(Vector3 foot, float age, float size)
    {
        back.Place(Project(foot), false);
        float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, .74f, age));
        if (spread <= 0f) return;
        float span = liveScale ? size : Mathf.Min(size, 4.55f);
        Vector2 cross = new(-veilForward.y, veilForward.x);
        Vector2 full = veilForward * (55f * span * spread);
        for (int index = 0; index < 6; index++)
        {
            float along = index / 6f, next = (index + 1f) / 6f;
            float sink = Mathf.InverseLerp(.84f - along * .16f, 1.39f - along * .27f, age);
            if (sink >= 1f) continue;
            float alpha = spread * (1f - sink);
            float sway = Mathf.Sin(index * 1.72f + age * 5.3f);
            Vector2 start = middle + full * along;
            Vector2 tip = middle + full * next;
            Vector2 lobe = Vector2.Lerp(start, tip, .44f) + cross * (4.3f * sway);
            Vector2 lift = Vector2.up * ((21f + span * 5f + 6f * sway) * spread * (1f - sink * .86f));
            Vector2 edge = cross * ((7f + 2.7f * span - 3.8f * along) * Mathf.Lerp(1f, .44f, sink));
            back.Poly(Ink, .29f * alpha, start - edge * .45f, lobe - edge, tip - edge * .63f,
                tip + edge * .43f, lobe + edge * .74f, start + edge * .44f);
            back.Poly(Fold, .77f * alpha, start - lift * .26f, lobe - lift * .91f - edge * .39f,
                tip - lift * .55f, tip - lift * .13f + edge * .46f, lobe + edge * .51f, start + edge * .33f);
            back.Poly(Face, .74f * alpha, lobe - lift * .81f - edge * .39f,
                tip - lift * .55f, lobe - lift * .43f + edge * .28f, start - lift * .24f);
            back.Bar(lobe - lift * .78f - edge * .26f,
                Vector2.Lerp(lobe, tip, .80f) - lift * .59f, 1.15f, Edge, .57f * alpha);
        }
    }

    /// <summary>用一颗压扁的实色珠带出短卷尾，高光只沿翻向镜头的窄棱走。</summary>
    /// <param name="position">实际珠心和高度。</param>
    /// <param name="forward">屏幕上的飞行方向。</param>
    /// <param name="time">本次施放经过的世界秒数。</param>
    /// <param name="age">空收后的时间。</param>
    private void DrawPearl(Vector3 position, Vector2 forward, float time, float age)
    {
        float closing = Mathf.InverseLerp(0f, .14f, age);
        float fade = 1f - closing;
        float roll = Mathf.Sin(time * 19f);
        Vector2 along = forward * Mathf.Lerp(4.8f, 2f, closing);
        Vector2 cross = new Vector2(-forward.y, forward.x) * Mathf.Lerp(3f, .9f, closing);
        Vector2 cheek = middle + cross * (roll * .22f);
        back.Place(position, false);
        near.Place(Project(position), false);

        back.Disc(middle, 4f - closing, 1f, Ink, .27f * fade);
        near.Poly(Ink, fade, middle - along * 1.65f + cross * (.27f + .28f * roll),
            middle - along * .62f - cross * .68f, middle + along * .24f - cross,
            middle + along * .91f - cross * .52f, middle + along, middle + along * .63f + cross * .8f,
            middle - along * .16f + cross, middle - along * .77f + cross * .56f);
        near.Poly(Fold, fade, cheek - along * .87f + cross * .24f, cheek - along * .18f - cross * .65f,
            cheek + along * .51f - cross * .68f, cheek + along * .88f, cheek + along * .48f + cross * .54f,
            cheek - along * .23f + cross * .54f);
        near.Poly(Face, fade, cheek - along * .39f, cheek + along * .08f - cross * .58f,
            cheek + along * .56f - cross * .48f, cheek + along * .78f, cheek + along * .22f + cross * .13f);
        if (age < 0f)
            near.Bar(cheek + along * .16f - cross * .43f, cheek + along * .54f - cross * .33f, .55f, Edge);
    }

    /// <summary>从实际碰触处裂开，远烟先折下，近侧墨缘稍后沿脚前摊薄。</summary>
    /// <param name="contact">珠子真正碰到受术者的位置。</param>
    /// <param name="foot">碰触时实际脚点。</param>
    /// <param name="forward">来向在屏幕上的投影。</param>
    /// <param name="age">实际接触后的时间。</param>
    private void DrawSplit(Vector3 contact, Vector3 foot, Vector2 forward, float age)
    {
        Vector2 centre = Project(foot);
        back.Place(centre, false);
        near.Place(centre, false);
        Vector2 touched = Project(contact) - centre;
        Vector2 seam = middle + new Vector2(touched.x, -touched.y) * Density;
        Vector2 root = Vector2.Lerp(seam, middle, Mathf.InverseLerp(0f, .08f, age));
        float side = forward.x < -.08f ? -1f : 1f;
        float snap = 1f - Mathf.InverseLerp(.025f, .09f, age);
        back.Disc(middle + new Vector2(side, 1.15f), 4f + 6f * Mathf.InverseLerp(0f, .135f, age), 2f,
            Ink, .46f * (1f - Mathf.InverseLerp(.14f, .40f, age)));
        if (snap > 0f)
        {
            near.Poly(Ink, snap, seam - new Vector2(2.9f * side, .9f), seam + new Vector2(.6f * side, -1.6f),
                seam + new Vector2(3.2f * side, .6f), seam + new Vector2(.7f * side, 1.55f));
            near.Bar(seam - forward * 1.5f, seam + forward * 1.15f, .55f, Glint, snap);
        }

        DrawWing(back, root + new Vector2(0f, -.3f), side, age, 12f, 4.6f, .18f + forward.y * .14f);
        DrawWing(near, Vector2.Lerp(new Vector2(root.x, middle.y + 1.7f), middle + new Vector2(0f, 2.25f),
            Mathf.InverseLerp(.03f, .11f, age)), -side, age - .029f, 9f, 1.6f, -.09f);
    }

    /// <summary>从实际行进的珠身后抻出两缕错开的实色烟帛，保持珠头清楚。</summary>
    /// <param name="forward">珠子的实际画面来向。</param>
    /// <param name="time">自离手起经过的世界秒数。</param>
    /// <param name="size">当前外观倍率。</param>
    private void DrawStreamer(Vector2 forward, float time, float size)
    {
        float formed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .15f, time));
        Vector2 cross = new(-forward.y, forward.x);
        float length = Mathf.Min(46f, 105f * time);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 bend = cross * side * ((5f + 3f * Mathf.Sin(time * 18f + side)) * Mathf.Min(size, 2.5f));
            Vector2 tip = middle - forward * length + bend * .65f;
            Vector2 waist = middle - forward * (length * .53f) + bend;
            Vector2 shoulder = middle - forward * (length * .24f) + bend * .42f;
            near.Poly(Ink, .94f * formed, middle - forward * 2f, shoulder - bend * .19f,
                waist - bend * .43f, tip, waist + bend * .48f, shoulder + bend * .35f);
            near.Poly(Face, .91f * formed, shoulder, waist - bend * .31f, tip, waist + bend * .21f);
            near.Bar(shoulder, waist - bend * .16f, 1.28f, Edge, .84f * formed);
        }
    }

    /// <summary>沿真实脚点向两侧折出贴地燕尾，再让各道背烟错时翻高，落回脚边时分段散开。</summary>
    /// <param name="foot">确认隐匿的原版人物脚点。</param>
    /// <param name="forward">烟珠的实际画面来向。</param>
    /// <param name="age">碰脚后经过的世界秒数。</param>
    /// <param name="size">当前外观倍率。</param>
    private void DrawCurtain(Vector3 foot, Vector2 forward, float age, float size)
    {
        back.Place(Project(foot), false);
        near.Place(Project(foot), false);
        Vector2 cross = new(-forward.y, forward.x);
        float span = liveScale ? size : Mathf.Min(size, 5f);
        float breadth = 9f + 8f * span;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outwards = cross * side;
            for (int fold = 0; fold < 3; fold++)
            {
                float local = age - (.028f + side * .012f) - fold * .059f;
                if (local <= 0f) continue;
                float unfold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .31f, local));
                float fall = Mathf.InverseLerp(.46f, .99f, local);
                float fade = 1f - Mathf.InverseLerp(.53f, 1.02f, local);
                if (fade <= 0f) continue;

                Vector2 root = middle + outwards * (fold * breadth * .12f * unfold) +
                               forward * (1.5f - 4.7f * fold);
                Vector2 wing = outwards * (breadth * unfold * (1f - fold * .15f));
                Vector2 drift = forward * ((5f + span * (3.6f - .58f * fold)) * unfold);
                Vector2 groundTip = root + wing + drift * .85f;
                Vector2 lift = Vector2.up * ((8f + span * (9.5f - 1.6f * fold)) * unfold * (1f - fall * .87f));
                Vector2 shoulder = root + wing * .21f - drift * .42f - lift * .57f;
                Vector2 crest = root + wing * (.40f + fall * .22f) + drift * (.66f + fall * .48f) - lift;
                Vector2 lip = root + wing * .74f + drift * (1.08f + fall * .29f) - lift * .71f;
                Vector2 curl = root + wing * .63f + drift * .67f - lift * .45f;
                back.Poly(Ink, .52f * fade, root - drift * .46f, root + wing * .45f - drift * .28f,
                    groundTip, root + wing * .68f + drift * 1.22f, root + drift * .55f);
                back.Poly(Ink, .96f * fade, root, shoulder, crest - lift * .09f, lip, curl, groundTip,
                    root + wing * .57f + drift * .68f);
                back.Poly(Fold, fade, root + wing * .13f, shoulder + lift * .17f, crest + lift * .13f,
                    lip - drift * .16f, curl - drift * .16f, groundTip - wing * .19f);
                back.Poly(Face, .98f * fade, shoulder + lift * .18f, crest + lift * .08f,
                    lip - drift * .18f, crest + lift * .31f, curl - drift * .29f);
                back.Bar(Vector2.Lerp(shoulder, crest, .68f) + lift * .13f,
                    Vector2.Lerp(crest, lip, .69f) + lift * .11f, 1.52f, Edge, fade);

                if (fold == 0)
                    near.Poly(Fold, .80f * fade, root + wing * .26f + drift * .15f,
                        groundTip, root + wing * .61f + drift * 1.08f, root + drift * .25f);
                if (local > .37f)
                {
                    Vector2 piece = lip + wing * (fall * .13f) + lift * (fall * .28f);
                    back.Bar(piece - drift * .20f, piece, 1.9f - fall, Face, fade);
                }
            }
        }
    }

    /// <summary>一片墨翼先翻出暗面，再沿来向拉开并从尖端散掉。</summary>
    /// <param name="canvas">翼片所属的远层或近层。</param>
    /// <param name="root">接触点滑到脚边后形成的根。</param>
    /// <param name="side">翼片向屏幕左侧或右侧展开。</param>
    /// <param name="age">该翼片打开后经过的秒数。</param>
    /// <param name="span">完全展开时的像素宽度。</param>
    /// <param name="height">翻起时的像素高度。</param>
    /// <param name="slope">翼尖沿地面偏斜的程度。</param>
    private static void DrawWing(PixelWorldCanvas canvas, Vector2 root, float side, float age, float span, float height, float slope)
    {
        if (age < 0f) return;
        float stretch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .16f, age));
        float sink = Mathf.InverseLerp(.09f, .27f, age);
        float fade = 1f - Mathf.InverseLerp(.20f, .37f, age);
        float lift = height * Mathf.Lerp(.72f, 1f, stretch) * Mathf.Lerp(1f, .33f, sink);
        Vector2 length = new Vector2(side, -slope) * Mathf.Lerp(3f, span, stretch);
        Vector2 knee = root + length * Mathf.Lerp(.31f, .63f, stretch) - Vector2.up * lift;
        Vector2 tip = root + length - Vector2.up * (lift * .37f);
        Vector2 lip = knee + Vector2.up * (lift * .50f) + length * .18f;
        canvas.Poly(Ink, fade, root - length * .12f, knee, tip, lip, tip + length * .13f + Vector2.up * .65f,
            root + length * .70f + Vector2.up * 1.2f, root + Vector2.up * 1.05f);
        canvas.Poly(Fold, fade, root + length * .08f, knee + Vector2.up * .48f, tip, lip,
            root + length * .56f + Vector2.up * .67f);
        if (sink < .68f)
            canvas.Poly(Face, fade, root + length * .18f, knee + Vector2.up * .55f,
                tip - length * .16f, lip - length * .19f);
        if (age < .115f)
            canvas.Bar(knee + Vector2.up * .65f, Vector2.Lerp(knee, tip, .60f) + Vector2.up * .4f, .52f, Edge, fade);
        if (age > .12f)
        {
            Vector2 fleck = tip + length * (.10f + sink * .20f) + Vector2.up * (.7f + sink);
            canvas.Box(fleck.x, fleck.y, 1.6f, 1f, Fold, fade * .8f);
        }
    }

    /// <summary>原版投影沿屏幕上方表现离地高度。</summary>
    /// <param name="point">包含实际高度的地图点。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>收回本次施放占用的两张临时画布。</summary>
    public void Dispose()
    {
        back.Dispose();
        near.Dispose();
    }
}
