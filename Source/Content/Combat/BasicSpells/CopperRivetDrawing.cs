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
