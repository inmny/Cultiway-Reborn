using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.IceMalletCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用同一块冰的实际棱面作画，并从停止处甩落硬碎片。</summary>
internal sealed partial class IceMalletDrawing : IDisposable
{
    /// <summary>每地块的像素数及容纳完整短程和余势的画布大小。</summary>
    private const int Density = 16, CanvasSize = 144;
    private int DrawingSize => IsGrand ? 640 : CanvasSize;
    private Vector2 DrawingCentre => foot + Vector2.up * (lift + (IsGrand ? 3f : 0f));
    private bool IsGrand => malletAppearance.Target > 1f;

    /// <summary>下面的暗面、碎冰内层、顶部冷光和只有一像素厚的透亮棱。</summary>
    private const string Dark = "#163645", Deep = "#215465", Mid = "#307e8d",
        Blue = "#51a6b3", Top = "#74bfca", Bright = "#b2e4e4", Rim = "#dcf9f2";

    /// <summary>从原版俯视方向挑出实心块露出的面。</summary>
    private static readonly Vector3 View = new(0f, -1f, 1f);

    /// <summary>厚冰先裂成两块不对称的硬角，后续小屑沿用其中的尖棱。</summary>
    private static readonly Vector2[] LargeShard =
        [new(-.94f, -.63f), new(.18f, -1f), new(1f, -.34f), new(.64f, .90f), new(-.56f, .50f)];
    private static readonly Vector2[] SmallShard =
        [new(-1f, -.48f), new(.28f, -.55f), new(.90f, -.03f), new(-.32f, 1f)];

    /// <summary>地面的影和原版整身后面的冰块各用一层。</summary>
    private readonly PixelWorldCanvas ground, ice;
    private readonly SpellAppearance malletAppearance;
    private readonly int seed;
    private Vector2 foot, forward, side;
    private float headWidthScale, lift, stopAt, flightTime, debrisTime;
    private AbilityCapsule stoppedShape;
    private Vector3 contact;
    private bool broken;

    /// <summary>建立透明画层，让人物原版整身留在冰块前面。</summary>
    internal IceMalletDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        malletAppearance = appearance;
        ground = new PixelWorldCanvas(root, "冰槌投影", RenderSortingLayerNames.Objects_4, -108,
            DrawingSize, DrawingSize, Density);
        ice = new PixelWorldCanvas(root, "冰槌厚冰", RenderSortingLayerNames.Objects_4, -62,
            DrawingSize, DrawingSize, Density);
    }

    /// <summary>整身贴图先微收重心，推出时向前压肩，触碰后逐步回正。</summary>
    /// <param name="actor">原版正在画的人物。</param>
    /// <param name="renderer">原版完整的身体贴图。</param>
    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 forward, float time, float after)
    {
        if (renderer.sprite == null) return false;
        float recover = 1f - SmoothStep(0f, 1f, InverseLerp(0f, RecoverAfter, after));
        float push = SmoothStep(0f, 1f, InverseLerp(ReleaseAt - .045f, ReleaseAt + .065f, time));
        float drawBack = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseAt - .045f, time)) * (1f - push);
        Vector3 displacement = ((Vector3)forward * (.17f * push - .10f * drawBack) +
            Vector3.forward * (.05f * drawBack - .07f * push)) * recover;
        float scale = Max(.03f, Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, displacement, renderer.sprite.bounds.size.y * scale * .62f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: Abs(forward.x) > .01f ? forward.x > 0f : null);
        return true;
    }

    /// <summary>按真实边界画凝结与行进，挥空时整块褪去，实际触面才裂开。</summary>
    /// <param name="age">施放经过的世界秒数。</param>
    /// <param name="after">确认停止以后经过的时间；负数表示仍在活动。</param>
    internal void Draw(Vector2 source, Vector2 direction, float width, in AbilityCapsule shape, float age,
        float after, float stop, Vector3 touch, bool shattered, float flight, float debris, float height = 0f)
    {
        foot = source;
        forward = direction;
        side = new Vector2(-direction.y, direction.x);
        headWidthScale = width;
        lift = height;
        stopAt = stop;
        contact = touch;
        broken = shattered;
        flightTime = flight;
        debrisTime = debris;
        stoppedShape = shape;
        ground.Place(DrawingCentre, false);
        ice.Place(DrawingCentre, false);
        ground.Clear();
        ice.Clear();
        if (IsGrand) DrawGrand(age, after);
        if (after < 0f)
        {
            float form = InverseLerp(0f, ReleaseAt, age);
            DrawIce(shape.Prism.Pose, Outline.Length, Lerp(.38f, 1f, form), true);
            Shadow(shape.A, Lerp(.20f, 1f, form), .24f, headWidthScale);
        }
        else if (broken)
        {
            Shatter(after);
        }
        else
        {
            float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.01f, .25f, after));
            Vector3 centre = stoppedShape.A;
            Vector3 squeeze = new(Lerp(.73f, 1f, fade), Lerp(.73f, 1f, fade), Lerp(.30f, 1f, fade));
            AbilityPrism remaining = stoppedShape.Prism.Move(Matrix4x4.Translate(centre) *
                Matrix4x4.Scale(squeeze) * Matrix4x4.Translate(-centre - Vector3.forward * .28f * (1f - fade)));
            DrawIce(remaining.Pose, Outline.Length, fade, true);
            Shadow(centre, fade, .24f * fade, headWidthScale);
        }
        ground.Publish();
        ice.Publish();
    }

    /// <summary>用实际棱面分出暗侧、较亮的大片和前棱上的薄透光边。</summary>
    /// <param name="shape">要画的共同冰块或碎片边界。</param>
    /// <param name="count">轮廓每一圈的棱角数。</param>
    /// <param name="alpha">整块材料的显隐量。</param>
    /// <param name="detail">足够大的主体才画内部切面。</param>
    private void DrawIce(AbilityPrism.Frame shape, int count, float alpha, bool detail)
    {
        if (alpha <= 0f) return;
        var top = new Vector2[count];
        Vector2 crown = Vector2.zero;
        for (int edge = 0; edge < count; edge++)
        {
            int next = (edge + 1) % count;
            Vector3 bottom = shape.Vertex(edge), nextBottom = shape.Vertex(next);
            Vector3 upper = shape.Vertex(edge + count), nextUpper = shape.Vertex(next + count);
            top[edge] = Pixel(upper);
            crown += top[edge];
            Vector3 outward = Vector3.Cross(nextBottom - bottom, upper - bottom).normalized;
            if (Vector3.Dot(outward, View) <= .0001f) continue;

            Vector2 lower = Pixel(bottom), farLower = Pixel(nextBottom);
            Vector2 rim = top[edge], farRim = Pixel(nextUpper);
            bool leading = Vector3.Dot(outward, forward) > .58f;
            ice.Poly(leading ? Blue : Dark, alpha, lower, farLower, farRim, rim);
            ice.Poly(leading ? Mid : Deep, alpha, Vector2.Lerp(lower, rim, .20f),
                Vector2.Lerp(farLower, farRim, .17f), farRim, rim);
            if (detail)
            {
                ice.Poly(leading ? Top : Mid, alpha,
                    Vector2.Lerp(lower, rim, .45f), Vector2.Lerp(farLower, farRim, .67f),
                    Vector2.Lerp(farRim, rim, .22f), Vector2.Lerp(rim, farRim, .15f));
            }
        }
        ice.Poly(Top, alpha, top);
        if (!detail) return;

        crown /= count;
        ice.Poly(Blue, alpha, top[0], top[1], top[2], Vector2.Lerp(top[3], crown, .35f),
            crown, Vector2.Lerp(top[7], crown, .22f));
        ice.Poly(Bright, alpha, Vector2.Lerp(top[2], crown, .16f), top[3], top[4], top[5],
            Vector2.Lerp(top[6], crown, .44f), Vector2.Lerp(top[1], crown, .72f));
        Vector2 edgeStart = Vector2.Lerp(top[3], top[4], .10f), edgeEnd = Vector2.Lerp(top[3], top[4], .88f);
        ice.Bar(edgeStart, edgeEnd, .48f, Rim, alpha * .55f);
    }

    /// <summary>触点先开裂，两侧大角先后分离，随后再落下零散小棱。</summary>
    /// <param name="after">从实际接触的原版帧起算的秒数。</param>
    private void Shatter(float after)
    {
        Vector3 centre = stoppedShape.A;
        if (after < .042f)
        {
            DrawIce(stoppedShape.Prism.Pose, Outline.Length, 1f, true);
            Vector2 point = Pixel(contact), inside = Pixel(centre + Vector3.forward * .24f);
            Vector2 knot = Vector2.Lerp(point, inside, .47f) + new Vector2(-.8f, -1.2f);
            ice.Bar(point, knot, .74f, Dark);
            ice.Bar(knot, inside, .57f, Dark);
            ice.Bar(point, Vector2.Lerp(point, knot, .72f), .45f, Rim);
            Shadow(centre, 1f, .24f, headWidthScale);
            return;
        }

        DrawShard(0, LargeShard, centre - (Vector3)side * (.14f * headWidthScale), after - .042f, -.97f, .36f, .32f);
        DrawShard(1, LargeShard, centre + (Vector3)side * (.18f * headWidthScale), Max(0f, after - .082f), .92f, .32f, .29f);
        for (int chip = 0; chip < 5; chip++)
        {
            float age = after - .079f - chip * .014f;
            if (age < 0f) continue;
            float sign = chip % 2 == 0 ? -1f : 1f;
            float size = .07f + .06f * PixelMotion.Noise(seed, chip);
            DrawShard(chip + 2, SmallShard, contact - (Vector3)forward * .13f, age,
                sign * (1.15f + chip * .11f), size, .22f);
        }
    }

    /// <summary>材质硬棱以不同速度分向两边，压回地面时变窄、回暗。</summary>
    /// <param name="index">本次施放内固定的碎片序号。</param>
    /// <param name="outline">本片真实的硬角轮廓。</param>
    /// <param name="origin">从停下的厚冰或实际触点出发。</param>
    /// <param name="age">本片从脱离开始的时间。</param>
    /// <param name="lateral">沿地面横向甩出的速度。</param>
    /// <param name="size">该片的长边半径。</param>
    /// <param name="life">从脱离到退出的时间。</param>
    private void DrawShard(int index, Vector2[] outline, Vector3 origin, float age, float lateral, float size, float life)
    {
        if (age >= life) return;
        float variation = PixelMotion.Noise(seed, index + 13);
        float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(life * .53f, life, age));
        float signedTurn = Sign(lateral) * (.14f + age * (2.7f + variation));
        Vector3 length = (Vector3)forward * Cos(signedTurn) + (Vector3)side * Sin(signedTurn);
        Vector3 width = Vector3.Cross(Vector3.forward, length);
        Vector3 velocity = (Vector3)(side * lateral - forward * (.76f + variation * .55f)) +
            Vector3.forward * (.34f + variation * .75f);
        Vector3 centre = origin + velocity * age - Vector3.forward * (9.8f * age * age);
        centre.z = Max(size * .30f, centre.z);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, length * size + Vector3.forward * (size * Sin(signedTurn) * .45f));
        frame.SetColumn(1, Vector3.forward * (size * .49f));
        frame.SetColumn(2, width * (size * .66f));
        frame.SetColumn(3, new Vector4(centre.x, centre.y, centre.z, 1f));
        DrawIce(new AbilityPrism(outline, frame).Pose, outline.Length, alpha, false);
        Shadow(centre, size * 1.45f, alpha * .19f);
    }

    /// <summary>冰的影子落在真实脚下投影，和冰的高度各走各的。</summary>
    /// <param name="centre">冰块或碎片的世界中心。</param>
    /// <param name="size">影子与整块厚冰相比的大小。</param>
    /// <param name="alpha">影子的不透明度。</param>
    /// <param name="spread">整块厚冰相对普通冰槌的横向宽度。</param>
    private void Shadow(Vector3 centre, float size, float alpha, float spread = 1f)
    {
        float extra = spread - 1f;
        ground.Disc(Pixel(new Vector3(centre.x, centre.y, 0f)),
            8.2f * size * (1f + extra * Abs(side.x)),
            4.5f * size * (1f + extra * Abs(side.y)), Dark, alpha);
    }

    /// <summary>用同一原版相机方向将地面和高度转成整像素画布坐标。</summary>
    /// <param name="point">实际世界点，高度沿屏幕向上。</param>
    private Vector2 Pixel(Vector3 point) =>
        new(DrawingSize * .5f + (point.x - DrawingCentre.x) * Density,
            DrawingSize * .5f - (point.y - DrawingCentre.y + point.z) * Density);

    public void Dispose()
    {
        ground.Dispose();
        ice.Dispose();
    }
}
