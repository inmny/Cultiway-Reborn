using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短刃实伤后，沿原刃朝向把暗钢的宽背翻立，最后从亮刃开始逐段折去。</summary>
internal sealed class BackBladeGrandDrawing : System.IDisposable
{
    /// <summary>保留大幅画面和地面留白用的像素密度。</summary>
    private const int Size = 240;
    private const float Density = 8f;

    /// <summary>固定脚位、刃向、刃身横向以及本次余形大小。</summary>
    private readonly Vector3 foot;
    private readonly Vector2 direction, side;
    private readonly SpellAppearance appearance;
    private readonly PixelWorldCanvas canvas;

    /// <summary>只在确认扣血时写入真实碰点。</summary>
    private Vector3 contact;
    private bool opened;

    /// <summary>沿短刃的实际出手方向建立远景画层。</summary>
    /// <param name="parent">当前世界的特效根物件。</param>
    /// <param name="foot">本次不移动的脚位。</param>
    /// <param name="direction">短刃实际朝向。</param>
    /// <param name="appearance">本次余形的展开与折收节奏。</param>
    internal BackBladeGrandDrawing(Transform parent, Vector3 foot, Vector2 direction, SpellAppearance appearance)
    {
        this.foot = foot;
        this.direction = direction;
        side = new Vector2(-direction.y, direction.x);
        this.appearance = appearance;
        canvas = new PixelWorldCanvas(parent, "反锋 · 背岳刃影", RenderSortingLayerNames.Objects_4, -63,
            Size, Size, Density);
        canvas.Place(foot, false);
    }

    /// <summary>短刃实伤后，记录余形翻起的根。</summary>
    /// <param name="point">第一处实伤的真实短刃触点。</param>
    internal void Open(Vector3 point)
    {
        contact = point;
        opened = true;
    }

    /// <summary>把刃背从实点扳起，沿本来的斜尖长成整片暗钢，再按亮边先退的顺序折去。</summary>
    /// <param name="age">确认扣血后过了多少世界秒。</param>
    internal bool Draw(float age)
    {
        float growthTime = appearance.Seconds > 0f ? appearance.Seconds : .24f;
        float end = growthTime + .46f;
        if (!opened || age >= end) return false;

        float rise = appearance.At(age, growthTime) - 1f;
        float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(growthTime + .08f, end, age));
        float reach = Mathf.Min(10f, .8f + 2.05f * rise) * (1f - .65f * fall);
        float breadth = Mathf.Min(4.8f, .4f + 1.08f * rise) * (1f - .83f * fall);
        float height = Mathf.Min(9f, .2f + 1.70f * rise) * (1f - .85f * fall);
        float opacity = Mathf.SmoothStep(0f, .92f, Mathf.InverseLerp(0f, .14f, age)) * (1f - fall);
        float ground = foot.z - contact.z;
        Vector2 near = Project(0f, 0f, 0f);
        Vector2 baseWide = Project(reach * .44f, -breadth * .88f, ground);
        Vector2 baseTip = Project(reach, 0f, ground);
        Vector2 back = Project(reach * .28f, -breadth * .62f, height * .58f);
        Vector2 crown = Project(reach * .62f, -breadth, height);
        Vector2 point = Project(reach, breadth * .04f, height * .49f);
        Vector2 edge = Project(reach * .69f, breadth * .31f, height * .21f);
        canvas.Clear();
        canvas.Poly("#29242d", opacity * .48f, Project(0f, 0f, ground), baseWide, baseTip,
            Project(reach * .59f, breadth * .37f, ground));
        canvas.Poly("#33282b", opacity, near, baseWide, crown, back);
        canvas.Poly("#4d3a37", opacity, near, back, crown, point, edge);
        canvas.Poly("#84604b", opacity, near, Vector2.Lerp(back, crown, .65f), crown, point, edge);
        canvas.Poly("#d4a572", opacity * (1f - fall), Vector2.Lerp(near, edge, .32f), edge, point,
            Vector2.Lerp(crown, point, .76f));

        int facets = Mathf.Min(8, 2 + Mathf.FloorToInt(rise * 1.4f));
        for (int index = 1; index <= facets; index++)
        {
            float lane = index / (facets + 1f);
            Vector2 shoulder = Vector2.Lerp(back, crown, lane);
            Vector2 bevel = Vector2.Lerp(near, point, .23f + lane * .60f);
            Vector2 next = Vector2.Lerp(near, point, .27f + lane * .60f);
            float shade = opacity * Mathf.Clamp01(1.35f - lane * fall * 2f);
            canvas.Poly(index % 2 == 0 ? "#b68b63" : "#56423e", shade, shoulder, bevel, next);
        }

        canvas.Publish();
        return true;
    }

    /// <summary>由真正伤点向外定刃面的地面位置和投影高度。</summary>
    /// <param name="forward">沿刃向的地块距离。</param>
    /// <param name="across">横过刃向的地块距离。</param>
    /// <param name="height">相对伤点的离地高度。</param>
    private Vector2 Project(float forward, float across, float height)
    {
        Vector2 map = (Vector2)(contact - foot) + direction * forward + side * across;
        return new Vector2(Size * .5f + map.x * Density,
            Size * .5f - (map.y + height + contact.z - foot.z) * Density);
    }

    /// <summary>退出施放时回收大画面。</summary>
    public void Dispose() => canvas.Dispose();
}
