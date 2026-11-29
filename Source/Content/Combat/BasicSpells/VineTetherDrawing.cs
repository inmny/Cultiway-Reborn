using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以一条空中弯藤和短影表现出手、收紧和折回，人物仍由原版绘制。</summary>
internal sealed class VineTetherDrawing : IDisposable
{
    /// <summary>每格像素数、画布边长和藤身取样数。</summary>
    private const int Density = 12, Size = 144, Segments = 20;

    /// <summary>巨相在三十二格画布内最多长到六倍半。</summary>
    private const int GrandSize = 384;
    private const float GrandScaleLimit = 6.5f;

    /// <summary>藤身的深边、本色、向光面与接触瞬间的浅亮面。</summary>
    private const string Bark = "#1c3025", Shade = "#33533a", Green = "#608745", Light = "#94b458", Bright = "#d9e69a";

    /// <summary>短影在地面，藤身从人物背后经过，只有翻起的梢头盖在前面。</summary>
    private readonly PixelWorldCanvas ground, behind, front;

    /// <summary>巨相留出更宽的画布，容纳拱身和侧枝。</summary>
    private readonly int size;

    /// <summary>本帧共用的画布中心和藤身投影。</summary>
    private Vector2 centre;
    private readonly Vector2[] stem = new Vector2[Segments + 1];

    /// <summary>建立三张能独立参与原版排序的透明画布。</summary>
    /// <param name="root">本次施放的世界根。</param>
    /// <param name="grand">是否为侧枝和竖拱留出空间。</param>
    internal VineTetherDrawing(Transform root, bool grand)
    {
        size = grand ? GrandSize : Size;
        ground = new PixelWorldCanvas(root, "藤索 · 短影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        behind = new PixelWorldCanvas(root, "藤索 · 藤身", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        front = new PixelWorldCanvas(root, "藤索 · 藤尖", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>沿藤身错开长出三节分叉，地上的根影与抬高的叶肩分开绘制。</summary>
    /// <param name="hand">藤身起点。</param>
    /// <param name="head">藤身当前结束位置。</param>
    /// <param name="normal">地面上的藤身侧向。</param>
    /// <param name="canopy">当前枝冠的尺寸。</param>
    /// <param name="visible">收藤时的可见度。</param>
    private void PaintCanopy(Vector3 hand, Vector3 head, Vector2 normal, float canopy, float visible)
    {
        for (int index = 5; index <= 15; index += 5)
        {
            float along = index / (float)Segments;
            float spread = Mathf.Max(0f, canopy - along * .6f) * (1.12f - .28f * along);
            if (spread <= .03f) continue;

            Vector2 root = stem[index];
            Vector2 foot = Vector2.Lerp(hand, head, along);
            Vector2 tangent = ((Vector2)(head - hand)).normalized;
            float turn = index == 10 ? -1f : 1f;
            Vector2 side = normal * turn;
            Vector2 bend = foot + side * (spread * .42f) + tangent * (turn * spread * .46f);
            Vector2 end = foot + side * (spread * .68f) + tangent * (turn * spread * 1.22f);
            ground.Bar(Canvas(foot), Canvas(bend), 2f * spread, Bark, visible * .54f);
            ground.Bar(Canvas(bend), Canvas(end), spread, Bark, visible * .45f);
            ground.Disc(Canvas(bend), 3.2f * spread, 1.4f * spread, Shade, visible * .55f);

            Vector2 elbow = Canvas(bend + Vector2.up * (.63f * spread + .28f));
            Vector2 crest = Canvas(end + Vector2.up * (.49f * spread + .32f));
            float girth = 1.25f + 2.6f * spread;
            behind.Bar(root, elbow, girth, Bark, visible);
            behind.Bar(elbow, crest, girth * .62f, Bark, visible);
            behind.Bar(root + Vector2.down, elbow + Vector2.down, girth * .51f, Green, visible);
            behind.Bar(elbow + Vector2.down, crest, girth * .31f, Light, visible);

            Vector2 alongLeaf = (crest - elbow).normalized * (7.4f * spread);
            Vector2 acrossLeaf = new Vector2(-alongLeaf.y, alongLeaf.x) * .60f;
            behind.Poly(Bark, visible, elbow, crest + acrossLeaf, crest + alongLeaf, crest - acrossLeaf * .64f);
            behind.Poly(Green, visible, elbow, crest + acrossLeaf * .73f, crest + alongLeaf * .82f, crest);
            behind.Poly(Light, visible, crest - alongLeaf * .24f, crest + acrossLeaf * .47f,
                crest + alongLeaf * .72f, crest + alongLeaf * .15f);
            behind.Bar(elbow, crest + alongLeaf * .66f, Mathf.Max(.5f, spread * .38f), Light, visible);
        }
    }

    /// <summary>先求藤身和回卷轮廓，再分别画真实地面短影、实体藤身和触点余屑。</summary>
    /// <param name="hand">施术者掌前挂点及高度。</param>
    /// <param name="tip">当前实际藤尖或已经确认的回卷起点。</param>
    /// <param name="forward">甩出的世界方向，只在短到没有方向时补足。</param>
    /// <param name="charge">掌前抬藤的进度。</param>
    /// <param name="flight">甩出进度。</param>
    /// <param name="contactAge">真实触身以后过去的世界秒数，负值表示尚未触身。</param>
    /// <param name="contact">实际触点及高度。</param>
    /// <param name="recoil">回卷进度，负值表示尚未回卷。</param>
    /// <param name="scale">按这一拍的真实时钟增长的外观倍率。</param>
    internal void Draw(Vector3 hand, Vector3 tip, Vector2 forward, float charge, float flight,
        float contactAge, Vector3 contact, float recoil, float scale)
    {
        bool returning = recoil >= 0f;
        float fold = returning ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(recoil * 1.12f)) : 0f;
        float shrink = returning ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, 1f, recoil)) : 0f;
        Vector2 side = new(-forward.y, forward.x);
        Vector3 head = Vector3.Lerp(tip, hand, shrink) +
            (Vector3)(side * (.34f * fold)) + Vector3.forward * (.23f * fold);
        float visible = (returning ? 1f : Mathf.Lerp(.54f, 1f, charge)) * (1f - shrink);
        float taut = contactAge >= 0f ? Mathf.SmoothStep(0f, 1f, contactAge / .075f) : 0f;
        float swing = Mathf.Sin(Mathf.Clamp01(flight) * Mathf.PI);
        centre = ((Vector2)hand + (Vector2)head) * .5f;
        Open(ground);
        Open(behind);
        Open(front);

        Vector2 direction = (Vector2)(head - hand);
        float span = direction.magnitude;
        direction = span > .01f ? direction / span : forward;
        Vector2 normal = new(-direction.y, direction.x);
        float angle = Mathf.Lerp(1.4f, -.35f, Mathf.SmoothStep(0f, 1f, flight)) * (1f - taut) +
            (contactAge >= 0f ? -.15f : 0f) + fold * 2.65f;
        Vector2 nose = direction * Mathf.Cos(angle) + normal * Mathf.Sin(angle);
        float bow = Mathf.Min(.64f, span * .47f) * Mathf.Lerp(.56f + swing * .54f, .19f, taut);
        Vector3 shoulder = Vector3.Lerp(hand, head, .31f) - (Vector3)(normal * bow) +
            Vector3.forward * (.12f + .20f * swing) * visible;
        Vector3 neck = head - (Vector3)(nose * (Mathf.Min(.89f, span * .32f) + .22f * fold)) +
            Vector3.forward * (.06f + .15f * swing) * visible;

        float canopy = (Mathf.Min(scale, GrandScaleLimit) - 1f) * visible * Mathf.Clamp01(span * .48f);
        shoulder += (Vector3)(normal * (.38f * canopy)) + Vector3.forward * (.72f * canopy);
        neck -= (Vector3)(normal * (.28f * canopy));
        neck += Vector3.forward * (.86f * canopy);
        for (int index = 0; index <= Segments; index++)
        {
            float along = index / (float)Segments, back = 1f - along;
            Vector3 point = hand * (back * back * back) + shoulder * (3f * back * back * along) +
                neck * (3f * back * along * along) + head * (along * along * along);
            stem[index] = Project(point);
        }
        DrawShadow(head, nose, visible);
        if (canopy > .05f) PaintCanopy(hand, head, normal, canopy, visible);
        PaintStem(visible, 1f + .60f * canopy);
        Vector2 axis = (stem[Segments] - stem[Segments - 1]).normalized;
        if (axis == Vector2.zero) axis = new Vector2(nose.x, -nose.y);
        float flash = contactAge >= 0f ? 1f - Mathf.Clamp01(contactAge / .105f) : 0f;
        DrawBud(stem[Segments], axis, visible, flash);
        if (contactAge >= 0f && contactAge < .20f) DrawContact(contact, forward, contactAge / .20f);

        ground.Publish();
        behind.Publish();
        front.Publish();
    }

    /// <summary>画深边，再在藤身朝光的一侧铺绿面，贴身后的细颈先绷直。</summary>
    /// <param name="visible">当前收束后剩余的粗细和可见度。</param>
    /// <param name="girth">只加粗藤身，藤尖贴身位置仍由原术决定。</param>
    private void PaintStem(float visible, float girth)
    {
        for (int index = 1; index <= Segments; index++)
        {
            float along = index / (float)Segments;
            float half = Mathf.Lerp(.67f, 1.76f, Mathf.Sin(Mathf.PI * along * .75f)) *
                visible * Mathf.Lerp(girth, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, along)));
            Vector2 point = stem[index];
            behind.Bar(stem[index - 1], point, half, Bark, visible);
            if (half >= .9f) behind.Disc(point, half, half, Bark, visible);
        }

        for (int index = 1; index <= Segments; index++)
        {
            float along = index / (float)Segments;
            float width = Mathf.Lerp(girth, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, along)));
            Vector2 offset = Vector2.down * (.48f * visible * width);
            float half = Mathf.Lerp(.45f, 1.04f, along) * visible * width;
            behind.Bar(stem[index - 1] + offset, stem[index] + offset, half, index < 7 ? Shade : Green, visible);
        }

        if (visible < .55f) return;
        PaintLeaf(9, 1f, visible);
        PaintLeaf(15, -1f, visible);
    }

    /// <summary>在藤身两段不同的位置长出窄叶，随曲线局部转向。</summary>
    /// <param name="index">叶根所在的藤身取样点。</param>
    /// <param name="side">叶片在藤身的哪一侧。</param>
    /// <param name="visible">当前可见度，也是叶片尺度。</param>
    private void PaintLeaf(int index, float side, float visible)
    {
        Vector2 root = stem[index], tangent = (stem[index + 1] - stem[index - 1]).normalized;
        Vector2 normal = new Vector2(-tangent.y, tangent.x) * side;
        Vector2 edge = root - tangent * (1.9f * visible) + normal * (2.4f * visible);
        Vector2 end = root - tangent * (4.5f * visible) + normal * (3.6f * visible);
        behind.Poly(Shade, visible, root, edge + tangent, end, edge - normal * visible);
        behind.Bar(root, end, .5f * visible, Green, visible);
    }

    /// <summary>用尖头、实色暗面和错位亮面画出有厚度的卷梢。</summary>
    /// <param name="at">藤尖的实际屏幕投影。</param>
    /// <param name="axis">藤尖沿着最后一段藤身的方向。</param>
    /// <param name="visible">回卷时随长度消退的尺度和可见度。</param>
    /// <param name="flash">实际触身瞬间增加的亮度。</param>
    private void DrawBud(Vector2 at, Vector2 axis, float visible, float flash)
    {
        Vector2 side = new(-axis.y, axis.x);
        if (side.y > 0f) side = -side;
        Vector2 lead = axis * (VineTetherCast.TipRadius * Density * visible);
        Vector2 corner = side * (2.55f * visible);
        Vector2 tail = axis * (4.7f * visible);
        front.Poly(Bark, visible, at - tail, at - tail * .45f + corner, at + lead * .45f + corner * .82f,
            at + lead, at + lead * .40f - corner * .82f, at - tail * .50f - corner * .74f);
        front.Poly(Shade, visible, at - tail * .83f, at - tail * .37f + corner * .54f, at + lead * .75f,
            at + lead * .26f - corner * .62f, at - tail * .43f - corner * .46f);
        front.Poly(Green, visible, at - tail * .71f, at - tail * .39f + corner * .70f,
            at + lead * .31f + corner * .56f, at + lead * .82f, at + tail * .08f - corner * .24f);
        front.Poly(Light, visible, at - tail * .54f + corner * .29f, at - tail * .33f + corner * .67f,
            at + lead * .41f + corner * .43f, at + lead * .32f + corner * .12f);
        if (flash > 0f)
            front.Bar(at - tail * .22f + corner * .26f, at + lead * .71f, .66f, Bright, flash * visible);
    }

    /// <summary>只在翘起的藤尖下画贴地短影，高处影浅，落近地面时收紧。</summary>
    /// <param name="head">藤尖的世界位置和高度。</param>
    /// <param name="axis">藤尖的地面方向。</param>
    /// <param name="visible">回卷时剩下的可见度。</param>
    private void DrawShadow(Vector3 head, Vector2 axis, float visible)
    {
        Vector2 point = Canvas((Vector2)head), tail = Canvas((Vector2)head - axis * (.33f * visible));
        float alpha = Mathf.Lerp(.46f, .19f, Mathf.Clamp01(head.z)) * visible;
        ground.Bar(tail, point, 1.15f * visible, Bark, alpha);
        ground.Disc(point, 2.35f * visible, 1.18f * visible, Bark, alpha);
    }

    /// <summary>在真实接触点画两片短暂散开的叶屑。</summary>
    /// <param name="point">接触的世界位置及高度。</param>
    /// <param name="forward">甩出的方向。</param>
    /// <param name="age">叶屑由触点飞离的进度。</param>
    private void DrawContact(Vector3 point, Vector2 forward, float age)
    {
        Vector2 side = new(-forward.y, forward.x);
        for (int turn = -1; turn <= 1; turn += 2)
        {
            Vector3 leaf = point + (Vector3)((side * (turn * .32f) + forward * .13f) * age);
            leaf.z += (.23f + turn * .07f) * Mathf.Sin(Mathf.PI * age);
            Vector2 pixel = Project(leaf);
            front.Box(pixel.x, pixel.y, 1f, 1f, age < .28f ? Bright : Light, 1f - age);
        }
    }

    /// <summary>将画布放到实际两端之间并清空上一帧。</summary>
    /// <param name="layer">要开始绘制的画布。</param>
    private void Open(PixelWorldCanvas layer)
    {
        layer.Place(centre, false);
        layer.Clear();
    }

    /// <summary>把世界地面位置映到向下编号的像素行。</summary>
    /// <param name="point">实际地面位置。</param>
    private Vector2 Canvas(Vector2 point) =>
        new(size * .5f + (point.x - centre.x) * Density, size * .5f + (centre.y - point.y) * Density);

    /// <summary>体积随真实高度上移，地面短影仍留在原位置。</summary>
    /// <param name="point">地图位置及离地高度。</param>
    private Vector2 Project(Vector3 point) => Canvas((Vector2)point + Vector2.up * point.z);

    /// <summary>共同施放回收这一甩的画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        behind.Dispose();
        front.Dispose();
    }
}
