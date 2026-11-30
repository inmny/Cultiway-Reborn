using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SplitFrostCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SplitFrostDrawing : IDisposable
{
    /// <summary>每格像素数、画布边长和碎屑的最长停留时间。</summary>
    private const int Density = 16, CanvasSize = 192;
    internal const float ShatterLife = .29f;

    /// <summary>用深蓝外缘、厚侧面和接近冰白的窄反光画实体，另给脚下留暗影。</summary>
    private const string Rim = "#132947", DeepIce = "#284F91", BlueIce = "#4386C7", ClearIce = "#74C4E7",
        BrightIce = "#B2EAF5", Glint = "#ECFEFF", Shadow = "#1B303C";

    /// <summary>脚下影子和抬高的冰片分别摆放。</summary>
    private PixelWorldCanvas ground, air;
    private Vector2 canvasCentre;
    private readonly SpellAppearance crest;
    private readonly int id;
    private Vector2 forward;

    /// <summary>给抬高的冰脊和两侧余影留下边缘空位。</summary>
    private int DrawingSize => crest.Target > 1f ? 512 : CanvasSize;

    /// <summary>等巨相的断棱落下再报告散尽。</summary>
    internal float RecoveryLife => crest.Target > 1f ? GrandBreakLife : ShatterLife;

    /// <summary>世界画布随本次施放一起回收。</summary>
    internal SplitFrostDrawing(Transform root, SpellAppearance crest, int id)
    {
        this.crest = crest;
        this.id = id;
        ground = new PixelWorldCanvas(root, "分霜 · 影", RenderSortingLayerNames.Objects_4, -108,
            DrawingSize, DrawingSize, Density);
        air = new PixelWorldCanvas(root, "分霜 · 冰叶", RenderSortingLayerNames.EffectsTop_5, 1,
            DrawingSize, DrawingSize, Density);
    }

    /// <summary>用相同的飞行坐标画脚下影子、实体、开裂和真正触点上的碎屑。</summary>
    /// <param name="at">本帧在施放内的实际时点。</param>
    internal void Draw(Vector3 origin, Vector3 launch, Vector2 heading, float size, float at, float splitAt,
        Flight leaf, Flight left, Flight right, bool split)
    {
        forward = heading;
        Vector2 middle = (Vector2)origin + forward * (SplitFrostCast.Range * .5f);
        canvasCentre = new Vector2(Mathf.Round(middle.x * Density), Mathf.Round(middle.y * Density)) / Density;
        ground.Place(canvasCentre, false);
        air.Place(canvasCentre, false);
        ground.Clear();
        air.Clear();
        if (leaf == null)
        {
            float gather = PixelMotion.EaseOut(Mathf.InverseLerp(0f, ReleaseAt, at));
            DrawCrownBed(launch, forward, gather);
            DrawRivenCrown(launch, forward, LeafHalf * size * gather, LeafRadius * size * gather,
                0, at, gather);
            DrawLeaf(launch, forward, LeafHalf * size * Mathf.Lerp(.37f, 1f, gather),
                LeafRadius * size * Mathf.Lerp(.32f, 1f, gather), 0f);
        }
        else
        {
            DrawFlight(leaf, at, splitAt);
            if (left != null) DrawFlight(left, at, splitAt);
            if (right != null) DrawFlight(right, at, splitAt);
            if (split) DrawCrackChips(leaf.At(splitAt), at - splitAt);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>飞行时画实片，撞停后换成碎片，空处只留下短暂的薄尾。</summary>
    /// <param name="path">实际飞行的这一片。</param>
    /// <param name="at">本帧时点。</param>
    private void DrawFlight(Flight path, float at, float splitAt)
    {
        DrawFrostWake(path, at);
        if (at < path.EndAt)
        {
            Vector3 centre = path.At(at);
            DrawShadow(centre, path.Direction, path.Half, path.Radius, 1f);
            DrawRivenCrown(centre, path.Direction, path.Half, path.Radius, path.Side, at, 1f);
            if (path.Side == 0)
                DrawLeaf(centre, path.Direction, path.Half, path.Radius,
                    Mathf.InverseLerp(splitAt - .09f, splitAt, at));
            else
                DrawShard(centre, path, at - splitAt, 1f);
            return;
        }

        if (path.Stop.Path == null) return;
        float age = at - path.EndAt;
        if (path.Stop.Kind == EffectEventKind.Recovering)
        {
            float opacity = 1f - Mathf.InverseLerp(0f, .12f, age);
            if (opacity <= 0f) return;
            Vector3 centre = path.At(path.EndAt);
            if (path.Side != 0) DrawShard(centre, path, path.EndAt - splitAt, opacity);
            return;
        }
        if (age < ShatterLife) DrawImpact(path.Stop, age);
        DrawCrownBreak(path.Stop, age);
    }

    /// <summary>主叶有斜切宽肩、收尖和一整块深色厚面，临裂时一条折缝从尾部推向叶尖。</summary>
    /// <param name="centre">主叶真实中心及离地高度。</param>
    /// <param name="direction">叶尖的实际方向。</param>
    /// <param name="half">叶片半长。</param>
    /// <param name="radius">叶片半宽。</param>
    /// <param name="crack">主裂缝推进程度。</param>
    private void DrawLeaf(Vector3 centre, Vector2 direction, float half, float radius, float crack)
    {
        Vector2 pixel = AirPixel(centre), axis = Screen(direction) * (half * Density);
        Vector2 side = new(axis.y, -axis.x);
        if (side.y > 0f) side = -side;
        side = side.normalized * (radius * Density);
        Vector2 tip = At(.99f, .02f), brow = At(.36f, .72f), shoulder = At(-.15f, .98f),
            heel = At(-.75f, .48f), tail = At(-.99f, -.04f), lip = At(-.60f, -.84f),
            lower = At(.14f, -.96f), keel = At(-.36f, -.12f), nose = At(.67f, .06f);
        air.Poly(Rim, 1f, tip, brow, shoulder, heel, tail, lip, lower);
        air.Poly(DeepIce, 1f, At(.86f, .01f), At(.14f, -.79f), At(-.55f, -.70f), At(-.84f, -.07f), keel);
        air.Poly(BlueIce, 1f, At(.85f, .03f), At(.33f, .60f), At(-.15f, .84f), At(-.70f, .36f),
            At(-.84f, -.07f), keel, nose);
        air.Poly(ClearIce, 1f, At(.32f, .57f), At(-.15f, .82f), At(-.48f, .42f), keel, nose);
        air.Poly(BrightIce, 1f, At(.41f, .44f), At(-.12f, .72f), At(-.25f, .43f), At(.12f, .31f), nose);
        air.Poly(BlueIce, 1f, At(-.51f, -.63f), At(.10f, -.72f), At(.39f, -.37f), At(-.20f, -.46f));
        if (crack <= 0f) return;

        Vector2 root = At(-.81f, .03f), hinge = At(-.26f, .17f), bend = At(.09f, -.19f), last = At(.83f, .09f);
        float firstCut = Mathf.Clamp01(crack * 3f);
        air.Bar(root, Vector2.Lerp(root, hinge, firstCut), .72f, Rim);
        if (crack > .33f) air.Bar(hinge, Vector2.Lerp(hinge, bend, crack * 3f - 1f), .72f, Rim);
        if (crack > .66f)
        {
            Vector2 edge = Vector2.Lerp(bend, last, crack * 3f - 2f);
            air.Bar(bend, edge, .72f, Rim);
            air.Bar(bend + side * .16f, edge + side * .16f, .54f, Glint);
        }

        Vector2 At(float along, float across) => pixel + axis * along + side * across;
    }

    /// <summary>画两片相反的断边。刚裂开时内缘最亮，随后折回露出冰蓝厚面。</summary>
    /// <param name="centre">当前的裂片位置及高度。</param>
    /// <param name="path">该片的实际朝向、大小和所在侧。</param>
    /// <param name="age">从裂开起经过的世界秒数。</param>
    /// <param name="opacity">抵达射程边缘后会淡去。</param>
    private void DrawShard(Vector3 centre, Flight path, float age, float opacity)
    {
        Vector2 pixel = AirPixel(centre), axis = Screen(path.Direction) * (path.Half * Density);
        Vector2 side = new Vector2(-path.Direction.y, -path.Direction.x) * (path.Side * path.Radius * Density);
        float roll = PixelMotion.EaseOut(Mathf.InverseLerp(0f, .14f, age));
        Vector2 tip = At(.98f, .05f), brow = At(.22f, .86f), shoulder = At(-.48f, .98f),
            heel = At(-.98f, .02f), tooth = At(-.47f, -.90f), notch = At(-.10f, -.58f), edge = At(.21f, -.76f);
        Vector2 ridge = At(-.33f, Mathf.Lerp(-.22f, .26f, roll)), nose = At(.76f, .09f);
        air.Poly(Rim, opacity, tip, brow, shoulder, heel, tooth, notch, edge);
        air.Poly(DeepIce, opacity, nose, At(.18f, -.59f), At(-.10f, -.39f), At(-.49f, -.69f), At(-.83f, .02f), ridge);
        air.Poly(BlueIce, opacity, nose, At(.20f, .68f), At(-.45f, .78f), At(-.82f, .02f), ridge);
        air.Poly(ClearIce, opacity, nose, At(.15f, .63f), At(-.41f, .61f), ridge);
        air.Poly(BrightIce, opacity, nose, At(.08f, .39f), At(-.20f, .37f), At(-.33f, .19f));
        air.Bar(At(-.45f, -.65f), ridge, .65f, roll < .45f ? Glint : ClearIce, opacity);

        Vector2 At(float along, float across) => pixel + axis * along + side * across;
    }

    /// <summary>裂缝剥下几小点硬屑，主体由实际分行的两片冰承担。</summary>
    /// <param name="centre">发生分裂的位置。</param>
    /// <param name="age">从开裂起经过的世界秒数。</param>
    private void DrawCrackChips(Vector3 centre, float age)
    {
        if (age >= .15f) return;
        Vector2 axis = Screen(forward), side = new(-axis.y, axis.x);
        Vector2 point = AirPixel(centre) - axis * (3f + 24f * age);
        float opacity = 1f - age / .15f;
        for (int index = -1; index <= 1; index++)
        {
            Vector2 crumb = point + axis * (index * 2f) + side * (index * (1.5f + age * 31f));
            air.Box(crumb.x, crumb.y, index == 0 && age < .06f ? 2f : 1f, 1f, BrightIce, opacity);
        }
    }

    /// <summary>实际触点先压亮，几块有厚度的碎冰随后弹开、跌落并回暗。</summary>
    /// <param name="meeting">已确认的迎击位置和来向。</param>
    /// <param name="age">撞碎后经过的世界秒数。</param>
    private void DrawImpact(Meeting meeting, float age)
    {
        Vector2 direction = meeting.Path.Direction, side = new(-direction.y, direction.x);
        bool wall = meeting.Kind == EffectEventKind.Clash;
        float weight = meeting.Path.Side == 0 ? 1.17f : .85f;
        Vector2 touch = AirPixel(meeting.Point);
        Vector2 axis = Screen(direction), cross = Screen(side);
        if (age < .055f)
        {
            float flash = 1f - age / .055f;
            air.Poly(BrightIce, flash, touch, touch - axis * 4f + cross * 3f, touch - axis * 7f,
                touch - axis * 4f - cross * 3f);
            air.Bar(touch, touch - axis * 4f, .80f, Glint, flash);
        }

        int seed = unchecked(id * 31 + meeting.Path.Side * 53);
        for (int index = -2; index <= 2; index++)
        {
            float drift = age - Mathf.Abs(index) * .014f;
            float noise = PixelMotion.Noise(seed, index + 2);
            float life = Mathf.Lerp(.18f, .26f, noise);
            if (drift < 0f || drift >= life) continue;
            float flight = PixelMotion.EaseOut(drift / ShatterLife);
            float rebound = (wall ? -.66f : -.40f) - noise * .37f;
            Vector3 chip = meeting.Point + (Vector3)((direction * rebound + side * (index * .33f)) * flight);
            chip.z = Mathf.Max(0f, chip.z + drift * (.53f + noise) - drift * drift * 12f);
            Vector2 pixel = AirPixel(chip);
            float opacity = 1f - Mathf.InverseLerp(life * .35f, life, drift);
            float size = Mathf.Lerp((index % 2 == 0 ? 4.4f : 3.2f) * weight, .8f, drift / life);
            if (size <= 1.35f) air.Box(pixel.x, pixel.y, 1f, 1f, ClearIce, opacity);
            else
            {
                Vector2 slant = axis * Mathf.Lerp(.85f, -.35f, flight) + cross * (index * .20f);
                Vector2 tip = pixel + slant * size;
                air.Poly(DeepIce, opacity, pixel - cross * (size * .44f), tip, pixel + cross * (size * .54f),
                    pixel - axis * (size * .4f));
                air.Poly(drift < .075f ? BrightIce : ClearIce, opacity,
                    pixel - cross * (size * .28f), tip, pixel + cross * (size * .25f));
            }
        }
    }

    /// <summary>在冰片正下方留一小截影子，离地高度只抬起冰片本身。</summary>
    /// <param name="centre">空中冰片的位置。</param>
    /// <param name="heading">冰片来向。</param>
    /// <param name="half">冰片半长。</param>
    /// <param name="radius">冰片半宽。</param>
    /// <param name="opacity">当前阴影浓度。</param>
    private void DrawShadow(Vector3 centre, Vector2 heading, float half, float radius, float opacity)
    {
        Vector2 pixel = GroundPixel(centre), stretch = Screen(heading) * (half * Density * .47f);
        ground.Bar(pixel - stretch, pixel + stretch, radius * Density * .44f,
            Shadow, opacity * .43f / (1f + centre.z * .45f));
    }

    /// <summary>世界方向转为像素画布方向，画布纵坐标向下。</summary>
    /// <param name="direction">世界里的前方或横向。</param>
    private static Vector2 Screen(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>地面位置投到画布。</summary>
    /// <param name="point">地图坐标。</param>
    private Vector2 GroundPixel(Vector2 point) => Vector2.one * (DrawingSize * .5f) + Screen(point - canvasCentre) * Density;

    /// <summary>按原版屏幕向上叠加离地高度。</summary>
    /// <param name="point">带离地高度的实际位置。</param>
    private Vector2 AirPixel(Vector3 point) => GroundPixel((Vector2)point + Vector2.up * point.z);

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
