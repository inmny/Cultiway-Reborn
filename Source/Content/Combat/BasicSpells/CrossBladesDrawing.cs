using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CrossBladesCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从真实双刃顶点绘制暗钢、斜棱、断端和离脊碎屑。</summary>
internal sealed class CrossBladesDrawing : IDisposable
{
    /// <summary>画布范围及原版地块对应的整像素数。</summary>
    private const int CanvasSize = 104;
    private const float SpineGone = .182f;
    /// <summary>确伤余像的自然结束时间，从交锋算起。</summary>
    internal const float AfterimageEnd = 1.95f;

    /// <summary>地面投影和身后材料留在下层，近侧斜刃及触点用上层。</summary>
    private readonly PixelWorldCanvas back, front;
    private Vector3 foot;
    private Vector2 anchor;
    private readonly int seed;
    /// <summary>刃脊先长后裂，影线与刃脚仍用实际接触的轮廓。</summary>
    private readonly SpellAppearance appearance;
    private readonly float density;
    /// <summary>固定像素密度下容纳长刃与余屑所需的边长。</summary>
    private readonly int canvasSize;

    /// <summary>每道刃重新填入自己的顶面、侧壁和真实地面轮廓。</summary>
    private readonly Vector2[] top = new Vector2[Outline.Length];
    private readonly Vector2[] bottom = new Vector2[Outline.Length];
    private readonly Vector2[] shadow = new Vector2[Outline.Length];
    private readonly Vector2[] ridge = new Vector2[Outline.Length];

    /// <summary>建立固定在脚下的原版画布。</summary>
    /// <param name="parent">当前世界的特效根物件。</param>
    /// <param name="foot">施术者出招的实际脚位。</param>
    /// <param name="seed">为这一次施放固定碎片变化。</param>
    /// <param name="span">刃体沿出手方向伸展的比例。</param>
    /// <param name="appearance">高刃脊伸展的比例和时间。</param>
    internal CrossBladesDrawing(Transform parent, Vector3 foot, int seed, float span, SpellAppearance appearance)
    {
        this.seed = seed;
        // 把最大的刃脊限制在本术画布可容纳的范围内。
        this.appearance = new SpellAppearance(Mathf.Min(appearance.Target, 10f), appearance.Seconds);
        density = this.appearance.Target > 1f ? 8f : 16f;
        canvasSize = this.appearance.Target > 1f
            ? Mathf.CeilToInt(2f * density * (4f + span * 2.3f + (this.appearance.Target - 1f) * 3.9f))
            : Mathf.CeilToInt(CanvasSize * Mathf.Max(1f, span));
        back = new PixelWorldCanvas(parent, "交刃 · 地面与背刃", RenderSortingLayerNames.Objects_4, -96,
            canvasSize, canvasSize, density);
        front = new PixelWorldCanvas(parent, "交刃 · 近刃与碎屑", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSize, canvasSize, density);
        Place(foot, false);
    }

    internal void Place(Vector3 position, bool raised)
    {
        foot = position;
        anchor = (Vector2)position + (raised ? Vector2.up * position.z : Vector2.zero);
        back.Place(anchor, false);
        front.Place(anchor, false);
    }

    /// <summary>按真实刃面前后叠放，只在交锋当拍抬亮棱线，余光随已经确认的作用出现。</summary>
    /// <param name="low">相对较低的短刃。</param>
    /// <param name="high">相对较高的短刃。</param>
    /// <param name="elapsed">本次施放的世界秒数。</param>
    /// <param name="after">交锋以来经过的秒数，未交锋时为负数。</param>
    /// <param name="impacts">已经确认扣血或吸盾的真实触点。</param>
    /// <param name="confirmedAge">确认有实际金伤后的交锋年龄。没有金伤时为负。</param>
    internal void Draw(Blade low, Blade high, float elapsed, float after, List<BladeContact> impacts, float confirmedAge)
    {
        back.Clear();
        front.Clear();
        PaintAfterimage(low, high, confirmedAge);
        float formed = Mathf.InverseLerp(.025f, .096f, elapsed);
        float shine = after < 0f ? .07f * formed : 1f - Mathf.SmoothStep(0f, 1f, after / EdgeOut);
        float rise = appearance.Target > 1f
            ? appearance.At(elapsed * appearance.Seconds / MeetAt, appearance.Seconds) - 1f
            : 0f;
        float press = after < 0f ? 1f : 1f - .23f * Mathf.SmoothStep(0f, 1f, after / EdgeOut);
        float spineAge = rise > 0f && after >= 0f ? Mathf.Max(0f, after - .038f) : after;
        if (formed > 0f && spineAge < SpineGone)
        {
            DrawBlade(low, false, formed, shine, spineAge, rise, press);
            DrawBlade(high, true, formed, shine, spineAge, rise, press);
        }
        if (after >= 0f && after < EdgeOut && low.Block == null && high.Block == null)
            DrawCrossing(low, high, shine);
        if (after >= BreakAfter && after < FadeAfter)
        {
            DrawShards(low, 0, after);
            DrawShards(high, 3, after);
            if (rise > 0f)
            {
                DrawRidgeFragments(low, false, rise, after, press);
                DrawRidgeFragments(high, true, rise, after, press);
            }
        }
        if (after >= 0f && after < .107f)
        {
            if (low.Block != null) DrawPin(low.Stop, low.Axis, after, false);
            if (high.Block != null) DrawPin(high.Stop, high.Axis, after, false);
            foreach (BladeContact impact in impacts) DrawPin(impact.Point, impact.Axis, after, true);
        }
        back.Publish();
        front.Publish();
    }

    /// <summary>实际刃已散尽，独立的余像继续向地面压低，直至全部消失。</summary>
    internal void DrawAfterimage(Blade low, Blade high, float age)
    {
        back.Clear();
        front.Clear();
        PaintAfterimage(low, high, age);
        back.Publish();
        front.Publish();
    }

    /// <summary>原位留下淡钢和投影，投影覆盖空中刃脊的轮廓且没有伤害。</summary>
    private void PaintAfterimage(Blade low, Blade high, float age)
    {
        if (appearance.Target <= 1f || age < .32f) return;
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.38f, AfterimageEnd, age));
        float opacity = fade * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .65f, age));
        float press = Mathf.Lerp(.72f, .12f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, AfterimageEnd, age)));
        PaintAfterimageBlade(low, false, opacity, press);
        PaintAfterimageBlade(high, true, opacity, press);
    }

    /// <summary>余像的棱线从真实刃脊重取，墙后没有伸出去的影子。</summary>
    private void PaintAfterimageBlade(Blade blade, bool upper, float opacity, float press)
    {
        if (blade.Shape.Prism == null) return;
        float rise = appearance.Target - 1f;
        for (int index = 0; index < Outline.Length; index++)
        {
            Vector3 vertex = RidgeVertex(blade, upper, index, rise, press);
            shadow[index] = Ground(vertex);
            ridge[index] = Project(vertex);
        }
        back.Poly("#362f2d", opacity * .44f, shadow);
        back.Poly("#b9a286", opacity * .27f, ridge);
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            back.Bar(shadow[index], shadow[next], 1.15f, "#665749", opacity * .55f);
            back.Bar(ridge[index], ridge[next], 1.3f, "#e3c3a2", opacity * .42f);
        }
        back.Bar(ridge[0], ridge[3], 1.7f, "#e5c9aa", opacity * .55f);
    }

    /// <summary>暗侧壁托着有棱角的暗钢面。最亮的细面只沿切口走。</summary>
    /// <param name="blade">画面与接触共用的刃体。</param>
    /// <param name="upper">是否采用上刃的浅钢色。</param>
    /// <param name="formed">凝刃显现程度。</param>
    /// <param name="shine">薄棱闪亮程度。</param>
    /// <param name="after">交锋后已经过去多久。</param>
    /// <param name="rise">高刃脊已展开的幅度。</param>
    /// <param name="press">交锋后刃脊向实际刃脚下压的高度比例。</param>
    private void DrawBlade(Blade blade, bool upper, float formed, float shine, float after, float rise, float press)
    {
        if (blade.Shape.Prism == null) return;
        var prism = blade.Shape.Prism.Pose;
        int count = Outline.Length;
        float broken = Mathf.InverseLerp(BreakAfter, SpineGone, after);
        float trim = after < BreakAfter ? 0f : .28f + .52f * broken;
        float opacity = formed * (1f - Mathf.SmoothStep(0f, 1f, broken));
        for (int index = 0; index < count; index++)
        {
            Vector3 lower = Trim(prism.Vertex(index), blade, trim);
            shadow[index] = Ground(lower);
            top[index] = Project(Trim(prism.Vertex(index + count), blade, trim));
            bottom[index] = Project(lower);
        }

        back.Poly("#2c2827", opacity * .32f, shadow);
        PixelWorldCanvas layer = Layer(blade.Shape.A);
        if (rise > 0f)
            DrawRidge(blade, layer, upper, rise, press, trim, opacity, shine);
        for (int index = 0; index < count; index++)
        {
            int next = (index + 1) % count;
            layer.Poly(index is 3 or 4 ? "#594130" : "#302c34", opacity,
                bottom[index], bottom[next], top[next], top[index]);
        }

        Vector2 tail = Vector2.Lerp(top[0], top[5], .19f);
        Vector2 spine = Vector2.Lerp(top[2], top[4], .39f);
        Vector2 edge = Vector2.Lerp(top[2], top[4], .76f);
        Vector2 root = Vector2.Lerp(top[5], tail, .31f);
        layer.Poly("#24232e", opacity, top);
        layer.Poly(upper ? "#62616e" : "#494b5a", opacity,
            tail, Vector2.Lerp(top[0], top[1], .87f), Vector2.Lerp(top[2], spine, .16f),
            Vector2.Lerp(top[3], spine, .12f), spine);
        layer.Poly(upper ? "#ab8459" : "#8c6548", opacity, tail, spine,
            Vector2.Lerp(top[3], spine, .12f), top[3], edge, root);
        layer.Poly(upper ? "#e8ba78" : "#c69a6a", opacity * (.59f + .41f * shine),
            root, edge, top[3], top[4], Vector2.Lerp(top[5], top[4], .23f));
        if (shine > .13f)
            layer.Poly(upper ? "#fff3ca" : "#ffe1a8", opacity * shine,
                Vector2.Lerp(root, edge, .24f), edge, top[3], Vector2.Lerp(top[4], top[3], .20f));
    }

    /// <summary>顶脊从实体钢刃的六个转折升起，翼位展宽，受阻侧只保留原有挡面上空的断脊。</summary>
    private Vector3 RidgeVertex(Blade blade, bool upper, int index, float rise, float press)
    {
        Vector3 point = blade.Shape.Prism.Pose.Vertex(index + Outline.Length);
        float bevel = index switch { 0 => .18f, 1 => .64f, 2 => 1f, 3 => .72f, 4 => .45f, _ => .30f };
        if (blade.Block == null)
        {
            Vector2 side = new(-blade.Axis.y, blade.Axis.x);
            // 两脊向相反侧挑起，远看仍能读到交错的两片钢面。
            float flare = upper ? -.29f : .35f;
            Vector2 forward = ((Vector2)(blade.Shape.A - foot)).normalized;
            point += (Vector3)(blade.Axis * (Outline[index].x * rise * 1.45f) +
                side * (Outline[index].y * rise * .55f + rise * bevel * flare) + forward * (rise * .55f));
        }
        point.z += rise * bevel * (upper ? 1.58f : .72f) * press;
        return point;
    }

    /// <summary>刃脚在地面留下六边影线，离地钢脊由厚侧壁和层层锻纹撑起。</summary>
    private void DrawRidge(Blade blade, PixelWorldCanvas layer, bool upper, float rise, float press,
        float trim, float opacity, float shine)
    {
        for (int index = 0; index < Outline.Length; index++)
            ridge[index] = Project(Trim(RidgeVertex(blade, upper, index, rise, press), blade, trim));
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            layer.Poly(index is 2 or 3 ? "#675045" : "#3e3948", opacity, top[index], top[next], ridge[next], ridge[index]);
            back.Bar(shadow[index], shadow[next], 1.35f + Mathf.Min(1.25f, rise * .18f),
                "#e0b980", opacity * .78f);
        }

        layer.Poly("#35354a", opacity, ridge);
        layer.Poly(upper ? "#b3a8b8" : "#777583", opacity, ridge[0], ridge[1], ridge[2], ridge[3]);
        layer.Poly(upper ? "#dfad71" : "#a78769", opacity, ridge[0], ridge[3], ridge[4], ridge[5]);
        layer.Bar(ridge[0], ridge[3], 1.3f + rise * .20f, "#ffe2b0", opacity * .86f);
        int bands = Mathf.CeilToInt(rise * 2f);
        for (int index = 1; index <= bands; index++)
        {
            float part = index / (bands + 1f);
            Vector2 rib = Vector2.Lerp(ridge[0], ridge[2], part);
            Vector2 edge = Vector2.Lerp(ridge[5], ridge[3], part);
            Vector2 footRib = Vector2.Lerp(top[5], top[3], part);
            layer.Bar(rib, edge, 1.1f, "#514354", opacity * .64f);
            layer.Bar(edge, footRib, 1.15f, "#efba7c", opacity * .60f);
        }
        layer.Bar(ridge[2], ridge[3], 1.25f + .85f * shine, "#ffdb9e", opacity);
        layer.Bar(ridge[3], ridge[4], 1.55f + shine, "#fff0c5", opacity);
    }

    /// <summary>巨刃散尽时，钢脊沿锻纹分裂并向地面回落。</summary>
    private void DrawRidgeFragments(Blade blade, bool upper, float rise, float after, float press)
    {
        if (blade.Shape.Prism == null) return;
        Vector2 side = new(-blade.Axis.y, blade.Axis.x);
        int count = Mathf.CeilToInt(rise * 2.3f);
        for (int index = 0; index < count; index++)
        {
            float noise = PixelMotion.Noise(seed, index + (upper ? 25 : 10));
            float part = (index + .5f) / count;
            float age = Mathf.InverseLerp(BreakAfter + noise * .03f, FadeAfter, after);
            int left = index % Outline.Length;
            var point = Vector3.Lerp(RidgeVertex(blade, upper, left, rise, press),
                RidgeVertex(blade, upper, (left + 1) % Outline.Length, rise, press), noise);
            Vector2 drift = blade.Axis * ((part - .5f) * 1.2f) + side * (upper ? -.72f : .72f);
            point += (Vector3)(drift * (rise * .21f * age));
            point.z = Mathf.Lerp(point.z, foot.z, age * age);
            Vector2 p = Project(point);
            Vector2 shaft = new(blade.Axis.x * (4f + 4f * noise), -blade.Axis.y * (4f + 4f * noise) + 3f);
            Vector2 bevel = new(-shaft.y * .38f, shaft.x * .38f);
            Layer(point).Poly("#bd946f", 1f - age, p - shaft, p - bevel, p + shaft, p + bevel);
            Layer(point).Bar(p - shaft, p + bevel, 1.15f, "#ffe1a8", 1f - age);
        }
    }

    /// <summary>把已经断掉的两端从实体余像上缩去，棱背也稍稍变窄。</summary>
    /// <param name="point">原来断端附近的顶点。</param>
    /// <param name="blade">它所在的真实刃面。</param>
    /// <param name="trim">两端退去的比例。</param>
    private static Vector3 Trim(Vector3 point, Blade blade, float trim)
    {
        Vector2 offset = point - blade.Shape.A;
        Vector2 along = blade.Axis * Vector2.Dot(offset, blade.Axis);
        return point - (Vector3)((along + (offset - along) * .37f) * trim);
    }

    /// <summary>按高低投影后的两条刃脊求交，亮点贴在交叉处。</summary>
    /// <param name="low">较低的刃体。</param>
    /// <param name="high">较高的刃体。</param>
    /// <param name="shine">这次交锋余光。</param>
    private void DrawCrossing(Blade low, Blade high, float shine)
    {
        Vector2 first = Project(low.Shape.A), second = Project(high.Shape.A);
        Vector2 lowAxis = new(low.Axis.x, -low.Axis.y), highAxis = new(high.Axis.x, -high.Axis.y);
        Vector2 gap = second - first;
        float along = (gap.x * highAxis.y - gap.y * highAxis.x) /
            (lowAxis.x * highAxis.y - lowAxis.y * highAxis.x);
        Vector2 point = first + along * lowAxis;
        PixelWorldCanvas layer = Layer(high.Shape.A);
        layer.Bar(point - highAxis * (2f + 2.8f * shine), point + highAxis * (3f + 2.2f * shine),
            .71f, "#fff7da", shine);
        layer.Bar(point - lowAxis * 2.8f, point + lowAxis * 3.4f, .59f, "#ffe6a5", .8f * shine);
        layer.Box(point.x - .6f, point.y - .6f, 1.5f, 1.5f, "#fffbe3", shine);
    }

    /// <summary>几块小金屑从刃脊两端和其中一处棱口裂出去，然后回落。</summary>
    /// <param name="blade">余势的真实起点。</param>
    /// <param name="indexOffset">让两刃的金屑各有自己的运动。</param>
    /// <param name="after">交锋后的世界秒数。</param>
    private void DrawShards(Blade blade, int indexOffset, float after)
    {
        if (blade.Shape.Prism == null) return;
        var prism = blade.Shape.Prism.Pose;
        Vector2 side = new(-blade.Axis.y, blade.Axis.x);
        int count = Outline.Length;
        for (int index = 0; index < 3; index++)
        {
            float variation = PixelMotion.Noise(seed, indexOffset + index);
            float travel = Mathf.InverseLerp(BreakAfter + index * .016f, FadeAfter - variation * .045f, after);
            if (travel >= 1f || after < BreakAfter + index * .016f) continue;
            Vector3 root = prism.Vertex(count + (index == 0 ? 3 : index == 1 ? 0 : 4));
            Vector2 away = (blade.Axis * (index == 1 ? -.87f : .60f) +
                side * (index == 2 ? .97f : (indexOffset == 0 ? -.52f : .60f))).normalized;
            Vector3 point = root + (Vector3)(away * (.095f + (.28f + .28f * variation) * PixelMotion.EaseOut(travel)));
            point.z = Mathf.Max(foot.z + .012f, point.z + .33f * travel - .8f * travel * travel);
            Vector2 pixel = Project(point), lean = new Vector2(away.x, -away.y) * (1.3f + variation);
            Vector2 bevel = new(-lean.y * .53f, lean.x * .53f);
            var layer = Layer(point);
            float opacity = 1f - travel;
            layer.Poly("#43322a", opacity, pixel - lean, pixel + bevel, pixel + lean, pixel - bevel);
            layer.Bar(pixel - lean * .36f, pixel + lean * .66f + bevel * .20f, .55f,
                travel < .36f ? "#e9bc76" : "#a4794b", opacity);
        }
    }

    /// <summary>把很短的金色碎光放到实际身体或挡面触点。</summary>
    /// <param name="point">真实接触位置。</param>
    /// <param name="axis">该刃从尾到尖的方向。</param>
    /// <param name="after">交锋后的秒数。</param>
    /// <param name="hit">是否收到真实受击结果。</param>
    private void DrawPin(Vector3 point, Vector2 axis, float after, bool hit)
    {
        Vector2 at = Project(point);
        float age = Mathf.InverseLerp(0f, .107f, after);
        float size = appearance.Target > 1f ? 2.6f : 1f;
        Vector2 along = new Vector2(axis.x, -axis.y) * ((hit ? 4.3f : 3.1f) * size);
        Vector2 side = new(-along.y, along.x);
        front.Poly("#bb824d", 1f - age, at - along * .42f, at - side * .38f,
            at + along * (.9f + age), at + side * .39f);
        front.Bar(at - along * (.23f - age), at + along * (.56f + age), .62f,
            "#ffe5b7", (1f - age) * (1f - age));
    }

    /// <summary>原版单位按脚位分前后，足前或侧面的实体可以盖住近侧。</summary>
    /// <param name="point">刃体或碎片的实际地图位置。</param>
    private PixelWorldCanvas Layer(Vector3 point) => point.y > foot.y + .12f ? back : front;

    /// <summary>把离地高度沿原版画面向上投影。</summary>
    /// <param name="point">带有相对地表高度的真实位置。</param>
    private Vector2 Project(Vector3 point) => Ground(new Vector2(point.x, point.y + point.z));

    /// <summary>把地图位置换成从上往下的画布像素。</summary>
    /// <param name="point">待定位的地图平面点。</param>
    private Vector2 Ground(Vector2 point) => new(canvasSize * .5f + (point.x - anchor.x) * density,
        canvasSize * .5f - (point.y - anchor.y) * density);

    /// <summary>退出时归还前后两个画层。</summary>
    public void Dispose()
    {
        front.Dispose();
        back.Dispose();
    }
}

/// <summary>交锋结束后接管原画布，按世界时间散尽已确认金伤的余像。</summary>
internal sealed class CrossBladesAfterimage : MonoBehaviour
{
    /// <summary>原施放的世界、交锋时点、原画布及已解决遮挡的双刃。</summary>
    private MapBox map;
    private double struckAt;
    private CrossBladesDrawing drawing;
    private Blade low, high;

    /// <summary>余像挂在原世界特效根下，没有人物控制、伤害或阵位回调。</summary>
    /// <param name="root">本次施放的世界特效根。</param>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="drawing">从已完成的施放接管的画布。</param>
    /// <param name="low">已交锋的低刃。</param>
    /// <param name="high">已交锋的高刃。</param>
    /// <param name="age">交锋以来的世界秒数。</param>
    internal static void Keep(Transform root, MapBox map, CrossBladesDrawing drawing, Blade low, Blade high, float age)
    {
        var node = new GameObject("交刃 · 确伤余像");
        node.transform.SetParent(root, false);
        var afterimage = node.AddComponent<CrossBladesAfterimage>();
        afterimage.map = map;
        afterimage.struckAt = map.getCurWorldTime() - age;
        afterimage.drawing = drawing;
        afterimage.low = low;
        afterimage.high = high;
    }

    /// <summary>换世界或余像寿命到期时收回画布。</summary>
    private void LateUpdate()
    {
        if (map != World.world)
        {
            Destroy(gameObject);
            return;
        }
        float age = (float)(map.getCurWorldTime() - struckAt);
        if (age >= CrossBladesDrawing.AfterimageEnd) Destroy(gameObject);
        else drawing.DrawAfterimage(low, high, age);
    }

    /// <summary>销毁世界特效根时也归还转交来的两层画布。</summary>
    private void OnDestroy() => drawing?.Dispose();
}
