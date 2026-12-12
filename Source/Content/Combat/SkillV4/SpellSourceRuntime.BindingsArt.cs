using System;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>寄印和借势共用逐口的起落、出手与余光。</summary>
internal sealed partial class SpellSourceRuntime
{
    /// <summary>先画承载物，再在真实出口补上原术的短闪。失效的印不再显示。</summary>
    /// <param name="c">本次施放的画布。</param>
    /// <param name="project">将世界位置投到画布。</param>
    /// <param name="unit">一格的像素数。</param>
    /// <param name="g">本阵的真实出口与术色。</param>
    /// <param name="now">施放以来经过的世界秒数。</param>
    /// <param name="rise">整阵起势进度。</param>
    /// <param name="fade">整阵收势进度。</param>
    private void DrawBindings(PixelWorldCanvas c, Func<Vector3, Vector2> project, float unit, Group g,
        float now, float rise, float fade)
    {
        var marks = g.Binding.Marks;
        for (int i = 0; i < marks.Count; i++)
        {
            var mark = marks[i];
            if (!mark.Valid || now < mark.Opened) continue;
            float age = now - mark.Opened;
            float since = now - mark.Pulse;
            float pulse = mark.Pulse < 0f || since < 0f ? 0f : 1f - SmoothStep(0f, 1f, since / .32f);
            float open = Max(pulse, Min(rise, PixelMotion.EaseOut(age / .26f)));
            float alpha = open * (1f - fade);
            if (alpha < .01f) continue;
            float phase = PixelMotion.Noise(unchecked((int)world.Id), i) * PI * 2f;
            Vector2 point = project(mark.Point);

            if (g.Source.Kind == SpellSourceKind.Imprint)
            {
                // 出口已在头顶时直接以它为印心，低处的出口只上移印身，留出人物。
                Vector2 centre = point - Vector2.up * (unit * Max(0f, 1.86f - mark.Point.z * WorldSpellBrush.HeightProjection));
                DrawImprint(c, centre, unit, g.Colors, age * 4f + phase, open, fade, pulse);
            }
            else if (g.Source.Kind == SpellSourceKind.Borrow)
            {
                Vector2 floor = project(new Vector3(mark.Point.x, mark.Point.y, 0f));
                bool native = string.IsNullOrEmpty(mark.Material);
                DrawBorrow(c, floor, unit * (.56f + .44f * open) * (1f - .30f * fade),
                    native ? g.Material : mark.Material, native ? g.Colors : Palette(mark.Material),
                    age * 4.5f + phase, alpha, pulse);
            }

            // 印身、地表可和实际出口有高度差，实发的亮芯始终跟着出口。
            if (pulse <= .01f) continue;
            float flash = alpha * pulse;
            float reach = unit * (.22f + since * 1.9f);
            Shard(c, point, Vector2.right * reach, Vector2.up * (.18f * unit * pulse), g.Colors.Face, flash);
            Shard(c, point, Vector2.up * reach * .79f, Vector2.right * (.105f * unit), g.Colors.Wisp, flash);
            c.Disc(point, unit * .14f, unit * .11f, g.Colors.Flash, flash);
        }
    }

    /// <summary>从印耳向两侧放出折带，再叠厚底、斜边和回折的篆文。</summary>
    /// <param name="c">画布。</param>
    /// <param name="centre">悬印中心。</param>
    /// <param name="unit">每格像素数。</param>
    /// <param name="ink">原术的颜色。</param>
    /// <param name="t">带有本印相位的摆动时间。</param>
    /// <param name="open">印面展开程度。</param>
    /// <param name="fade">收势进度。</param>
    /// <param name="pulse">实发余力。</param>
    private void DrawImprint(PixelWorldCanvas c, Vector2 centre, float unit, Ink ink, float t,
        float open, float fade, float pulse)
    {
        float a = open * (1f - fade);
        centre.y += unit * (.05f * Sin(t) + .07f * pulse - .24f * fade);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 knot = centre + new Vector2(side * .49f * open, -.10f) * unit;
            Vector2 fold = knot + new Vector2(side * (.31f + .10f * pulse), .09f * Sin(t + side)) * unit;
            Vector2 tail = fold + new Vector2(side * (.12f + .14f * Sin(t - 1f + side)),
                .51f + .18f * Cos(t + side) - .38f * pulse) * (unit * open);
            Vector2 hem = Vector2.right * (unit * side * .09f);
            BindingFace(c, knot, fold + hem, fold - hem + Vector2.up * unit * .16f,
                knot + Vector2.up * unit * .16f, ink.Belly, a);
            BindingFace(c, fold - hem, fold + hem, tail + hem * 1.4f, tail - hem, ink.Face, a);
            BindingFace(c, fold - hem, fold, tail - hem * .5f, tail - hem, ink.Ridge, a);
            Shard(c, tail, Vector2.up * unit * .13f, hem, ink.Wisp, a);
        }

        // 以一格十二像素刻印。整面共用像素原点，避免随人移动时笔画错位。
        float px = unit / 12f;
        float left = Round(centre.x - 8f * px);
        float top = Round(centre.y - 9f * px);
        float inset = Round(Max(1f - open, fade) * 5f * px);
        c.Box(left + inset, top + px, 16f * px - inset * 2f, 16f * px, "#171322", a);
        c.Box(left + px + inset, top + 2f * px, 14f * px - inset * 2f, 16f * px, ink.Deep, a);
        c.Box(left + px + inset, top, 14f * px - inset * 2f, 16f * px, ink.Face, a);
        c.Box(left + 2f * px + inset, top, 12f * px - inset * 2f, px, ink.Wisp, a);
        c.Box(left + 2f * px + inset, top + px, 12f * px - inset * 2f, 14f * px, ink.Deep, a);
        c.Box(left + 2f * px + inset, top + 2f * px, 12f * px - inset * 2f, 12f * px, "#191627", a * .81f);
        c.Box(left + 3f * px + inset, top + 15f * px, 10f * px - inset * 2f, px, ink.Ridge, a);
        if (inset > px) return;

        // 左爪右卩，亮纹下留一道阴刻。出手时印文一亮，两耳外张。
        foreach (var stroke in ImprintCuts)
        {
            float x = left + stroke.x * px, y = top + stroke.y * px;
            c.Box(x, y + px, stroke.width * px, stroke.height * px, ink.Belly, a);
            c.Box(x, y, stroke.width * px, stroke.height * px, pulse > .55f ? ink.Flash : ink.Wisp, a);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 gem = centre + new Vector2(side * (.63f + .37f * pulse), -.08f) * unit;
            Shard(c, gem, Vector2.up * unit * (.16f + pulse * .11f), Vector2.right * unit * .12f, ink.Ridge, a);
            c.Disc(gem, px, px, ink.Flash, a);
        }
    }

    /// <summary>十像素见方的篆刻，按横竖笔的起点和长宽排布。</summary>
    private static readonly (int x, int y, int width, int height)[] ImprintCuts =
    [
        (4, 3, 4, 1), (3, 4, 1, 7), (4, 6, 3, 1), (4, 10, 4, 1),
        (6, 8, 2, 1), (7, 9, 1, 1), (5, 11, 1, 2),
        (9, 3, 4, 1), (9, 4, 1, 9), (12, 4, 1, 7), (11, 10, 1, 1)
    ];

    /// <summary>复用切面缓冲，画有宽窄和转折的实色块。</summary>
    /// <param name="c">画布。</param>
    /// <param name="first">起边左端。</param>
    /// <param name="second">起边右端。</param>
    /// <param name="third">末边右端。</param>
    /// <param name="fourth">末边左端。</param>
    /// <param name="color">面色。</param>
    /// <param name="a">透明度。</param>
    private void BindingFace(PixelWorldCanvas c, Vector2 first, Vector2 second, Vector2 third, Vector2 fourth,
        string color, float a)
    {
        facet[0] = first;
        facet[1] = second;
        facet[2] = third;
        facet[3] = fourth;
        c.Poly(color, a, facet);
    }

    /// <summary>先压下地表的暗根，再让两侧的材料向出口翻起，留出中间的人物轮廓。</summary>
    /// <param name="c">画布。</param>
    /// <param name="p">地面支点。</param>
    /// <param name="r">展开后的半宽。</param>
    /// <param name="material">此处借到的材料。</param>
    /// <param name="ink">材料的颜色。</param>
    /// <param name="t">错开各口起伏的时间。</param>
    /// <param name="a">整口透明度。</param>
    /// <param name="pulse">实发余力。</param>
    private void DrawBorrow(PixelWorldCanvas c, Vector2 p, float r, string material, Ink ink, float t,
        float a, float pulse)
    {
        Paint(c, Mouth, p, r, r * .53f, ink.Deep, a * .86f, t * .4f);
        Paint(c, Mouth, p, r * .79f, r * .33f, ink.Belly, a, t);
        if (material is Water or Wind or Poison)
        {
            DrawEddy(c, p, r, ink, t, a, pulse);
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            float side = (i & 1) == 0 ? -1f : 1f;
            bool front = i >= 2;
            float beat = t * 1.6f + i * 2.37f;
            float swell = .5f + .5f * Sin(beat);
            Vector2 root = p + new Vector2(side * (front ? .43f : .70f), front ? .23f : -.12f) * r;
            float height = r * (front ? .35f : .78f) * (.72f + .36f * swell + pulse * .54f);
            Vector2 tip = root + new Vector2(side * r * (.14f + .12f * Cos(beat)), -height);
            Vector2 edge = Vector2.right * (side * r * (front ? .16f : .23f));
            switch (material)
            {
                case Fire:
                    // 火腰先侧卷，舌尖晚半拍跟上，露出较短的黄芯。
                    Vector2 waist = Vector2.Lerp(root, tip, .44f) + edge * Sin(beat + 1.2f);
                    tip += edge * Sin(beat - .5f);
                    BindingFace(c, root - edge, root + edge, waist + edge * .8f, waist - edge * .66f, ink.Face, a);
                    Vector2 curl = Vector2.Lerp(waist, tip, .58f) - edge * .40f;
                    BindingFace(c, waist - edge * .66f, waist + edge * .8f, tip, curl, ink.Ridge, a);
                    Shard(c, Vector2.Lerp(root, waist, .61f), (waist - root) * .71f, edge * .56f, ink.Wisp, a);
                    float ember = Repeat(beat / (2f * PI), 1f);
                    c.Disc(tip + new Vector2(side * .14f, -.43f) * (r * ember),
                        r * .07f, r * .12f, ink.Ridge, a * Sin(PI * ember));
                    break;
                case Lightning:
                    // 主叉在地缝扎根，折点按短拍跳变，亮芯沿内侧收尖。
                    float jump = Sin(Floor(beat * 1.55f) * 2.4f);
                    Vector2 joint = Vector2.Lerp(root, tip, .55f) + edge * jump;
                    Vector2 elbow = joint - edge * 1.45f + Vector2.up * (.08f * r);
                    tip += edge * jump;
                    BindingFace(c, root - edge * .60f, root + edge * .22f, joint + edge * .58f, joint - edge, ink.Face, a);
                    BindingFace(c, elbow - edge * .54f, joint, tip + edge * .22f, tip, ink.Ridge, a);
                    Shard(c, (root + joint) * .5f, (joint - root) * .57f, edge * .31f, ink.Wisp, a);
                    Shard(c, (joint + elbow) * .5f, (elbow - joint) * .68f, Vector2.up * r * .08f, ink.Wisp, a);
                    Shard(c, (elbow + tip) * .5f, (tip - elbow) * .55f, edge * .31f, ink.Flash, a);
                    Shard(c, joint + edge * .74f, edge * .94f - Vector2.up * r * .14f,
                        Vector2.up * r * .07f, ink.Wisp, a * (.45f + .55f * swell));
                    break;
                case Ice:
                case Metal:
                case Earth:
                    // 两面折光共用一条棱。岩块压低并截平顶部，冰晶保留尖顶。
                    Vector2 shoulder = Vector2.Lerp(root, tip, material == Earth ? .57f : .68f);
                    if (material == Earth) tip = shoulder + edge * .72f - Vector2.up * r * .06f;
                    Vector2 ridge = shoulder - edge * .18f + Vector2.up * r * .09f;
                    BindingFace(c, root - edge, root, tip, shoulder - edge, ink.Face, a);
                    BindingFace(c, root, root + edge, shoulder + edge * .73f, tip, ink.Belly, a);
                    BindingFace(c, shoulder - edge, ridge, shoulder + edge * .73f, tip, ink.Ridge, a);
                    Shard(c, (root + tip) * .5f, (tip - root) * .48f, edge * .23f, ink.Wisp, a);
                    break;
                default:
                    Vector2 axis = (tip - root) * .55f;
                    Vector2 mid = (root + tip) * .5f;
                    Shard(c, mid, axis, edge, ink.Face, a);
                    Shard(c, mid - edge * .21f, axis * .86f, edge * .54f, ink.Ridge, a);
                    Shard(c, mid + axis * .52f, axis * .55f, edge * .26f, ink.Wisp, a);
                    break;
            }
        }
        Paint(c, Curl, p + Vector2.up * r * .21f, r * .76f, r * .23f, ink.Ridge, a, t);
    }

    /// <summary>两股水从外沿拧向暗涡，浪头抛出水珠，浪尾逐渐收窄。</summary>
    /// <param name="c">画布。</param>
    /// <param name="p">涡心。</param>
    /// <param name="r">涡面半宽。</param>
    /// <param name="ink">水、风或毒液的颜色。</param>
    /// <param name="t">流动时间。</param>
    /// <param name="a">透明度。</param>
    /// <param name="pulse">实发余力。</param>
    private void DrawEddy(PixelWorldCanvas c, Vector2 p, float r, Ink ink, float t, float a, float pulse)
    {
        for (int side = 0; side < 2; side++)
        {
            float turn = t + side * PI;
            float lift = .13f + .10f * Sin(t * 1.7f + side * 2f) + .22f * pulse;
            // 沿同一条螺线画出厚水面与局部翻白的外缘。
            for (int layer = 0; layer < 2; layer++)
            {
                int count = small.Length / 2;
                for (int j = 0; j < count; j++)
                {
                    float u = (float)j / (count - 1);
                    Vector2 dir = Radial(turn + u * 2.95f, .40f);
                    float radius = .27f + .72f * u;
                    Vector2 crest = p + dir * (radius * r) - Vector2.up * (r * lift * u * u);
                    small[j] = crest;
                    small[small.Length - 1 - j] = crest - dir * (r * u * (layer == 0 ? .37f : .12f))
                        + Vector2.up * (r * u * (layer == 0 ? .17f : .025f));
                }
                c.Poly(layer == 0 ? ink.Face : ink.Ridge, a, small);
            }
            Vector2 head = small[small.Length / 2 - 1];
            Paint(c, Curl, head, .28f * r, .22f * r, ink.Wisp, a, turn);
            for (int j = 0; j < 2; j++)
            {
                float u = Repeat(t * .42f + side * .37f + j * .5f, 1f);
                Vector2 drop = p + Radial(turn + 2.95f - u, .40f) * (r * (1f + .33f * u));
                drop.y -= r * (lift + (1.35f + pulse + j * .40f) * u * (1f - u));
                c.Disc(drop, .081f * r, .122f * r, ink.Wisp, a * Sin(PI * u));
            }
        }
    }
}
