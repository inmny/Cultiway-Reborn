using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把掌中短枝翻成有根影、木干与分叉树冠的巨相，真正搭人的仍是原枝梢。</summary>
internal sealed class GuideBranchGrandDrawing : IDisposable
{
    /// <summary>按原版地块定画布，给旋转后的长根和高枝留出四周空隙。</summary>
    private const int Size = 336;
    private const float Density = 10f;

    /// <summary>暗皮、湿木、木纹、嫩叶与新折面的材料色。</summary>
    private const string Bark = "#292b24", Wood = "#835a39", Grain = "#c7945d", Pith = "#edc383",
        Leaf = "#778650", LeafDark = "#454e35";

    /// <summary>每拍的增长、阵位和共用地图画层。</summary>
    private readonly SpellAppearance appearance;
    private readonly int slot;
    private readonly PixelWorldCanvas roots, crown;
    private Vector2 centre;

    /// <summary>在人物后方画木干和树冠，在地面层画投影与停点。</summary>
    /// <param name="root">本次施放的画层根。</param>
    /// <param name="appearance">本拍的巨相倍率和增长时长。</param>
    /// <param name="slot">真实阵位，决定树冠偏向。</param>
    internal GuideBranchGrandDrawing(Transform root, SpellAppearance appearance, int slot)
    {
        this.appearance = appearance;
        this.slot = slot;
        roots = new PixelWorldCanvas(root, "引枝巨相 · 根影", RenderSortingLayerNames.EffectsBack_3, 0,
            Size, Size, Density);
        crown = new PixelWorldCanvas(root, "引枝巨相 · 举冠", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
    }

    /// <summary>沿真实枝梢牵出的方向生长，搭住时压低，松枝后按枝端、树干、根影的顺序收回。</summary>
    /// <param name="hand">真实掌前挂点。</param>
    /// <param name="tip">真实枝梢及其高度。</param>
    /// <param name="forward">出枝方向。</param>
    /// <param name="age">出枝后过了多久。</param>
    /// <param name="contactAge">搭住后经过的时间，负数表示尚未搭住。</param>
    /// <param name="recovery">收枝进度，负数表示尚未收枝。</param>
    /// <param name="pullStart">短拉开始时友方的真实脚点。</param>
    /// <param name="stop">已经确认的真实停步点。</param>
    /// <param name="settled">是否已确认停点。</param>
    internal void Draw(Vector3 hand, Vector3 tip, Vector2 forward, float age, float contactAge, float recovery,
        Vector2 pullStart, Vector2 stop, bool settled)
    {
        centre = (Vector2)hand + Vector2.up * 3f;
        roots.Place(centre, false);
        crown.Place(centre, false);
        roots.Clear();
        crown.Clear();

        float growTime = appearance.Seconds > 0f ? appearance.Seconds : .20f;
        float growth = Mathf.Max(0f, appearance.At(age, growTime) - 1f) * Mathf.Clamp01(age / .08f);
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(recovery));
        float full = Mathf.Min(5.5f, growth);
        float size = full * (1f - fold);
        float rootFold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .98f, recovery));
        float rootSize = full * (1f - rootFold);
        float weight = contactAge < 0f ? 0f : Mathf.SmoothStep(0f, 1f, contactAge / .08f);
        float lean = slot == 0 ? -1f : slot == 2 ? 1f : .25f;
        Vector2 side = new(-forward.y, forward.x);
        Vector3 heel = new(hand.x, hand.y, 0f);
        Vector3 end = Vector3.Lerp(tip, hand, fold);
        if (rootSize > .03f)
            PaintRoots(heel, end, forward, side, rootSize, weight, Mathf.Clamp01(rootSize * 1.4f));
        if (size > .03f)
        {
            Vector3 shoulder = Vector3.Lerp(hand, end, .29f) +
                (Vector3)(side * (.19f * size * lean) - forward * (.24f * size * weight)) +
                Vector3.forward * (size * Mathf.Lerp(1.06f, .63f, weight));
            Vector3 elbow = Vector3.Lerp(hand, end, .68f) +
                Vector3.forward * (size * Mathf.Lerp(.48f, .25f, weight));
            float opacity = Mathf.Clamp01(size * 1.4f);
            float trunk = size * Mathf.Lerp(1.6f, 1.95f, weight);
            Timber(heel, shoulder, trunk, size * 1.36f, opacity);
            Timber(shoulder, elbow, size * 1.36f, size * .70f, opacity);
            Timber(elbow, end, size * .70f, size * .13f, opacity);
            PaintForks(heel, shoulder, forward, side, size, lean, weight, fold, opacity);
        }
        if (settled && recovery < 1f && full > 0f && (stop - pullStart).sqrMagnitude > .0004f)
        {
            Vector2 point = Pixel(stop);
            Vector2 across = new(side.x, -side.y);
            float fade = 1f - rootFold;
            for (int lane = -1; lane <= 1; lane += 2)
            {
                Vector2 foot = point + across * (lane * 3.2f);
                Vector2 tail = Pixel(pullStart) + across * (lane * 3.2f);
                roots.Bar(tail, foot, 2.1f, Bark, .80f * fade);
                roots.Bar(Vector2.Lerp(tail, foot, .5f), foot, 1.05f, Pith, .87f * fade);
            }
        }

        roots.Publish();
        crown.Publish();
    }

    /// <summary>从掌下把根影朝两翼撑开，枝影仍沿真实的搭枝方向落地。</summary>
    /// <param name="heel">掌下的真实地面位置。</param>
    /// <param name="end">当前枝尖。</param>
    /// <param name="forward">出枝方向。</param>
    /// <param name="side">地面横向。</param>
    /// <param name="size">当前能见的根幅。</param>
    /// <param name="weight">搭枝后压下的程度。</param>
    /// <param name="opacity">根影的不透明度。</param>
    private void PaintRoots(Vector3 heel, Vector3 end, Vector2 forward, Vector2 side, float size,
        float weight, float opacity)
    {
        Vector2 root = Pixel(heel), contact = Pixel(end);
        roots.Bar(root, contact, size * Mathf.Lerp(.6f, 1.14f, weight), Bark, opacity * .56f);
        for (int lane = -3; lane <= 3; lane++)
        {
            float along = .14f + .30f * lane;
            float cross = .27f * lane;
            Vector2 knee = (Vector2)heel + (forward * along + side * cross) * size;
            Vector2 point = knee + (forward * (along - .17f) + side * (cross * .53f)) * size;
            Vector2 corner = Pixel(knee), tip = Pixel(point);
            roots.Bar(root, corner, size * 1.18f, Bark, opacity * .76f);
            roots.Bar(corner, tip, size * .58f, Bark, opacity * .67f);
            roots.Bar(Vector2.Lerp(root, corner, .30f), corner, size * .33f, Grain, opacity * .61f);
            roots.Bar(corner, Vector2.Lerp(corner, tip, .67f), size * .23f, Grain, opacity * .55f);
            if (Mathf.Abs(lane) >= 2)
            {
                Vector2 junction = Vector2.Lerp(corner, tip, .55f);
                Vector2 tine = Pixel(Vector2.Lerp(knee, point, .72f) +
                    side * (-Mathf.Sign(lane) * size * .29f));
                roots.Bar(junction, tine, size * .34f, Bark, opacity * .66f);
                roots.Bar(junction, Vector2.Lerp(junction, tine, .63f), size * .14f, Grain, opacity * .45f);
            }
        }
    }

    /// <summary>树冠分批长出五束侧枝。高枝先折回，枝脊和根影再收尽。</summary>
    /// <param name="heel">木干起点。</param>
    /// <param name="shoulder">木干拱顶。</param>
    /// <param name="forward">出枝方向。</param>
    /// <param name="side">树冠横向。</param>
    /// <param name="size">当前巨相大小。</param>
    /// <param name="lean">本阵位的偏向。</param>
    /// <param name="weight">枝尖搭住后树冠随之压低的程度。</param>
    /// <param name="fold">收枝进度。</param>
    /// <param name="opacity">本拍枝材显色程度。</param>
    private void PaintForks(Vector3 heel, Vector3 shoulder, Vector2 forward, Vector2 side, float size,
        float lean, float weight, float fold, float opacity)
    {
        for (int fork = 0; fork < 5; fork++)
        {
            float lane = fork - 2f;
            float spread = Mathf.Max(0f, size - .25f * Mathf.Abs(lane)) *
                (1f - fold * (.42f + .18f * Mathf.Abs(lane)));
            if (spread < .08f) continue;
            Vector3 knot = Vector3.Lerp(heel, shoulder, .50f + fork * .10f);
            Vector2 direction = side * (lane * .45f + lean * .28f) +
                forward * (lane * .64f - .10f + lean * .15f);
            Vector3 bend = knot + (Vector3)(direction * (spread * .58f)) +
                Vector3.forward * (spread * Mathf.Lerp(.46f, .29f, weight));
            Vector3 twig = bend + (Vector3)(direction * (spread * .42f)) +
                Vector3.forward * (spread * (.52f - .13f * Mathf.Abs(lane)));
            Timber(knot, bend, spread * 1.04f, spread * .61f, opacity);
            Timber(bend, twig, spread * .61f, spread * .18f, opacity);
            Vector3 spur = Vector3.Lerp(bend, twig, .53f) +
                (Vector3)(side * (spread * .32f * (fork % 2 == 0 ? -1f : 1f))) +
                Vector3.forward * (spread * .28f);
            Timber(bend, spur, spread * .45f, spread * .12f, opacity);
            Vector2 from = Raised(bend), to = Raised(twig);
            Vector2 vein = to - from;
            Vector2 edge = new(-vein.y, vein.x);
            edge = edge.normalized * (spread * .8f);
            Vector2 bud = Vector2.Lerp(from, to, .62f);
            crown.Poly(LeafDark, opacity, bud, to - edge, to + vein * .27f, to + edge);
            crown.Poly(Leaf, opacity, bud, to, to + vein * .27f, to + edge * .65f);
        }
    }

    /// <summary>在两个带高度的枝节之间画带木纹的楔形截面。</summary>
    /// <param name="from">较粗的枝节。</param>
    /// <param name="to">较细的枝节。</param>
    /// <param name="baseWidth">粗端半宽，单位为像素。</param>
    /// <param name="tipWidth">细端半宽，单位为像素。</param>
    /// <param name="opacity">枝材显色程度。</param>
    private void Timber(Vector3 from, Vector3 to, float baseWidth, float tipWidth, float opacity)
    {
        Vector2 a = Raised(from), b = Raised(to);
        Vector2 axis = (b - a).normalized;
        Vector2 side = new(-axis.y, axis.x);
        crown.Poly(Bark, opacity, a - side * baseWidth, a + side * baseWidth,
            b + side * tipWidth, b - side * tipWidth);
        crown.Poly(Wood, opacity, a - side * (baseWidth * .63f), a + side * (baseWidth * .49f),
            b + side * (tipWidth * .53f), b - side * (tipWidth * .68f));
        crown.Bar(a + side * (baseWidth * .31f), b + side * (tipWidth * .25f),
            Mathf.Max(.45f, tipWidth * .24f), Grain, opacity);
        crown.Disc(a, baseWidth * .64f, baseWidth * .48f, Wood, opacity);
    }

    /// <summary>从实际地面贴点取得像素位置。</summary>
    private Vector2 Pixel(Vector2 point) => new(Size * .5f + (point.x - centre.x) * Density,
        Size * .5f - (point.y - centre.y) * Density);

    /// <summary>抬起枝身和树冠，地面投影仍使用原坐标。</summary>
    private Vector2 Raised(Vector3 point) => Pixel((Vector2)point + Vector2.up * point.z);

    /// <summary>结束或换世界时清掉根影和树冠。</summary>
    public void Dispose()
    {
        roots.Dispose();
        crown.Dispose();
    }
}
