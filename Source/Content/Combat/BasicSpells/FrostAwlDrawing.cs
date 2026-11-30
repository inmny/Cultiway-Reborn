using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FrostAwlCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在单独的地面和空中画层绘制斜落、断面和低处余屑。</summary>
internal sealed class FrostAwlDrawing : IDisposable
{
    /// <summary>每格的绘画像素数和方形透明画布尺寸。</summary>
    private int Density => GrandCrystal ? 10 : 16;
    private int CanvasSize => GrandCrystal ? 384 : 224;
    private bool GrandCrystal => appearance.Target > 1f;
    private readonly SpellAppearance appearance;
    private readonly int seed;
    private Vector2 forward, side;
    private Vector3 impact, impactTip;
    private float pitch;
    private bool wallHit;

    /// <summary>锥体轮廓各面沿斜轴的深蓝、透蓝和亮冰色。</summary>
    private static readonly string[] RimColors =
        ["#244D82", "#123153", "#1D486E", "#58B9D6", "#3086B6", "#306397"];

    /// <summary>投影贴地；冰体、裂片和速带独立抬到实际可见高度。</summary>
    private readonly PixelWorldCanvas ground, ice;

    /// <summary>画布围绕短程施放的中点固定摆放。</summary>
    private readonly Vector2 canvasCentre;

    /// <summary>创建共用原版像素画层，并将画层纳入施放回收。</summary>
    internal FrostAwlDrawing(Transform root, int seed, Vector2 foot, Vector2 landing, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        canvasCentre = (landing + foot) * .5f + Vector2.up * (GrandCrystal ? 3.8f : .95f);
        ground = new PixelWorldCanvas(root, "霜锥地影", RenderSortingLayerNames.Objects_4, -108,
            CanvasSize, CanvasSize, Density);
        ice = new PixelWorldCanvas(root, "霜锥冰面", RenderSortingLayerNames.Objects_4, -58,
            CanvasSize, CanvasSize, Density);
        ground.Place(canvasCentre, false);
        ice.Place(canvasCentre, false);
    }

    /// <summary>先画地影和短速带，再以同一个锥体边界绘制冰面；接触后只留下真实触点的碎片。</summary>
    /// <param name="age">施放以来的世界秒数。</param>
    internal void Show(Vector3 tip, Vector2 direction, float lean, float shape, float age, float growth, float slip)
    {
        Face(direction, lean);
        ground.Clear();
        ice.Clear();
        float formed = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(growth));
        float size = Mathf.Lerp(.14f, 1f, formed);
        tip.z -= .12f * (1f - formed);
        AbilityPrism.Frame pose = Crystal(tip, forward, pitch, shape, size).Pose;
        if (GrandCrystal || shape != 1f) DrawGrandShadow(pose, formed);
        else
        {
            Vector2 shadow = Project((Vector2)tip - forward * (.50f * size));
            ground.Disc(shadow, (3.4f + Mathf.Abs(forward.x) * 5.3f) * size,
                (2.1f + Mathf.Abs(forward.y) * 4.2f) * size, "#1A3647", Mathf.Max(0f, .30f - .06f * tip.z) * formed);
        }
        if (slip > 0f) DrawSlip(tip, slip, shape + Mathf.Max(0f, shape - 1f) * .60f);
        DrawCrystal(pose, formed);
        if (GrandCrystal) DrawGrandRidges(pose, formed, age);
        ground.Publish();
        ice.Publish();
    }

    internal void Break(Vector3 tip, Vector3 point, Vector2 direction, float lean, bool wall, float age)
    {
        Face(direction, lean);
        impactTip = tip;
        impact = point;
        wallHit = wall;
        ground.Clear();
        ice.Clear();
        DrawBreak(age);
        ground.Publish();
        ice.Publish();
    }

    private void Face(Vector2 direction, float lean)
    {
        forward = direction;
        side = new Vector2(-forward.y, forward.x);
        pitch = lean;
    }

    /// <summary>用尾背两条短速带勾出运动方向，露出带间的原版地面。</summary>
    /// <param name="tip">当前锥尖的立体位置。</param>
    /// <param name="strength">速带在刚离手时的展开程度。</param>
    private void DrawSlip(Vector3 tip, float strength, float length)
    {
        Vector3 back = -(Vector3)forward + Vector3.forward * pitch;
        Vector3 tail = tip + back * (1.02f * length);
        Vector2 outer = Project(tail + (Vector3)side * .16f);
        Vector2 inner = Project(tail - (Vector3)side * .13f + Vector3.forward * .09f);
        ice.Bar(outer, Project(tail + back * (.54f * strength) + (Vector3)side * .18f),
            .6f, "#64C9EA", .69f * strength);
        ice.Bar(inner, Project(tail + back * (.27f * strength) - (Vector3)side * .15f + Vector3.forward * .09f),
            .48f, "#D1F6FF", .76f * strength);
    }

    /// <summary>用实体的平面投影画出晶体下方长而宽的暗影。</summary>
    private void DrawGrandShadow(AbilityPrism.Frame pose, float formed)
    {
        int far = Outline.Length;
        ground.Poly("#16314B", .55f * formed,
            Project((Vector2)pose.Vertex(0)), Project((Vector2)pose.Vertex(3)),
            Project((Vector2)pose.Vertex(3 + far)), Project((Vector2)pose.Vertex(far)));
    }

    /// <summary>晶棱沿实体上表面从尖端向后逐段长开，留下有厚度的亮面和暗侧。</summary>
    private void DrawGrandRidges(AbilityPrism.Frame pose, float formed, float age)
    {
        int far = Outline.Length;
        Vector3 point = (pose.Vertex(3) + pose.Vertex(3 + far)) * .5f;
        Vector3 crest = (pose.Vertex(4) + pose.Vertex(4 + far)) * .5f;
        Vector3 back = (pose.Vertex(5) + pose.Vertex(5 + far)) * .5f;
        Vector3 span = (pose.Vertex(4 + far) - pose.Vertex(4)) * .5f;
        float grown = appearance.At(age, appearance.Seconds) / appearance.Target;
        float reach = Mathf.Min(appearance.Target, 5f);
        // 先画远侧晶脊，再盖近侧，给画出实体接触的锥尖留一条亮边。
        for (int seam = -1; seam <= 1; seam++)
        {
            float open = formed * Mathf.SmoothStep(0f, 1f, grown - .12f * Mathf.Abs(seam));
            float row = seam * reach;
            float rise = reach * (seam == 0 ? 1.47f : .68f);
            Vector3 root = Vector3.Lerp(point, crest + span * row, .42f * open);
            Vector3 shoulder = Vector3.Lerp(point, crest + span * row, open);
            Vector3 heel = Vector3.Lerp(point, back + span * (row + .36f), open) -
                (Vector3)forward * (reach * (seam == 0 ? 1.86f : 1.54f) * open);
            Vector3 ridge = shoulder + (Vector3)(-forward * (reach * 1.03f) + side * (seam * 1.30f)) * open +
                Vector3.forward * (rise * open);
            Vector3 shoulderRidge = Vector3.Lerp(ridge, shoulder, .34f) + span * (.64f * open);
            ground.Poly("#295777", .49f * open, Project((Vector2)point), Project((Vector2)ridge),
                Project((Vector2)heel), Project((Vector2)shoulder));
            ice.Poly("#14365E", .95f, Project(root), Project(ridge), Project(heel), Project(shoulder));
            ice.Poly("#3D92BE", .96f, Project(root), Project(ridge), Project(shoulderRidge), Project(shoulder));
            ice.Poly("#91DEF3", .94f, Project(root), Project(ridge), Project(Vector3.Lerp(ridge, heel, .26f)));
            ice.Poly("#24628B", .88f, Project(heel), Project(Vector3.Lerp(heel, ridge, .73f)),
                Project(Vector3.Lerp(heel, shoulder, .58f)));
            ice.Bar(Project(root), Project(ridge), 1.4f, "#DCF9FF", .91f);
            ice.Bar(Project(Vector3.Lerp(heel, shoulder, .17f)), Project(shoulderRidge), 1.1f, "#609CB7", .91f);
            ice.Bar(Project(Vector3.Lerp(root, shoulder, .45f)), Project(shoulderRidge), 1.05f, "#73CBE6", .84f);
        }
    }

    /// <summary>只画朝向镜头的晶面，再在上棱留下窄的透冷边。</summary>
    /// <param name="pose">本帧实际用于接触的晶体边界。</param>
    /// <param name="formed">当前结晶程度，控制棱上亮色。</param>
    private void DrawCrystal(AbilityPrism.Frame pose, float formed)
    {
        int count = Outline.Length;
        Vector3 view = new(0f, -1f, 1f);
        Vector3 across = pose.Vertex(count) - pose.Vertex(0);
        int cap = Vector3.Dot(across, view) > 0f ? count : 0;
        var face = new Vector2[count];
        for (int index = 0; index < count; index++) face[index] = Project(pose.Vertex(cap + index));
        ice.Poly(cap == 0 ? "#1A3968" : "#234F84", 1f, face);

        for (int edge = 0; edge < count; edge++)
        {
            int next = (edge + 1) % count;
            Vector3 near = pose.Vertex(edge), nextNear = pose.Vertex(next);
            if (Vector3.Dot(Vector3.Cross(across, nextNear - near), view) <= 0f) continue;
            Vector2 first = Project(near), last = Project(nextNear);
            Vector2 firstFar = Project(pose.Vertex(edge + count)), lastFar = Project(pose.Vertex(next + count));
            ice.Poly(RimColors[edge], 1f, first, firstFar, lastFar, last);
            if (edge != 3) continue;
            Vector2 back = Vector2.Lerp(last, lastFar, .30f), tip = Vector2.Lerp(first, firstFar, .30f);
            ice.Bar(Vector2.Lerp(back, tip, .15f), Vector2.Lerp(back, tip, .85f), .56f, "#ACEDFC", .91f * formed);
            ice.Bar(Vector2.Lerp(last, lastFar, .48f), Vector2.Lerp(first, firstFar, .48f), .38f, "#358EB8", .78f);
        }

        if (Mathf.Abs(Vector3.Dot(across.normalized, view)) > .2f)
        {
            Vector2 throat = Vector2.Lerp(face[1], face[4], .65f);
            ice.Poly("#32699E", .80f, Vector2.Lerp(face[0], face[5], .62f), throat,
                Vector2.Lerp(face[3], face[4], .20f), Vector2.Lerp(face[2], face[4], .21f));
            ice.Bar(throat, Vector2.Lerp(face[3], face[4], .26f), .44f, "#85D6F1", .71f * formed);
        }
    }

    /// <summary>先在真实表面斜裂，再让少量带深色断面的冰片落低或从壁面弹回。</summary>
    /// <param name="age">首次触面后经过的世界秒数。</param>
    private void DrawBreak(float age)
    {
        float flash = Mathf.Clamp01(1f - age / .075f);
        Vector2 touch = Project(impact);
        Vector2 back = Project(impactTip - (Vector3)forward * .46f + Vector3.forward * (.46f * pitch)) - touch;
        Vector2 across = new Vector2(-back.y, back.x).normalized;
        if (flash > 0f)
        {
            ice.Poly("#65BDDE", flash, touch - across * 4f, touch + back * 1.22f,
                touch + across * 3f, touch - back * .3f);
            ice.Poly("#E6FAFF", flash, touch, touch + back * .73f + across * 1.1f,
                touch + back * .36f - across * 1.65f);
        }

        if (GrandCrystal) DrawGrandFracture(age);
        for (int index = 0; index < 9; index++)
        {
            float seed = PixelMotion.Noise(this.seed, index * 5);
            float life = Mathf.Lerp(.24f, .46f, PixelMotion.Noise(this.seed, index * 5 + 1));
            float local = age - .008f * (index % 3);
            if (local < 0f || local >= life) continue;

            bool chip = index < 4;
            float fade = 1f - Mathf.InverseLerp(life * .49f, life, local);
            float spread = Mathf.Lerp(-1f, 1f, (index + .5f) / 9f);
            float rear = chip ? .22f + index * .19f : .16f * seed;
            Vector3 from = Vector3.Lerp(impact, impactTip, .66f) -
                (Vector3)forward * rear + Vector3.forward * (rear * pitch);
            float drift = local * (1f - .71f * local / life);
            Vector2 at = (Vector2)from + (side * (spread * 4.3f) +
                forward * (wallHit ? -.95f - seed * 2.1f : seed * 2.9f - 1.45f)) * drift;
            float height = Mathf.Max(0f, from.z + .92f * local - 10.5f * local * local);
            Vector2 point = Project(new Vector3(at.x, at.y, height));
            ground.Disc(Project(at), chip ? 2.1f : 1.3f, 1.1f, "#233B55", fade * (.39f - .12f * Mathf.Clamp01(height)));
            if (!chip)
            {
                ice.Box(point.x, point.y, 1f, 1f, "#9FDDF6", fade * .86f);
                continue;
            }

            float turn = (spread * 2.6f + seed) + local * (6f + spread * 4f);
            Vector2 edge = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * Mathf.Lerp(2.1f, 4.8f, seed);
            Vector2 bevel = new Vector2(-edge.y, edge.x) * .48f;
            ice.Poly("#214574", fade, point - edge * .57f, point + bevel, point + edge, point - bevel * .66f);
            ice.Poly("#82D4EB", fade, point - edge * .57f, point + bevel, point + edge * .78f, point);
        }
    }

    /// <summary>大片从真实撞点和锥背向两侧散开，贴地后先收掉亮面，再回收暗碎边。</summary>
    private void DrawGrandFracture(float age)
    {
        for (int facet = 0; facet < 12; facet++)
        {
            float seed = PixelMotion.Noise(this.seed, 113 + facet);
            float local = age - .025f * (facet % 4);
            float life = .69f + .28f * seed;
            if (local < 0f || local >= life) continue;
            float rear = .22f + (facet % 4) * Mathf.Min(appearance.Target, 5f) * .52f;
            float rise = (facet % 4) * Mathf.Min(appearance.Target, 5f) * (.21f + .14f * seed);
            Vector3 from = Vector3.Lerp(impact, impactTip, .70f) -
                (Vector3)forward * (rear + rise * .34f) + Vector3.forward * (rear * pitch + rise);
            float spread = facet % 2 == 0 ? -1f : 1f;
            Vector2 at = (Vector2)from + side * (spread * local * (2.8f + 2.1f * seed)) -
                forward * (local * (wallHit ? 1.7f : .32f));
            float height = Mathf.Max(0f, from.z + local * (1.5f + seed) - 13f * local * local);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(life * .43f, life, local));
            Vector2 point = Project(new Vector3(at.x, at.y, height));
            Vector2 edge = new Vector2(1f, spread * (.8f - 2.5f * local)) * (5.6f + 10.4f * seed);
            Vector2 bevel = new Vector2(-edge.y, edge.x) * .41f;
            ground.Disc(Project(at), edge.magnitude, 2.5f, "#17344E", fade * .41f);
            ice.Poly("#214F77", fade, point - edge, point + bevel, point + edge, point - bevel);
            ice.Poly("#9BE7F3", fade, point - edge, point + bevel, point + edge * .67f);
        }
    }

    /// <summary>按原版显示把立体点投到画布，影子直接传零高度。</summary>
    /// <param name="point">地图平面加离地高度。</param>
    private Vector2 Project(Vector3 point) =>
        new(CanvasSize * .5f + (point.x - canvasCentre.x) * Density,
            CanvasSize * .5f - (point.y - canvasCentre.y + point.z) * Density);

    public void Dispose()
    {
        ground.Dispose();
        ice.Dispose();
    }
}
