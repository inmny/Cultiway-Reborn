using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameBreathCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用有实边的翻卷火舌、原版整身和断流后的余烬表现吐焰。</summary>
internal sealed class FlameBreathDrawing : IDisposable
{
    /// <summary>贴近原版人物的画布像素密度和尺寸。</summary>
    private const float Density = 12f;
    private const int CanvasSize = 152;
    private const int CrownSize = 480;
    private const float CrownDensity = 8f;

    /// <summary>短侧、长侧和中央火舌各自开始翻卷的时间和后续亮块的间隔。</summary>
    private static readonly (float Delay, float Interval)[] RollBeats =
        [(.026f, .067f), (.048f, .061f), (0f, .074f)];

    /// <summary>预警和背向人物的火在背层，近身接触的火星绘在前层。</summary>
    private PixelWorldCanvas back, front, flame;
    private PixelWorldCanvas crown;

    /// <summary>同时给贴地的预警、较高的火舌和余烬留出空间。</summary>
    private Vector2 canvasCenter;
    private Vector2 forward, side;
    private Vector3 mouth;
    private float wingSpread, contactScale;
    private readonly SpellAppearance appearance;
    private readonly long id;
    private readonly Func<Vector2, bool> allows;

    /// <summary>同一真实火舌的上、下两面投到画布后的坐标。</summary>
    private readonly Vector2[] upper = new Vector2[Middle.Length], lower = new Vector2[Middle.Length];

    /// <summary>建立原版画层，喷焰向屏幕深处时让人物遮住窄口。</summary>
    internal FlameBreathDrawing(Transform root, long id, SpellAppearance appearance, Func<Vector2, bool> allows)
    {
        this.id = id;
        this.appearance = appearance;
        this.allows = allows;
        back = new PixelWorldCanvas(root, "吐焰 · 背层", RenderSortingLayerNames.Objects_4, -96,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "吐焰 · 前层", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
        if (appearance.Target > 1f)
            crown = new PixelWorldCanvas(root, "吐焰 · 三折火冠", RenderSortingLayerNames.Objects_4, -97,
                CrownSize, CrownSize, CrownDensity);
    }

    internal void Place(Vector3 mouth, Vector3 foot, Vector2 axis, float spread, float scale)
    {
        this.mouth = mouth;
        forward = axis;
        side = new Vector2(-axis.y, axis.x);
        wingSpread = spread;
        contactScale = scale;
        canvasCenter = (Vector2)foot + Vector2.up * (mouth.z * .5f);
        back.Place(canvasCenter, false);
        front.Place(canvasCenter, false);
        flame = forward.y > .12f ? back : front;
        crown?.Place(canvasCenter, false);
    }

    /// <summary>原版整张身体贴图压低后收，向锁定方向前倾吐气，断流后回正。</summary>
    /// <param name="actor">正在画的原版人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool facingRight, float time)
    {
        if (renderer.sprite == null) return false;
        float tuck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, ReleaseAt, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseAt, .228f, time)));
        float lean = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.145f, .235f, time)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CoolAt, BodyUntil, time)));
        Vector2 shift = forward * (.22f * lean - .16f * tuck);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.14f * tuck - .028f * lean),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: facingRight);
        return true;
    }

    /// <summary>先画蓄势或真正有效的主体，再画脱落火屑与实际接触的细小火星。</summary>
    /// <param name="age">本次施放经过的世界秒数。</param>
    internal void Draw(float age, IReadOnlyList<(long Target, float Time, Vector3 Point)> sparks)
    {
        back.Clear();
        front.Clear();
        if (age < ReleaseAt) DrawPrepare(age);
        else if (age < .52f) DrawStream(age);

        if (age >= .353f && age < FinishAt) DrawCinders(age);
        foreach (var contact in sparks) DrawContact(contact, age);
        if (crown != null) DrawCrown(age);
        back.Publish();
        front.Publish();
    }

    private AbilityCapsule TongueAt(int index, float age) =>
        FlameBreathCast.TongueAt(index, age, mouth, forward, wingSpread, contactScale);

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        crown?.Dispose();
    }

    /// <summary>从真实舌尖向上掀起三道火冠。边沿先断成暗片，近地的热芯仍由原火舌绘制。</summary>
    private void DrawCrown(float age)
    {
        crown.Clear();
        if (age < ReleaseAt)
        {
            DrawCrownInhale(age);
            crown.Publish();
            return;
        }
        float growth = Mathf.Min(appearance.At(Mathf.Max(0f, age - ReleaseAt), appearance.Seconds) - 1f, 7f);
        float fall = Mathf.InverseLerp(CoolAt, FinishAt, age);
        for (int tongue = 0; tongue < Tongues.Length; tongue++)
        {
            float birth = ReleaseAt + RollBeats[tongue].Delay;
            float opened = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(birth, OpenAt, age));
            if (opened <= 0f) continue;

            AbilityPrism.Frame prism = TongueAt(tongue, Mathf.Min(age, CoolAt)).Prism.Pose;
            Vector3 tip = prism.Vertex(3);
            if (!allows(tip)) continue;
            float reach = growth * opened;
            Vector2 axis = ((Vector2)(tip - mouth)).normalized;
            Vector2 cross = new(-axis.y, axis.x);
            float bend = tongue == 0 ? -1f : tongue == 1 ? 1f : 0f;
            Vector3 ridge = tip + (Vector3)((axis * 1.55f + side * bend * .75f) * reach);
            Vector2 crest = CrownPixel(ridge + Vector3.forward * (reach * 1.65f));
            Vector2 basePoint = CrownPixel(mouth);
            for (int sheet = 0; sheet < 5; sheet++)
            {
                float from = (sheet - 2.5f) * .44f;
                float to = from + .46f;
                float tear = Mathf.InverseLerp(.24f + .07f * sheet, .84f + .038f * sheet, fall);
                if (tear >= 1f) continue;
                Vector3 shoulderOffset = (Vector3)cross * (reach * .46f);
                Vector2 root = Vector2.Lerp(basePoint, CrownPixel(tip), tear * .9f);
                Vector2 leftBase = CrownPixel(tip + shoulderOffset * from);
                Vector2 rightBase = CrownPixel(tip + shoulderOffset * to);
                Vector3 brim = ridge + Vector3.forward * (reach * 1.22f);
                Vector3 lipOffset = (Vector3)cross * (reach * 1.23f);
                Vector2 leftLip = CrownPixel(brim + lipOffset * from);
                Vector2 rightLip = CrownPixel(brim + lipOffset * to + Vector3.forward * (reach * .28f));
                Vector2 fold = Vector2.Lerp(Vector2.Lerp(leftLip, rightLip, .46f), crest, .23f);
                float opacity = opened * (1f - tear);
                crown.Poly("#70231e", opacity, root, leftBase, leftLip, fold, rightLip, rightBase);
                crown.Poly(fall < .34f ? "#d74c1d" : "#9c3020", opacity,
                    Vector2.Lerp(leftBase, leftLip, .38f + tear * .4f), leftLip, fold, rightLip,
                    Vector2.Lerp(rightBase, rightLip, .61f));
                if (fall < .48f)
                    crown.Poly("#ffb848", opacity, Vector2.Lerp(leftBase, leftLip, .68f), leftLip, fold,
                        Vector2.Lerp(rightLip, rightBase, .24f));
                if (sheet % 2 == 0 && fall < .24f)
                    crown.Poly("#ffe39a", opacity, leftLip, fold, Vector2.Lerp(fold, rightLip, .47f),
                        Vector2.Lerp(leftLip, leftBase, .12f));
            }

            Vector3 shoulder = Vector3.Lerp(prism.Vertex(2), prism.Vertex(4), .5f);
            for (int fold = 0; fold < 5; fold++)
            {
                float across = (fold - 2f) * .22f;
                float breakUp = Mathf.InverseLerp(.12f + fold * .08f, .85f + fold * .03f, fall);
                if (breakUp >= 1f) continue;
                float height = reach * (1f - breakUp) * (1f - Mathf.Abs(across) * .8f);
                if (height < .08f) continue;

                Vector3 root = Vector3.Lerp(shoulder, tip, .48f + fold * .11f) + (Vector3)(side * across * opened);
                Vector2 foldBase = CrownPixel(root + Vector3.forward * (breakUp * .7f));
                Vector3 lean = (Vector3)((forward * .24f + side * across * .82f) * height);
                Vector2 lip = CrownPixel(root + lean + Vector3.forward * height);
                Vector2 edge = new Vector2(side.x, -side.y) * (1.4f + opened * 2.1f);
                Vector2 foldLine = Vector2.Lerp(foldBase, lip, .54f);
                float opacity = 1f - breakUp;
                crown.Poly("#762420", opacity, foldBase - edge, foldLine - edge * 1.64f, lip,
                    foldLine + edge * 1.2f, foldBase + edge);
                crown.Poly(fall < .30f ? "#f37325" : "#a83224", opacity,
                    Vector2.Lerp(foldBase, lip, .26f), foldLine - edge * .93f, lip,
                    Vector2.Lerp(lip, foldLine + edge, .63f));
                if (fold % 2 == 0 && fall < .48f)
                    crown.Poly("#ffd675", opacity, Vector2.Lerp(foldBase, lip, .45f),
                        foldLine - edge * .45f, lip, Vector2.Lerp(foldLine, lip, .70f) + edge * .24f);
            }
        }
        crown.Publish();
    }

    /// <summary>蓄势时三缕短火从实际舌尖的方向收拢到人物口边。</summary>
    private void DrawCrownInhale(float age)
    {
        float gather = Mathf.InverseLerp(.015f, ReleaseAt, age);
        Vector2 root = CrownPixel(mouth);
        for (int tongue = 0; tongue < Tongues.Length; tongue++)
        {
            Vector3 tip = TongueAt(tongue, OpenAt).Prism.Pose.Vertex(3);
            if (!allows(tip)) continue;
            Vector2 end = CrownPixel(tip);
            Vector2 axis = (end - root).normalized;
            Vector2 edge = new Vector2(-axis.y, axis.x) * Mathf.Lerp(3.2f, .75f, gather);
            Vector2 head = Vector2.Lerp(end, root, gather);
            Vector2 tail = Vector2.Lerp(end, root, Mathf.Max(0f, gather - .36f));
            Vector2 belly = Vector2.Lerp(head, tail, .58f);
            crown.Poly("#a84122", .8f, head, belly - edge, tail, belly + edge);
            crown.Poly("#ffbc62", .86f, head, belly - edge * .39f, Vector2.Lerp(head, tail, .72f));
        }
    }

    /// <summary>火冠的独立画布与原喷口共用投影，给高处卷边留足空间。</summary>
    private Vector2 CrownPixel(Vector3 point)
    {
        Vector2 offset = new Vector2(point.x, point.y + point.z) - canvasCenter;
        return Vector2.one * (CrownSize * .5f) + new Vector2(offset.x, -offset.y) * CrownDensity;
    }

    /// <summary>蓄势时在三个真实最远舌尖的落地位置给出短促的暗红提示。</summary>
    /// <param name="age">蓄势已经经过的时间。</param>
    private void DrawPrepare(float age)
    {
        float opacity = .62f * Mathf.InverseLerp(.03f, .115f, age);
        for (int index = 0; index < Tongues.Length; index++)
        {
            Vector2 tip = TongueAt(index, OpenAt).Prism.Pose.Vertex(3);
            if (!allows(tip)) continue;
            Vector2 mark = PixelAt(tip);
            Vector2 offset = new Vector2(side.x, -side.y) * (index == 2 ? 2.5f : 1.5f);
            back.Bar(mark - offset, mark + offset, 1f, "#512d29", opacity);
            back.Bar(mark - offset * .65f, mark + offset * .65f, .44f, "#d4754a", opacity);
        }
    }

    /// <summary>将接触判断用的真实上、下边界投到原版屏幕。</summary>
    /// <param name="index">要画的那条火舌。</param>
    /// <param name="age">画面对应的施放秒数。</param>
    private void ProjectTongue(int index, float age)
    {
        AbilityPrism.Frame prism = TongueAt(index, age).Prism.Pose;
        for (int vertex = 0; vertex < upper.Length; vertex++)
        {
            lower[vertex] = Project(prism.Vertex(vertex));
            upper[vertex] = Project(prism.Vertex(upper.Length + vertex));
        }
    }

    /// <summary>先把薄的红边放在背后，再依次画卷动的火片，最后从中央真实喷口点亮短芯。</summary>
    /// <param name="age">本次施放经过的世界秒数。</param>
    private void DrawStream(float age)
    {
        float shapeTime = Mathf.Min(age, CoolAt);
        float cooling = age < CoolAt ? 0f : Mathf.Lerp(.34f, 1f, Mathf.InverseLerp(CoolAt, .52f, age));
        if (age < CoolAt)
        {
            for (int index = 0; index < Tongues.Length; index++)
            {
                ProjectTongue(index, shapeTime);
                flame.Poly("#612222", .14f, lower);
                flame.Poly("#b33520", .11f, upper);
                DrawFlow(index, age);
            }
        }

        int seed = unchecked((int)id);
        for (int index = 0; index < Tongues.Length; index++)
        {
            ProjectTongue(index, shapeTime);
            var beat = RollBeats[index];
            for (int wave = 0; wave < 4; wave++)
            {
                int sample = index * 4 + wave;
                float grain = PixelMotion.Noise(seed, sample + 41);
                float born = ReleaseAt + beat.Delay + wave * beat.Interval + .009f * grain;
                float progress = (age - born) / Mathf.Lerp(.138f, .188f, grain);
                if (progress <= 0f || progress >= 1f) continue;
                float turn = index != 2 || wave % 2 == 0 ? 1f : -1f;
                DrawRoll(progress, cooling, grain, turn);
            }
        }

        if (age < CoolAt) DrawJet(age);
    }

    /// <summary>在亮片底下连起橙红火流，局部收细露出地面，舌尖留出裂口。</summary>
    /// <param name="index">决定火流偏向和宽窄的火舌序号。</param>
    /// <param name="age">本次施放经过的世界秒数。</param>
    private void DrawFlow(int index, float age)
    {
        float phase = (age - ReleaseAt - RollBeats[index].Delay) * 44f;
        float sway = Mathf.Sin(phase) * .16f;
        float bow = Mathf.Sin(phase - 1.4f) * .12f;
        float fork = .81f + .13f * Mathf.Sin(phase - 2.6f);
        float width = index == 2 ? .35f : .28f;
        flame.Poly("#922b23", .92f,
            OnFace(0f, .28f), OnFace(.18f, .42f - width), OnFace(.35f, .36f + sway),
            OnFace(.51f, .54f - width + sway), OnFace(.73f, .41f + bow), OnFace(fork, .29f + bow),
            OnFace(fork - .07f, .56f), OnFace(fork + .08f, .67f + bow), OnFace(.64f, .70f + bow),
            OnFace(.46f, .52f + width + sway), OnFace(.34f, .61f + sway),
            OnFace(.20f, .43f + width), OnFace(0f, .72f));
        flame.Poly(index == 2 ? "#e65a24" : "#d44821", .94f,
            OnFace(.05f, .50f), OnFace(.23f, .40f), OnFace(.40f, .45f + sway),
            OnFace(.53f, .58f - width + sway), OnFace(fork - .06f, .46f + bow),
            OnFace(.61f, .55f + bow), OnFace(.49f, .46f + width + sway),
            OnFace(.33f, .53f + sway), OnFace(.21f, .64f));
    }

    /// <summary>每片火先鼓出橙黄的前沿，再向舌边翻过去，露出暗沟和撕开的短尾。</summary>
    /// <param name="progress">单片火从成形到散落的进度。</param>
    /// <param name="cooling">喷口断流后的退火进度。</param>
    /// <param name="grain">本片火固定的大小与热度变化。</param>
    /// <param name="turn">向哪侧舌边卷开。</param>
    private void DrawRoll(float progress, float cooling, float grain, float turn)
    {
        float peel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.26f, .82f, progress));
        float alpha = Mathf.InverseLerp(0f, .12f, progress) *
            (1f - Mathf.InverseLerp(.68f, 1f, progress)) * (1f - cooling);
        float head = Mathf.Lerp(.24f, Mathf.Lerp(.91f, 1f, grain), PixelMotion.EaseOut(progress));
        float length = Mathf.Lerp(.38f, .57f, grain) * Mathf.Lerp(1f, .42f, peel);
        float tail = Mathf.Max(head - length, cooling * .88f);
        if (tail >= head) return;

        float middle = .5f + turn * (.06f + .19f * peel);
        float width = Mathf.Lerp(.31f, .43f, grain) * Mathf.Lerp(1f, .51f, peel);
        float edge = middle + turn * width;
        float inside = middle - turn * width;
        float bend = Mathf.Lerp(tail, head, .57f);
        float tear = Mathf.Lerp(tail, head, Mathf.Lerp(.89f, .72f, peel));
        float heat = (1f - progress) * (1f - cooling * .85f);
        flame.Poly(heat > .42f ? "#be3320" : "#74221d", alpha,
            OnFace(tail, middle - turn * .12f), OnFace(Mathf.Lerp(tail, bend, .50f), inside),
            OnFace(bend, inside + turn * .04f), OnFace(head, middle + turn * .09f),
            OnFace(tear, middle + turn * .035f), OnFace(tear, edge), OnFace(bend, edge),
            OnFace(Mathf.Lerp(tail, bend, .42f), middle + turn * .06f));
        flame.Poly(heat > .64f ? "#ffab36" : heat > .34f ? "#ee6422" : "#a83720", alpha,
            OnFace(Mathf.Lerp(tail, bend, .36f), middle - turn * .10f),
            OnFace(bend, inside + turn * .08f), OnFace(Mathf.Lerp(bend, head, .89f), middle + turn * .08f),
            OnFace(tear, middle), OnFace(tear, Mathf.Lerp(middle, edge, .73f)),
            OnFace(bend, Mathf.Lerp(middle, edge, .52f)));

        float slit = Mathf.Lerp(bend, tear, .48f);
        flame.Poly(heat > .58f ? "#ffdf76" : "#e97930", alpha * Mathf.InverseLerp(.19f, .56f, heat),
            OnFace(Mathf.Lerp(tail, bend, .52f), middle - turn * .07f),
            OnFace(slit, middle - turn * .03f), OnFace(tear, middle + turn * .10f),
            OnFace(bend, middle + turn * .045f));
        if (peel > .16f)
            flame.Poly(heat > .36f ? "#c74b23" : "#48201d", alpha,
                OnFace(bend, edge), OnFace(tear, edge + turn * .045f),
                OnFace(Mathf.Lerp(tear, head, .70f), edge), OnFace(tear, edge - turn * .025f));
    }

    /// <summary>从实际喷口送出一束短亮芯，亮处随送气前移，尖端留给卷开的橙红火片。</summary>
    /// <param name="age">本次施放经过的世界秒数。</param>
    private void DrawJet(float age)
    {
        float pulse = .5f + .5f * Mathf.Sin((age - ReleaseAt) * 71f + .4f);
        float reach = Mathf.Lerp(.35f, .52f, pulse);
        Vector2 mouthTop = Vector2.Lerp(upper[0], upper[upper.Length - 1], .50f);
        Vector2 mouthBase = Vector2.Lerp(lower[0], lower[lower.Length - 1], .50f);
        Vector2 opening = Project(mouth);
        string core = pulse > .34f ? "#fff4c1" : "#ffd769";
        flame.Poly("#e65d24", .94f, mouthBase, mouthTop,
            OnFace(.21f, .20f), OnFace(reach, .41f), OnFace(reach * .67f, .70f), OnFace(.14f, .76f));
        flame.Poly("#ffb844", 1f, Vector2.Lerp(mouthBase, mouthTop, .24f), mouthTop,
            OnFace(.17f, .31f), OnFace(reach * .87f, .44f), OnFace(.19f, .66f));
        flame.Poly(core, 1f, Vector2.Lerp(mouthBase, mouthTop, .36f), mouthTop, OnFace(.13f, .41f),
            OnFace(reach * .59f, .47f), OnFace(.12f, .59f) + (mouthBase - mouthTop) * .24f);
        flame.Box(Mathf.Floor(opening.x), Mathf.Floor(opening.y), 1f, 1f, core);
    }

    /// <summary>在盖面两条真实边内取一个像素坐标，让材料色块贴合火舌。</summary>
    /// <param name="along">从根到尖的前伸比例。</param>
    /// <param name="across">从一侧边到另一侧边的比例。</param>
    private Vector2 OnFace(float along, float across)
    {
        int span = along < .36f ? 0 : along < .68f ? 1 : 2;
        float start = Middle[span].x, end = Middle[span + 1].x;
        float progress = Mathf.InverseLerp(start, end, along);
        int opposite = upper.Length - 1 - span;
        Vector2 edge = Vector2.Lerp(upper[span], upper[span + 1], progress);
        Vector2 other = Vector2.Lerp(upper[opposite], upper[opposite - 1], progress);
        return Vector2.Lerp(edge, other, across);
    }

    /// <summary>余烬从各自实际舌尖和舌边先后脱开，越飞越短、越暗。</summary>
    /// <param name="age">本次施放已经经过的秒数。</param>
    private void DrawCinders(float age)
    {
        int seed = unchecked((int)id);
        for (int index = 0; index < Tongues.Length * 3; index++)
        {
            int tongue = index % Tongues.Length, wave = index / Tongues.Length;
            float grain = PixelMotion.Noise(seed, index + 23);
            float born = .353f + wave * .038f + tongue * .012f + grain * .009f;
            float since = age - born;
            float progress = since / Mathf.Lerp(.128f, .215f, grain);
            if (progress < 0f || progress >= 1f) continue;

            AbilityPrism.Frame prism = TongueAt(tongue, Mathf.Min(born, CoolAt)).Prism.Pose;
            int shoulder = wave == 0 ? 4 : 2;
            Vector3 tip = prism.Vertex(upper.Length + 3);
            Vector3 start = Vector3.Lerp(prism.Vertex(upper.Length + shoulder), tip,
                Mathf.Lerp(.38f + wave * .10f, .72f + wave * .06f, grain));
            Vector3 point = Vector3.Lerp(start, tip, .82f * PixelMotion.EaseOut(progress)) +
                Vector3.forward * ((.48f - .37f * progress) * progress);
            Vector2 head = Project(point);
            Vector2 run = (Project(tip) - Project(start)).normalized;
            Vector2 normal = new(-run.y, run.x);
            float length = Mathf.Lerp(Mathf.Lerp(2.2f, 4.5f, grain), 1.05f, progress);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, 1f, progress));
            flame.Poly(progress < .27f ? "#9d3021" : "#48201e", alpha,
                head, head - run * .65f + normal * .85f,
                head - run * length, head - run * (.40f * length) - normal * .66f);
            if (wave != 0 && progress < .30f)
                flame.Bar(head - run * (length * .48f), head - run * .25f, .50f, "#ef842f", alpha);
        }
    }

    /// <summary>火星只从真实接触位置弹出，一小拍便退暗。</summary>
    /// <param name="contact">已经入队的人物、接触时刻与位置。</param>
    /// <param name="age">本次施放已经经过的秒数。</param>
    private void DrawContact((long Target, float Time, Vector3 Point) contact, float age)
    {
        float since = age - contact.Time;
        if (since < 0f || since >= .13f) return;
        Vector2 origin = Project(contact.Point);
        Vector2 along = new(forward.x, -forward.y);
        Vector2 across = new(-along.y, along.x);
        int seed = unchecked((int)(id + contact.Target));
        for (int index = 0; index < 4; index++)
        {
            float grain = PixelMotion.Noise(seed, index);
            float progress = since / Mathf.Lerp(.086f, .13f, grain);
            if (progress >= 1f) continue;
            Vector2 travel = along * Mathf.Lerp(2.2f, 5.5f, grain) + across * ((index - 1.5f) * 2.3f);
            Vector2 point = origin + travel * PixelMotion.EaseOut(progress) - Vector2.up * (progress * 2.3f);
            front.Bar(point - travel.normalized * Mathf.Lerp(2.1f, .82f, progress), point, .62f,
                progress < .29f ? "#ffdd86" : "#b34428", 1f - progress);
        }
    }

    /// <summary>让真实离地高度向原版屏幕上方投影。</summary>
    /// <param name="point">火舌或接触的世界位置。</param>
    private Vector2 Project(Vector3 point) => PixelAt(new Vector2(point.x, point.y + point.z));

    /// <summary>把地图位置换成从上往下计的整像素画布坐标。</summary>
    /// <param name="point">地面标记或投影后的世界位置。</param>
    private Vector2 PixelAt(Vector2 point)
    {
        Vector2 offset = (point - canvasCenter) * Density;
        return new Vector2(CanvasSize * .5f + offset.x, CanvasSize * .5f - offset.y);
    }
}
