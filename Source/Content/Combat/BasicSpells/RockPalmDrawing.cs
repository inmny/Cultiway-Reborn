using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RockPalmCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class RockPalmCast
{
}

internal sealed class RockPalmDrawing : IDisposable
{
    /// <summary>原版画布的大小及每格像素数。</summary>
    private const int CanvasSize = 144, Density = 16;

    /// <summary>从裂缝深处到受光断面的灰褐石色。</summary>
    private const string Crack = "#302824", Deep = "#4c3f38", Side = "#6c5849",
        Rock = "#88715c", Crown = "#a28b73", Facet = "#b49d82", Rim = "#c5ad8f";

    /// <summary>地面的影和有厚度的石块分别作画，保留原版完整人物。</summary>
    private readonly PixelWorldCanvas shadow, slab;

    /// <summary>巨相给真实地面轮廓上方的石脊留出画布空间。</summary>
    private readonly int canvasSize;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    /// <summary>石掌的轮廓固定，复用同一对底面和顶面缓冲。</summary>
    private readonly Vector2[] sole = new Vector2[Outline.Length], top = new Vector2[Outline.Length];
    private Vector2 centre, forward, side;
    private Vector3 contact;
    private float time, stoppedFrame;

    /// <summary>把两张透明画布固定在本次施放的原版世界位置上。</summary>
    internal RockPalmDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        canvasSize = appearance.Target > 1f ? 384 : CanvasSize;
        shadow = new PixelWorldCanvas(root, "岩掌贴地影", RenderSortingLayerNames.Objects_4, -108,
            canvasSize, canvasSize, Density);
        slab = new PixelWorldCanvas(root, "岩掌石体", RenderSortingLayerNames.Objects_4, -62,
            canvasSize, canvasSize, Density);
    }

    /// <summary>保留活动石体的真轮廓，停下后压低石面，再让碎角落完。</summary>
    internal void Draw(Vector2 anchor, Vector2 forward, in AbilityCapsule stone, Vector3 contact,
        float time, float stoppedFrame, float after, bool chipped)
    {
        centre = anchor;
        this.forward = forward;
        this.contact = contact;
        this.time = time;
        this.stoppedFrame = stoppedFrame;
        side = new Vector2(-forward.y, forward.x);
        shadow.Place(anchor, false);
        slab.Place(anchor, false);
        shadow.Clear();
        slab.Clear();
        if (after < 0f)
            DrawStone(stone.Prism.Pose, Mathf.Lerp(.66f, 1f, InverseLerp(0f, Windup * .72f, time)), 0f);
        else
        {
            float lower = SmoothStep(0f, 1f, InverseLerp(chipped ? .026f : 0f, .19f, after));
            float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.047f, .19f, after));
            if (alpha > 0f)
            {
                Vector3 centre = new(stone.A.x, stone.A.y, 0f);
                Matrix4x4 flatten = Matrix4x4.Translate(centre) *
                    Matrix4x4.Scale(new Vector3(1f - lower * .19f, 1f - lower * .19f, 1f - lower * .89f)) *
                    Matrix4x4.Translate(-centre);
                DrawStone(stone.Prism.Move(flatten).Pose, alpha, chipped ? after : 0f);
            }
            if (chipped) DrawChips(after);
        }
        shadow.Publish();
        slab.Publish();
    }

    /// <summary>先画地面投影和裸露的侧壁，再在连成一体的顶上压出错层石面。</summary>
    /// <param name="pose">真实石掌或停止后收低的棱面。</param>
    /// <param name="alpha">石体当前的显隐量。</param>
    /// <param name="breakAge">触面裂开后经过的时间。</param>
    private void DrawStone(AbilityPrism.Frame pose, float alpha, float breakAge)
    {
        int count = Outline.Length;
        for (int edge = 0; edge < count; edge++)
        {
            int next = (edge + 1) % count;
            Vector3 bottom = pose.Vertex(edge), upper = pose.Vertex(edge + count);
            Vector3 nextBottom = pose.Vertex(next), nextUpper = pose.Vertex(next + count);
            Vector2 lower = Pixel(bottom), higher = Pixel(upper), end = Pixel(nextBottom), rim = Pixel(nextUpper);
            sole[edge] = lower + new Vector2(.9f, 1.6f);
            top[edge] = higher;
            Vector3 direction = nextBottom - bottom;
            if (direction.x <= .0001f) continue;

            bool lit = direction.y > .08f;
            slab.Poly(Deep, alpha, lower, end, rim, higher);
            slab.Poly(lit ? Rock : Side, alpha, Vector2.Lerp(lower, higher, .29f),
                Vector2.Lerp(end, rim, .39f), rim, higher);
            Vector2 split = Vector2.Lerp(higher, rim, .57f);
            slab.Poly(Crack, alpha, split, Vector2.Lerp(split, lower, .53f) + Vector2.left,
                Vector2.Lerp(split, lower, .77f), Vector2.Lerp(split, rim, .20f));
        }
        shadow.Poly(Crack, alpha * .33f, sole);

        slab.Poly(Rock, alpha, top);
        Vector2 heel = Vector2.Lerp(top[0], top[7], .51f);
        Vector2 centre = Vector2.Lerp(top[1], top[6], .47f);
        Vector2 ridge = Vector2.Lerp(centre, top[4], .41f);
        Vector2 joint = Vector2.Lerp(ridge, top[1], .39f);
        Vector2 outer = Vector2.Lerp(ridge, top[6], .39f);
        slab.Poly(Crown, alpha, top[1], top[2], top[3], joint, centre);
        slab.Poly(Facet, alpha, joint, top[3], top[4], ridge);
        slab.Poly(Crown, alpha, ridge, top[4], top[5], top[6], outer);
        slab.Poly(Side, alpha, top[0], heel, centre, joint, top[1]);
        slab.Poly(Facet, alpha, centre, ridge, outer, top[7], heel);
        slab.Bar(Vector2.Lerp(top[3], top[4], .13f), Vector2.Lerp(top[3], top[4], .84f), .54f, Rim, alpha);

        float seam = Mathf.Lerp(.57f, 1.10f, InverseLerp(Windup * .15f, Windup, time));
        slab.Bar(top[3], joint, seam, Crack, alpha);
        slab.Bar(joint, centre, seam * .78f, Deep, alpha);
        slab.Bar(ridge, outer, seam, Crack, alpha);
        slab.Bar(outer, Vector2.Lerp(outer, top[7], .68f), seam * .68f, Deep, alpha);
        slab.Bar(top[5], Vector2.Lerp(top[5], ridge, .61f), seam * .69f, Deep, alpha);
        if (breakAge > 0f)
        {
            Vector2 split = Vector2.Lerp(ridge, outer, .25f);
            Vector2 face = Vector2.Lerp(top[4], top[5], .33f);
            slab.Bar(face, split, seam * 1.08f, Crack, alpha);
            slab.Bar(split, centre, seam * .73f, Crack, alpha);
        }
        DrawKnuckles(pose, alpha);
    }

    /// <summary>四指并排从前缘抬起，拇指扣住侧棱，贴着原有的接触多边形逐节收势。</summary>
    private void DrawKnuckles(AbilityPrism.Frame pose, float alpha)
    {
        float growth = Min(4, appearance.At(stoppedFrame < 0 ? time : stoppedFrame, appearance.Seconds) - 1);
        int start = Outline.Length;
        Vector3 left = pose.Vertex(start+2), right = pose.Vertex(start+6);
        float width = (right - left).magnitude;
        // 从远侧往近侧画。每节的指腹、甲片和金色裂隙使用同一个关节位置。
        for (int j = 0; j < 5; j++)
        {
            int finger = side.y > 0 ? 4 - j : j;
            bool thumb = finger == 0;
            float u = thumb ? .02f : (finger - .5f) * .25f;
            float form = SmoothStep(0, 1, InverseLerp(.018f * finger, Windup, time));
            float release = stoppedFrame < 0 ? 1 : 1 - SmoothStep(0, 1, InverseLerp(.017f * finger, .18f, time - stoppedFrame));
            float rise = (.39f + .38f * growth) * form * release * (thumb?.72f:1.08f+.15f*Sin(finger));
            var heel = Vector3.Lerp(pose.Vertex(start+1), pose.Vertex(start+7), u);
            var knuckle = Vector3.Lerp(left, right, u);
            var toe = thumb ? left : Vector3.Lerp(pose.Vertex(start+3), pose.Vertex(start+5), u);
            var joint = knuckle + Vector3.forward * rise;
            var tip = Vector3.Lerp(knuckle, toe, form) + Vector3.forward * (.72f * rise);
            if (thumb)
            {
                joint = Vector3.Lerp(heel, knuckle, .42f) - (Vector3)side * (.075f * width) + Vector3.forward * (.64f * rise);
                tip = knuckle + Vector3.forward * (.33f * rise);
            }
            Vector2 a = Pixel(heel), b = Pixel(joint), c = Pixel(tip);
            float r = width * Density * (thumb ? .088f : .103f);
            slab.Bar(a, b, r, Crack, alpha);
            slab.Bar(b, c, r, Deep, alpha);
            slab.Bar(a, b, r * .77f, Side, alpha);
            slab.Bar(b, c, r * .81f, Crown, alpha);
            Brushwork.Scute(slab,a,b,r*.91f,Pigment.Rock,alpha);
            Brushwork.Scute(slab,b,c,r*.83f,Pigment.Bronze,alpha*form);
            slab.Bar(b, Vector2.Lerp(b,c,.68f), .52f, "#ffcc72", alpha * form * release);
        }
    }

    /// <summary>从实际触点甩出少量大小错落的暗色石角，向来路落回脚下。</summary>
    /// <param name="after">触面确认后经过的世界秒数。</param>
    private void DrawChips(float after)
    {
        for (int index = 0; index < 5; index++)
        {
            float age = after - .023f - index * .011f;
            float life = .22f - index * .013f;
            if (age < 0f || age >= life) continue;

            float grain = PixelMotion.Noise(seed, index + 23);
            float lateral = (index % 2 == 0 ? -1f : 1f) * (.63f + 1.9f * grain);
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(life * .56f, life, age));
            Vector3 origin = contact - (Vector3)forward * (.06f + index * .031f);
            origin.z = Mathf.Clamp(origin.z + .13f, .17f, .46f);
            Vector3 at = origin + (Vector3)(side * lateral - forward * (1.35f + grain)) * age;
            at.z = Max(.025f, origin.z + (.75f + grain * 1.4f) * age - age * age * 11f);
            Vector2 centre = Pixel(at);
            float size = index < 2 ? 2.9f : 1.45f + grain * .7f;
            Vector2 longEdge = new Vector2(Cos(grain * 6f + age * 12f), Sin(grain * 6f + age * 12f)) * size;
            Vector2 shortEdge = new Vector2(-longEdge.y, longEdge.x) * .62f;
            slab.Poly(Deep, opacity, centre - longEdge, centre - shortEdge, centre + longEdge,
                centre + shortEdge + longEdge * .28f);
            slab.Poly(index < 2 ? Facet : Rock, opacity, centre - shortEdge, centre + longEdge,
                centre + shortEdge * .32f);
            at.z = 0f;
            shadow.Disc(Pixel(at), size * .64f, size * .33f, Crack, opacity * .22f);
        }
    }

    /// <summary>原版相机中，实际离地高度沿画面向上。</summary>
    /// <param name="point">原版位置及离地高度。</param>
    private Vector2 Pixel(Vector3 point) => new(canvasSize * .5f + (point.x - centre.x) * Density,
        canvasSize * .5f - (point.y + point.z - centre.y) * Density);

    public void Dispose()
    {
        shadow.Dispose();
        slab.Dispose();
    }
}
