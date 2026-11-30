using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TwinLeafCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class TwinLeafCast
{
    private TwinLeafDrawing drawing;

    /// <summary>巨相多留一拍让两面卷合，普通叶沿原时点收尽。</summary>
    /// <param name="stop">叶的实际停点及停止原因。</param>
    private float LeafFade(Meeting stop) => stop.Fade + (HasLeafCanopy ? .14f : 0f);

    /// <summary>创建两层点采样画布，固定在本次施放的轨迹上。</summary>
    private void CreateDrawing() =>
        drawing = Own(new TwinLeafDrawing(Root, origin, LaunchPoint, forward, facingRight, unchecked((int)Id), appearance));

    /// <summary>原版整身在两次离手前各收肩一次，再沿原方向发力和回正。</summary>
    /// <param name="actor">当前绘制的原版人物。</param>
    /// <param name="renderer">人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || renderer.sprite == null) return false;
        return PaintPose(renderer, forward, facingRight, time, true);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool facingRight, float time, bool second)
    {
        if (renderer.sprite == null) return false;
        float tuck = Pulse(time, FirstRelease - .11f, FirstRelease - .026f, FirstRelease + .018f);
        float push = Pulse(time, FirstRelease - .012f, FirstRelease + .031f, FirstRelease + .109f);
        if (second)
        {
            tuck += Pulse(time, SecondRelease - .082f, SecondRelease - .022f, SecondRelease + .018f);
            push += Pulse(time, SecondRelease - .012f, SecondRelease + .031f, RecoverAt);
        }
        Vector2 lean = forward * (.22f * push - .13f * tuck);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.065f * tuck),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: facingRight);
        return true;
    }

    /// <summary>由收起、最明显动作和回正三个时点取得整身动作的幅度。</summary>
    /// <param name="at">当前时间。</param>
    /// <param name="begin">开始动作。</param>
    /// <param name="peak">动作幅度最大。</param>
    /// <param name="end">动作收完。</param>
    internal static float Pulse(float at, float begin, float peak, float end) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, peak, at)) *
        Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(peak, end, at));

    /// <summary>每枚叶按自己的离手、实际位置和停点绘制。</summary>
    /// <param name="at">本帧的实际时点。</param>
    private void Draw(float at)
    {
        drawing.Clear();
        drawing.DrawBeat(false, CentreAt(first, at), at - first.Release, Relative(first));
        drawing.DrawBeat(true, CentreAt(second, at), at - second.Release, Relative(second));
        drawing.Publish();

        static Meeting? Relative(Leaf leaf) => leaf.Stop is { } stop
            ? new Meeting(stop.Time - leaf.Release, stop.Point, stop.Kind, stop.Target) : null;
    }
}

internal sealed class TwinLeafDrawing : IDisposable
{
    private const int Density = 16, CanvasSize = 160, CanopyCanvasSize = 480;
    private const float CanopyLimit = 9.5f;
    private const string Edge = "#252D19", Fold = "#414821", Face = "#829346",
        Ridge = "#D4DE68", Bark = "#79613A", Chip = "#C6A564", Sap = "#ABBB51", GreenHeart = "#61742C";

    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2 canvasCentre;
    private readonly Vector3 origin, launch;
    private Vector2 forward, screenForward, screenCross;
    private readonly int seed;
    private readonly float contactScale;
    private readonly SpellAppearance appearance;
    private bool HasLeafCanopy => appearance.Target > 1f;
    private int DrawingSize => HasLeafCanopy ? CanopyCanvasSize : CanvasSize;

    internal TwinLeafDrawing(Transform root, Vector3 origin, Vector3 launch, Vector2 forward, bool facingRight,
        int seed, SpellAppearance appearance, float contactScale = 1f)
    {
        this.origin = origin;
        this.launch = launch;
        this.seed = seed;
        this.appearance = appearance;
        this.contactScale = contactScale;
        FaceAlong(forward, facingRight);
        ground = new PixelWorldCanvas(root, "连叶 · 影", RenderSortingLayerNames.Objects_4, -108,
            DrawingSize, DrawingSize, Density);
        air = new PixelWorldCanvas(root, "连叶 · 木叶", RenderSortingLayerNames.EffectsTop_5, 1,
            DrawingSize, DrawingSize, Density);
        Vector2 middle = (Vector2)origin + forward * (TwinLeafCast.Range * .5f);
        if (HasLeafCanopy) middle.y += 1.2f;
        canvasCentre = new Vector2(Mathf.Round(middle.x * Density), Mathf.Round(middle.y * Density)) / Density;
        ground.Place(canvasCentre, false);
        air.Place(canvasCentre, false);
    }

    internal void FaceAlong(Vector2 axis, bool right)
    {
        forward = axis;
        screenForward = new Vector2(forward.x, -forward.y);
        screenCross = new Vector2(-screenForward.y, screenForward.x) * (right ? 1f : -1f);
    }

    internal void Clear()
    {
        ground.Clear();
        air.Clear();
    }

    internal void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>先放出手前的一小段折纹，再画飞行实体，最后画实际触点或卷叶。</summary>
    /// <param name="leaf">当前这枚叶以及自己的出手和停点。</param>
    /// <param name="at">当前世界时点相对受理的时间。</param>
    internal void DrawBeat(bool rear, Vector3 centre, float age, Meeting? ended)
    {
        if (age < 0f)
        {
            if (HasLeafCanopy) DrawCanopyGather(age);
            float gather = Pulse(age, -.076f, -.020f, .012f);
            if (gather > 0f)
            {
                Vector2 hand = AirPixel(launch) - screenForward * (6.2f + gather * 1.8f);
                air.Poly(Fold, gather, hand - screenForward * 2.4f,
                    hand - screenCross * 2.2f, hand + screenForward * 3.4f, hand + screenCross);
                air.Bar(hand - screenForward * 1.4f, hand + screenForward * 2.7f, .55f, Ridge, gather);
            }
            return;
        }

        if (age < .054f)
        {
            float kick = 1f - age / .054f;
            Vector2 hand = AirPixel(launch) - screenForward * (7.2f - age * 21f);
            air.Poly(Face, kick, hand - screenCross * 2.6f, hand + screenForward * 4.6f,
                hand + screenCross * 1.7f, hand - screenForward * 3.2f);
            air.Bar(hand, hand + screenForward * 4.6f, .58f, Ridge, kick);
        }

        if (ended is { } stop)
        {
            float since = age - stop.Time;
            float fade = stop.Fade + (HasLeafCanopy ? .14f : 0f);
            if (since >= fade) return;
            if (HasLeafCanopy)
                DrawCanopy(rear, stop.Point, stop.Time, since / fade);
            if (since >= stop.Fade) return;
            if (stop.Kind == EffectEventKind.Recovering)
            {
                float curl = since / stop.Fade;
                Vector2 point = AirPixel(stop.Point) - screenForward * (5f + curl * 3f);
                air.Bar(point - screenForward * 3.2f, point + screenCross * 1.8f + screenForward * 2.7f,
                    1.3f - curl * .6f, Fold, 1f - curl);
            }
            else DrawChips(rear, stop, since);
            return;
        }

        Vector2 shadow = GroundPixel(centre);
        ground.Bar(shadow - screenForward * 6f, shadow + screenForward * 6f, 1.1f, Edge, .28f);
        if (HasLeafCanopy) DrawCanopy(rear, centre + (Vector3)(forward * HalfLength * contactScale), age, 0f);
        DrawLeaf(centre, age);
    }

    /// <summary>起手时，施术者脚下的两根短叶柄沿这拍的来向分开。</summary>
    /// <param name="age">距当前木叶离手的时间。</param>
    private void DrawCanopyGather(float age)
    {
        float open = Mathf.InverseLerp(-.12f, 0f, age);
        Vector2 foot = GroundPixel(origin);
        Vector2 tip = foot + screenForward * (Density * (.2f + 2.25f * open));
        Vector2 left = foot - screenCross * (Density * 1.65f * open);
        Vector2 right = foot + screenCross * (Density * 1.65f * open);
        Vector2 fork = Vector2.Lerp(foot, tip, .63f);
        ground.Poly(Edge, open * .82f, left, fork, tip, right, foot);
        ground.Poly(GreenHeart, open, left, fork, tip, foot);
        ground.Bar(left, fork, 3.2f, Ridge, open);
        ground.Bar(right, fork, 2.4f, Chip, open);
    }

    /// <summary>从真实叶尖向后展开折叶。地上留下侧翼影，上方的中央脊折起两扇叶面。</summary>
    /// <param name="leaf">前拍先露一侧叶面，后拍从另一侧翻开。</param>
    /// <param name="tip">飞行中的物理叶尖，或已经确认的接触点。</param>
    /// <param name="age">从离手至当前飞行点的时间。</param>
    /// <param name="fold">接触后从零到一的卷叶进度。</param>
    private void DrawCanopy(bool rear, Vector3 tip, float age, float fold)
    {
        float growth = Mathf.Min(CanopyLimit, appearance.At(Mathf.Max(0f, age), appearance.Seconds)) - 1f;
        float curl = Mathf.SmoothStep(0f, 1f, fold);
        float spread = growth * (1f - curl);
        float travel = Mathf.Max(0f, Vector2.Dot((Vector2)(tip - origin), forward));
        float length = Mathf.Min(.55f + spread * .8f, travel);
        float width = .27f + spread * .73f;
        float height = spread * .54f;
        float opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(growth)) * (1f - curl);
        float roll = Mathf.Sin(age * 13f + (rear ? .65f : 0f)) * height * .18f;
        Vector2 across = new Vector2(-forward.y, forward.x) * (rear ? -1f : 1f);

        Vector2 Ground(float back, float side) =>
            GroundPixel((Vector2)tip - forward * (back * length) + across * (side * width));
        Vector2 Lift(float back, float side, float rise) =>
            Ground(back, side) - Vector2.up * (Mathf.Max(.04f, tip.z + rise * height + side * roll) * Density);

        ground.Poly(Edge, opacity * .52f, Ground(0f, 0f), Ground(.38f, 1f), Ground(.69f, .82f),
            Ground(1f, 0f), Ground(.66f, -.85f), Ground(.32f, -.9f));
        ground.Bar(Ground(.12f, 0f), Ground(.93f, 0f), 1.6f, Ridge, opacity * .61f);
        for (int rib = 0; rib < 4; rib++)
        {
            float back = .22f + rib * .16f;
            float side = (1f - back) * .93f;
            Vector2 stemFoot = Ground(back, 0f);
            ground.Bar(stemFoot, Ground(back + .12f, side), 1.85f, Face, opacity * .79f);
            ground.Bar(stemFoot, Ground(back + .12f, -side), 1.85f, Face, opacity * .79f);
        }

        Vector2 point = Lift(0f, 0f, 0f), crown = Lift(.43f, 0f, 1f), stem = Lift(1f, 0f, .06f);
        Vector2 leftShoulder = Lift(.37f, 1f, .16f), rightShoulder = Lift(.40f, -1f, .26f);
        air.Poly(Edge, opacity, point, Lift(.23f, .67f, .24f), leftShoulder, Lift(.47f, .83f, .12f),
            Lift(.63f, .95f, .08f), Lift(.73f, .56f, .04f), stem, Lift(.71f, -.59f, .08f),
            Lift(.58f, -.91f, .14f), Lift(.49f, -.83f, .21f), rightShoulder);
        air.Poly(Fold, opacity, point, crown, stem, Lift(.71f, -.51f, .11f),
            Lift(.58f, -.83f, .16f), Lift(.49f, -.75f, .22f), Lift(.40f, -.89f, .27f));
        air.Poly(Face, opacity, point, Lift(.23f, .58f, .26f), Lift(.37f, .91f, .18f),
            Lift(.47f, .74f, .14f), Lift(.62f, .83f, .1f), Lift(.72f, .48f, .06f), stem, crown);
        air.Poly(Sap, opacity * .93f, point, Lift(.32f, .43f, .48f), Lift(.54f, .34f, .61f),
            Lift(.77f, .30f, .27f), stem, crown);
        air.Poly(GreenHeart, opacity, rightShoulder, Lift(.49f, -.83f, .21f), Lift(.58f, -.91f, .14f),
            Lift(.72f, -.61f, .08f), Lift(.70f, -.65f, -.1f), Lift(.56f, -.94f, -.075f),
            Lift(.43f, -.99f, .015f));
        air.Bar(point, crown, 2.55f, Ridge, opacity);
        air.Bar(crown, stem, 1.85f, Chip, opacity);

        // 由叶脊向两侧长出分段叶脉，两侧露出的时点和弧度各有变化。
        for (int rib = 0; rib < 4; rib++)
        {
            float back = .21f + rib * .15f;
            float vein = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rib * .45f, 1.1f + rib * .45f, spread));
            float high = back < .43f ? back / .43f : (1f - back) / .57f;
            Vector2 root = Lift(back, 0f, high);
            air.Bar(root, Lift(back + .13f, .78f * vein, .17f), 1.03f, Ridge, opacity * vein);
            air.Bar(root, Lift(back + .16f, -.78f * vein, .21f), 1.03f, Face, opacity * vein);
        }
    }

    /// <summary>叶尖沿真实方向，离手时叶尾伸开，飞行时黄绿脊随暗面翻动。</summary>
    /// <param name="centre">木叶的当前中心和高度。</param>
    /// <param name="age">离手后的世界秒数。</param>
    private void DrawLeaf(Vector3 centre, float age)
    {
        Vector2 pixel = AirPixel(centre);
        Vector2 axis = screenForward * (HalfLength * Density * contactScale), side = screenCross * (Radius * Density * contactScale);
        float open = Mathf.SmoothStep(.55f, 1f, Mathf.InverseLerp(0f, .058f, age));
        float roll = Mathf.Sin(age * 19f) * .28f;
        Vector2 tip = At(1f, 0f), shoulder = At(.02f, .93f + roll),
            heel = At(-.53f * open, .69f + roll), tail = At(-open, -.12f),
            lower = At(-.30f * open, -.97f + roll), fold = At(-.39f * open, -.02f + roll),
            nose = At(.72f, .04f), stem = At(-.78f * open, -.10f);

        air.Poly(Edge, 1f, tip, At(.43f, .47f), shoulder, heel, tail, lower, At(.32f, -.60f + roll));
        air.Poly(Fold, 1f, nose, At(.28f, -.48f + roll), At(-.28f * open, -.72f + roll), stem, fold);
        air.Poly(Face, 1f, nose, At(.03f, .73f + roll), At(-.50f * open, .50f + roll), stem, fold);
        air.Bar(stem, fold, .53f, Chip);
        air.Bar(fold, nose, .60f, Ridge);

        Vector2 At(float along, float across) => pixel + axis * along + side * across;
    }

    /// <summary>木屑从同一个真触点向迎击面两侧落开，墙上的碎屑往来路弹回。</summary>
    /// <param name="leaf">触点所属拍号，用于固定这批碎屑的形状。</param>
    /// <param name="stop">实际交锋点和停止原因。</param>
    /// <param name="age">触点后的世界时间。</param>
    private void DrawChips(bool rear, Meeting stop, float age)
    {
        Vector2 contact = AirPixel(stop.Point);
        float crush = 1f - Mathf.InverseLerp(0f, .064f, age);
        air.Poly(Edge, crush, contact, contact + screenCross * 3.1f,
            contact - screenForward * 7.5f, contact - screenCross * 2.4f);
        air.Bar(contact - screenForward * 3.3f, contact, .72f, Ridge, crush);
        int chipSeed = seed + (rear ? 113 : 29);
        for (int index = 0; index < 6; index++)
        {
            float scatter = PixelMotion.Noise(chipSeed, index);
            float delay = (index / 2) * .009f, drift = age - delay;
            if (drift <= 0f) continue;
            float life = stop.Fade - delay - scatter * .028f;
            float part = Mathf.Clamp01(drift / life);
            float speed = Mathf.Lerp(21f, 45f, scatter);
            Vector2 spread = screenCross * ((index % 2 == 0 ? 1f : -1f) * (.36f + scatter));
            Vector2 travel = (spread - screenForward * (stop.Kind == EffectEventKind.Clash ? .74f : .26f)) *
                             (speed * drift * (1f - .40f * part));
            Vector2 pixel = contact + travel + Vector2.down * (part * part * 2.4f - part * 2.7f);
            float size = Mathf.Lerp(index < 2 ? 3.4f : 2.1f, .65f, part);
            float opacity = 1f - Mathf.InverseLerp(.52f, 1f, part);
            Vector2 slant = screenForward * (.94f - .75f * part) + spread * .58f;
            air.Bar(pixel - slant * size * .48f, pixel + slant * size * .52f,
                size * .25f, Bark, opacity);
            air.Box(pixel.x, pixel.y, 1f, 1f, index < 2 ? Chip : Face, opacity);
        }
    }

    /// <summary>地面位置转为画布位置，画布朝下为正。</summary>
    /// <param name="point">实际地图坐标。</param>
    private Vector2 GroundPixel(Vector2 point) =>
        new(DrawingSize * .5f + (point.x - canvasCentre.x) * Density,
            DrawingSize * .5f - (point.y - canvasCentre.y) * Density);

    /// <summary>离地高度抬起空中木片，脚下影子仍用地面坐标。</summary>
    /// <param name="point">带实际高度的地面位置。</param>
    private Vector2 AirPixel(Vector3 point) => GroundPixel((Vector2)point + Vector2.up * point.z);

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
