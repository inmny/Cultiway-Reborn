using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把铜帽、铁尖和贴着墙面散开的短碎光画在同一触点上。</summary>
internal sealed class CopperRivetDrawing : IDisposable
{
    /// <summary>主体不到一格长。画布还给两侧的薄屑留出空间。</summary>
    private const int Size = 40;
    private const float Density = 12f;
    private static readonly Vector2 Center = new(Size * .5f, Size * .5f);

    /// <summary>巨相留出离地高度和飞散的铜翼，仍按固定世界像素绘制。</summary>
    private const int GrandSize = 192;
    private const int YokeSize = 384;
    private const float GrandDensity = 8f;
    private readonly Vector2 grandCenter;

    /// <summary>铜帽和铁芯各有实色侧面。触点亮边很短，随后只留冷色碎屑。</summary>
    private const string Edge = "#29252a", CopperBack = "#684039", Copper = "#a96545", CopperRim = "#e9a76b",
        IronEdge = "#3e4d61", Iron = "#8495a3", IronRim = "#c2d2cf",
        ColdDark = "#354553", Cold = "#718896", Glint = "#f5d4a1";

    /// <summary>只有一张透明画布，碎屑的次序用本次施放编号固定。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly int seed;
    private readonly bool drawsYoke;

    /// <summary>创建随铆钉移动的原版画层。</summary>
    /// <param name="root">本次世界的施放画层根。</param>
    /// <param name="seed">本次施放编号。</param>
    /// <param name="grand">是否需要容纳巨相的高拱和碎片。</param>
    /// <param name="drawsYoke">此阵位是否承担该拍的横向铜梁。</param>
    internal CopperRivetDrawing(Transform root, int seed, bool grand = false, bool drawsYoke = false)
    {
        int size = drawsYoke ? YokeSize : grand ? GrandSize : Size;
        grandCenter = Vector2.one * (size * .5f);
        canvas = new PixelWorldCanvas(root, "CopperRivet", RenderSortingLayerNames.EffectsTop_5, 1, size, size,
            grand ? GrandDensity : Density);
        this.seed = seed;
        this.drawsYoke = drawsYoke;
    }

    internal void SetSize(Vector3 size) => canvas.SetWorldScale(size.x, size.y);

    /// <summary>铜帽聚拢时较宽，飞行翻过一面，临墙时露出长一些的铁尖。</summary>
    /// <param name="tip">铆钉实际尖端。</param>
    /// <param name="axis">屏幕上的真实行进方向。</param>
    /// <param name="gather">聚钉的进度。</param>
    /// <param name="travel">飞行的进度。</param>
    internal void Flight(Vector3 tip, Vector2 axis, float gather, float travel)
    {
        Begin(tip);
        float turn = Mathf.Sin(travel * Mathf.PI * 1.6f + .28f);
        float length = Mathf.Lerp(4.1f, 9.8f, gather) + travel * 1.4f;
        float width = Mathf.Lerp(1.6f, 3.05f, gather) + .58f * turn;
        DrawRivet(Center, axis, length, width, turn, Mathf.Lerp(.46f, 1f, gather));
        canvas.Publish();
    }

    /// <summary>成功时先压扁短铆钉，再从铁墙触点向两侧甩开几枚暗屑。</summary>
    /// <param name="contact">实际有耐久变化的一格上的触点。</param>
    /// <param name="outward">墙面向外的地图方向。</param>
    /// <param name="axis">铆钉落下时的屏幕朝向。</param>
    /// <param name="after">修复后经过的世界秒数。</param>
    internal void Seat(Vector3 contact, Vector2 outward, Vector2 axis, float after)
    {
        Begin(contact);
        Vector2 normal = new(outward.x, -outward.y);
        Vector2 tangent = new(-normal.y, normal.x);
        float punch = 1f - Mathf.SmoothStep(0f, 1f, after / .082f);
        if (punch > 0f)
        {
            canvas.Bar(Center - tangent * 3.4f, Center + tangent * 3.9f, 1.35f, ColdDark, punch);
            canvas.Bar(Center - tangent * 2.1f, Center + tangent * 2.8f, .78f, IronRim, punch);
        }

        DrawChips(normal, tangent, after);
        float metal = 1f - Mathf.SmoothStep(.10f, .245f, after);
        if (metal > 0f)
        {
            DrawRivet(Center, axis, Mathf.Lerp(4.0f, 7f, punch), Mathf.Lerp(1.6f, 3.5f, punch), -.45f, metal);
            if (punch > 0f)
                canvas.Box(Center.x - 1f, Center.y - 1f, 2f, 2f, Glint, punch);
        }
        canvas.Publish();
    }

    /// <summary>原格失效时就地收掉铜帽，钉尖离开后只剩短暗边。</summary>
    /// <param name="tip">失效前最后读到的钉尖位置。</param>
    /// <param name="axis">失效前最后的运行方向。</param>
    /// <param name="progress">空收比例。</param>
    internal void Withdraw(Vector3 tip, Vector2 axis, float progress)
    {
        Begin(tip);
        float left = 1f - Mathf.SmoothStep(0f, 1f, progress);
        DrawRivet(Center - axis * (3f * progress), axis, 2f + 6f * left, 1f + 1.75f * left,
            .64f * progress, left);
        canvas.Publish();
    }

    /// <summary>铁芯沿高拱送出，身后的铜角一段段展开。地面只标实际入钉格。</summary>
    /// <param name="tip">飞行中铆钉的真实尖端。</param>
    /// <param name="contact">预计触点。</param>
    /// <param name="outward">墙面向外的方向。</param>
    /// <param name="axis">铆钉在屏幕上的走向。</param>
    /// <param name="scale">此时形体已经长到的倍率。</param>
    /// <param name="gather">掌前聚钉的比例。</param>
    /// <param name="travel">飞行比例。</param>
    internal void GrandFlight(Vector3 tip, Vector3 contact, Vector2 outward, Vector2 axis, float scale,
        float gather, float travel)
    {
        Begin(tip);
        Vector2 at = grandCenter + new Vector2(contact.x - tip.x, tip.y + tip.z - contact.y) * GrandDensity;
        float alpha = Mathf.Lerp(.45f, 1f, gather);
        DrawSocket(at, outward, travel, alpha);

        if (tip.z > .35f)
        {
            Vector2 shadow = grandCenter + Vector2.up * (tip.z * GrandDensity);
            canvas.Bar(shadow - axis * (2f + 1.8f * scale), shadow, 1.4f + .55f * scale, Edge, .42f);
        }

        float wing = Mathf.SmoothStep(0f, 1f, (travel - .22f) / .53f) *
            (1f - .42f * Mathf.SmoothStep(0f, 1f, (travel - .76f) / .24f));
        if (drawsYoke)
        {
            float extension = Mathf.SmoothStep(.10f, 1f, travel / .57f);
            float compression = Mathf.SmoothStep(0f, .33f, (travel - .73f) / .27f);
            DrawGrandYoke(scale, extension, compression, alpha);
        }
        DrawGrandRivet(grandCenter, axis, scale * Mathf.Lerp(.66f, 1f, gather), wing, alpha);
        canvas.Publish();
    }

    /// <summary>确认耐久变化后铜帽压入墙口，铜翼沿墙两侧甩开，最后收回暗面。</summary>
    /// <param name="contact">实际修复的墙格触点。</param>
    /// <param name="outward">墙面向外的方向。</param>
    /// <param name="axis">接触时铆钉的屏幕朝向。</param>
    /// <param name="scale">触墙时的形体倍率。</param>
    /// <param name="progress">收势比例。</param>
    internal void GrandSeat(Vector3 contact, Vector2 outward, Vector2 axis, float scale, float progress)
    {
        Begin(contact);
        float crush = Mathf.SmoothStep(0f, 1f, progress / .3f);
        float fade = 1f - Mathf.SmoothStep(0f, 1f, (progress - .24f) / .76f);
        if (drawsYoke)
        {
            float fold = Mathf.SmoothStep(0f, 1f, progress / .57f);
            DrawGrandYoke(scale, 1f - .94f * fold, Mathf.Lerp(.33f, 1f, fold), fade);
        }
        DrawSocket(grandCenter, outward, 1f, fade);
        DrawGrandRivet(grandCenter, axis, scale * Mathf.Lerp(1f, .32f, crush), .58f * (1f - crush), fade);
        Vector2 normal = new(outward.x, -outward.y);
        Vector2 side = new(-normal.y, normal.x);
        for (int index = 0; index < 8; index++)
        {
            float age = Mathf.Clamp01((progress - index * .043f) * 1.6f);
            if (age <= 0f || age >= 1f) continue;
            float noise = PixelMotion.Noise(seed, index);
            float sign = index % 2 == 0 ? 1f : -1f;
            Vector2 chip = grandCenter + side * (sign * scale * (1f + (3f + noise) * age)) +
                normal * (scale * noise * age) - Vector2.up * (scale * 3f * Mathf.Sin(age * Mathf.PI));
            float size = (1.45f + .21f * scale) * (1f - .64f * age);
            canvas.Poly(CopperBack, fade, chip - side * size, chip + normal * size, chip + side * (size * .75f));
            canvas.Bar(chip - side * size, chip + normal * size, .7f, CopperRim, fade * (1f - age));
        }
        canvas.Publish();
    }

    /// <summary>墙格失去资格时把空中的铜翼原地收窄。</summary>
    /// <param name="tip">失效前最后的尖端。</param>
    /// <param name="axis">失效前最后的运行方向。</param>
    /// <param name="scale">收势前的形体倍率。</param>
    /// <param name="progress">空收比例。</param>
    internal void GrandWithdraw(Vector3 tip, Vector2 axis, float scale, float progress)
    {
        Begin(tip);
        float left = 1f - Mathf.SmoothStep(0f, 1f, progress);
        if (drawsYoke) DrawGrandYoke(scale, left * .42f, .65f, left);
        DrawGrandRivet(grandCenter - axis * (progress * 3f), axis, scale * left, left * .3f, left);
        canvas.Publish();
    }

    /// <summary>横梁的两头沿地面横向展开，厚铜节随压钉逐段合回中央的铁砧。</summary>
    /// <param name="scale">当前形体倍率，最多十倍。</param>
    /// <param name="extension">横梁向两侧张开的比例。</param>
    /// <param name="compression">横梁向真实钉尖压低的比例。</param>
    /// <param name="alpha">横梁可见程度。</param>
    private void DrawGrandYoke(float scale, float extension, float compression, float alpha)
    {
        float width = (14f + 14.8f * scale) * extension;
        float lift = (14f + 2.9f * scale) * (1f - .81f * compression);
        float depth = (3.5f + 1.5f * scale) * (1f - .45f * compression);
        Vector2 middle = grandCenter - Vector2.up * lift;
        int joints = Mathf.Clamp(Mathf.CeilToInt(width / 21f), 1, 8);

        canvas.Poly(Edge, alpha, middle + new Vector2(-.68f * depth, -.2f * depth),
            middle + new Vector2(.68f * depth, -.2f * depth),
            grandCenter + new Vector2(.25f * depth, -2f), grandCenter,
            grandCenter + new Vector2(-.24f * depth, -2f));
        canvas.Bar(middle, grandCenter - Vector2.up * 2f, Mathf.Max(1.6f, depth * .35f), Iron, alpha);

        for (int sign = -1; sign <= 1; sign += 2)
        for (int index = 0; index < joints; index++)
        {
            float along = index / (float)joints;
            float next = (index + 1f) / joints;
            Vector2 inner = middle + new Vector2(sign * width * along, depth * (.45f * along + .55f * along * along));
            Vector2 outer = middle + new Vector2(sign * width * next, depth * (.45f * next + .55f * next * next));
            float plate = depth * (1f - .48f * along);
            Vector2 crown = inner - Vector2.up * plate;
            Vector2 nose = outer - Vector2.up * (plate * .54f);
            Vector2 elbow = outer + Vector2.up * (plate * .36f);
            Vector2 sole = inner + Vector2.up * (plate * .65f);

            canvas.Poly(Edge, alpha, crown, nose, elbow, sole);
            canvas.Poly(CopperBack, alpha, inner, outer, elbow - Vector2.up, sole - Vector2.up);
            canvas.Poly(Copper, alpha, crown + Vector2.up * 1.2f, nose + Vector2.up, outer, inner);
            canvas.Bar(crown + Vector2.up * 1.4f, Vector2.Lerp(crown, nose, .72f) + Vector2.up * 1.4f, 1.4f,
                CopperRim, alpha);
            if (plate > 4f) canvas.Bar(inner, Vector2.Lerp(inner, outer, .57f), 1.05f, IronRim, alpha * .85f);
        }
    }

    /// <summary>从真实触点向两侧夹住一格宽的墙口，接触时把亮缘压到钉尖。</summary>
    /// <param name="point">画布中的真实触点。</param>
    /// <param name="outward">墙面向外的方向。</param>
    /// <param name="close">夹片收合进度。</param>
    /// <param name="alpha">夹片可见程度。</param>
    private void DrawSocket(Vector2 point, Vector2 outward, float close, float alpha)
    {
        Vector2 face = new(outward.x, -outward.y);
        Vector2 side = new(-face.y, face.x);
        float spread = Mathf.Lerp(4.2f, 1.15f, close);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 jaw = point + side * (spread * sign);
            Vector2 corner = jaw + face * 2.4f;
            canvas.Bar(jaw - face * 1.45f, corner, 1.45f, Edge, alpha);
            canvas.Bar(corner, corner - side * sign * 2.05f, 1.05f, CopperRim, alpha);
        }
    }

    /// <summary>沿真实行进轴画窄尖、厚铜帽和会逐片张开的铜翼。</summary>
    /// <param name="point">画布中的真实尖端。</param>
    /// <param name="axis">尖端前进的屏幕方向。</param>
    /// <param name="scale">当前形体倍率。</param>
    /// <param name="wing">铜翼打开的程度。</param>
    /// <param name="alpha">铆钉可见程度。</param>
    private void DrawGrandRivet(Vector2 point, Vector2 axis, float scale, float wing, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        float length = 5f + scale * 4.35f;
        float width = 1.6f + scale * (1.65f + wing);
        int strips = Mathf.Clamp(Mathf.CeilToInt(scale * .55f), 1, 6);
        for (int index = 0; index < strips; index++)
        {
            float shift = index / (float)strips;
            Vector2 root = point - axis * (length * (.46f + shift * .47f));
            float fan = width * (1.15f + wing * (1.3f - shift));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 bend = root + side * (sign * fan) - axis * (scale * (.25f + shift * .45f));
                Vector2 heel = root + side * (sign * fan * .78f) - axis * (scale * .95f);
                canvas.Poly(Edge, alpha, root + axis * (scale * .5f), bend, heel, root - axis * (scale * 1.05f));
                canvas.Poly(CopperBack, alpha, root, bend, heel);
                canvas.Bar(root + side * (sign * width * .7f), bend, .7f, CopperRim, alpha);
            }
        }

        DrawRivet(point, axis, length, width, -.36f + wing, alpha);
        for (int index = 0; index < strips; index++)
        {
            float shift = index / (float)strips;
            Vector2 seam = point - axis * (length * (.61f + shift * .21f));
            float edge = width * (.64f + shift * .2f);
            canvas.Bar(seam - side * edge, seam + side * (edge * .63f), 1.15f, CopperBack, alpha);
            canvas.Bar(seam - side * edge, seam - side * (edge * .32f), .68f, Glint, alpha);
        }
    }

    /// <summary>以实际尖端为原点，画窄铁尖、铜帽亮面和偏一侧的厚背。</summary>
    /// <param name="tip">画布中的尖端像素。</param>
    /// <param name="axis">向前的画布方向。</param>
    /// <param name="length">从尖到背的像素长度。</param>
    /// <param name="width">铜帽的半宽。</param>
    /// <param name="turn">转向时露出的侧面大小。</param>
    /// <param name="alpha">主体的可见程度。</param>
    private void DrawRivet(Vector2 tip, Vector2 axis, float length, float width, float turn, float alpha)
    {
        Vector2 side = new(-axis.y, axis.x);
        Vector2 At(float along, float across) => tip - axis * (length * along) + side * (width * across);

        canvas.Poly(Edge, alpha, At(0f, 0f), At(.22f, -.45f), At(.56f, -.49f), At(.57f, -.85f),
            At(.77f, -1f), At(.94f, -.84f), At(1f, .52f), At(.86f, 1f), At(.59f, .87f), At(.48f, .49f),
            At(.19f, .38f));
        canvas.Poly(IronEdge, alpha, At(.03f, .04f), At(.24f, -.28f), At(.62f, -.34f),
            At(.62f, .36f), At(.25f, .26f));
        canvas.Poly(Iron, alpha, At(.05f, 0f), At(.28f, -.28f), At(.59f, -.29f),
            At(.58f, .13f + turn * .17f), At(.25f, .12f));
        canvas.Bar(At(.28f, -.15f), At(.53f, -.18f), .48f, IronRim, alpha);

        canvas.Poly(CopperBack, alpha, At(.58f, -.70f), At(.81f, -.84f), At(.93f, -.59f),
            At(.94f, .47f), At(.83f, .79f), At(.61f, .64f));
        canvas.Poly(Copper, alpha, At(.58f, -.70f), At(.80f, -.84f), At(.86f, .29f + turn * .33f),
            At(.64f, .61f));
        canvas.Bar(At(.61f, -.55f), At(.76f, -.68f), .56f, CopperRim, alpha);
    }

    /// <summary>碎光先沿墙切向拉开，再错时缩成冷暗的铁片。</summary>
    /// <param name="normal">墙面朝外的屏幕方向。</param>
    /// <param name="tangent">沿墙面的屏幕方向。</param>
    /// <param name="after">真实触点后的世界秒数。</param>
    private void DrawChips(Vector2 normal, Vector2 tangent, float after)
    {
        for (int index = 0; index < 7; index++)
        {
            float age = after - index * .011f;
            float life = .15f + .10f * PixelMotion.Noise(seed, index * 3);
            if (age < 0f || age >= life) continue;

            float ratio = age / life;
            float sign = index % 2 == 0 ? 1f : -1f;
            float spread = PixelMotion.EaseOut(ratio) * (3.7f + 5.4f * PixelMotion.Noise(seed, index * 3 + 1));
            float drift = PixelMotion.Noise(seed, index * 3 + 2) * 2.7f - 1.2f;
            Vector2 point = Center + tangent * (sign * (1.2f + spread)) + normal * (drift * ratio);
            float alpha = 1f - Mathf.SmoothStep(.23f, 1f, ratio);
            Vector2 back = point - tangent * (sign * Mathf.Lerp(2.65f, .85f, ratio));
            canvas.Bar(back, point, .76f, ColdDark, alpha);
            canvas.Box(point.x - .5f, point.y - .5f, 1.15f, 1.15f, ratio < .42f ? Cold : ColdDark, alpha);
        }
    }

    /// <summary>让画布中心落在实际尖端的俯视投影上。</summary>
    /// <param name="point">地图位置及离地高度。</param>
    private void Begin(Vector3 point)
    {
        canvas.Place(new Vector2(point.x, point.y + point.z), false);
        canvas.Clear();
    }

    /// <summary>施放自然结束或换世界时收回画布。</summary>
    public void Dispose() => canvas.Dispose();
}
