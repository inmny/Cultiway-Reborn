using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IronHammerCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原版整身动作、转动的槌面和贴地短闪表现同一次落击。</summary>
internal sealed partial class IronHammerDrawing : IDisposable
{
    /// <summary>一格十二像素，画布留足举槌和散屑的空间。</summary>
    private const int Density = 12, CanvasSize = 96, OvalSides = 16;
    /// <summary>巨相画布留出槌背升起的高度，普通画布维持原来的尺寸。</summary>
    private int DrawingSize => Grand ? 576 : CanvasSize;

    /// <summary>短柄长度、槌头半高和槌头散开的时长。</summary>
    private const float ShaftLength = 1.29f, FadeAfter = .155f;

    /// <summary>钢铁暗缘、各级实色和只在接触一拍出现的亮色。</summary>
    private const string Ink = "#202933", Shade = "#374552", Steel = "#637381",
        Silver = "#9dabb4", Edge = "#c6d1d6", Flash = "#fff2d7";

    /// <summary>槌脚八角收边后的形状，底面落地时嵌在真实椭圆内。</summary>
    private static readonly Vector2[] Outline =
        [new(.93f, -.35f), new(.93f, .35f), new(.58f, .81f), new(-.58f, .81f),
         new(-.93f, .35f), new(-.93f, -.35f), new(-.58f, -.81f), new(.58f, -.81f)];

    /// <summary>从槌脚到槌背的四道棱，各自保留高度、宽度和冷暗切面。</summary>
    private static readonly (float Height, float Width)[] Rings =
        [(-1f, 1f), (-.66f, 1.08f), (.53f, .97f), (1f, .79f)];

    /// <summary>画面按地面、人物后方和人物前方依次叠放。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>相机朝向、环境主光与用作举槌尺度的原版身体高度。</summary>
    private static readonly Vector3 View = new(0f, -1f, 1f);
    private static readonly Vector3 Light = new Vector3(-.45f, -.27f, .85f).normalized;
    private readonly float bodyHeight;
    private readonly SpellAppearance appearance;
    private readonly int seed;
    private Vector3 foot, stopPoint, blockedHead;
    private Vector2 impact, forward, side;
    private float halfDepth, halfWidth, headHeight, blockedPoseAt = -1f;
    private bool Grand => appearance.Target > 1f;
    internal float ReleaseTime => Grand ? GrandReleaseAt : ReleaseAt;
    internal float LandTime => Grand ? GrandLandAt : LandAt;
    internal float TailTime => Grand ? GrandFinishAfter : FinishAfter;

    /// <summary>将投影与槌本身分别建立在脚下的原版图层上。</summary>
    internal IronHammerDrawing(Transform root, float bodyHeight, int seed, SpellAppearance appearance)
    {
        this.bodyHeight = Clamp(bodyHeight, .75f, 1.60f);
        this.seed = seed;
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "铁槌 · 地面", RenderSortingLayerNames.Objects_4, -108,
            DrawingSize, DrawingSize, Density);
        back = new PixelWorldCanvas(root, "铁槌 · 身后", RenderSortingLayerNames.Objects_4, -62,
            DrawingSize, DrawingSize, Density);
        front = new PixelWorldCanvas(root, "铁槌 · 身前", RenderSortingLayerNames.EffectsTop_5, 1,
            DrawingSize, DrawingSize, Density);
    }

    internal void Place(Vector3 foot, Vector2 impact, Vector2 forward, float halfDepth, float halfWidth, float height)
    {
        this.foot = foot;
        this.impact = impact;
        this.forward = forward;
        side = new Vector2(-forward.y, forward.x);
        this.halfDepth = halfDepth;
        this.halfWidth = halfWidth;
        headHeight = height;
        if (blockedPoseAt < 0f) stopPoint = impact;
        ground.Place(foot, false);
        back.Place(foot, false);
        front.Place(foot, false);
    }

    internal void Stop(float pose, Vector3 head, Vector3 contact)
    {
        blockedPoseAt = pose;
        blockedHead = head;
        stopPoint = contact;
    }

    /// <summary>用原版整张贴图表现后仰举槌、送肩压下和回正。</summary>
    internal bool PaintCaster(SpriteRenderer renderer, float age, float after, bool right)
    {
        if (renderer.sprite == null) return false;
        float fall = DropProgress(blockedPoseAt >= 0f ? blockedPoseAt : age);
        float settle = 1f - SmoothStep(0f, 1f, InverseLerp(0f, RecoverAfter, after));
        float load = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseTime, age)) * (1f - fall) * settle;
        float weight = fall * settle;
        float scale = Max(.03f, Abs(renderer.transform.lossyScale.y));
        Vector3 shift = (Vector3)forward * (.21f * weight - .15f * load) +
            Vector3.forward * (.09f * load - .13f * weight);
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .63f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>前段举槌用整块材料翻转，下砸时加速，触地后把槌脚固定在击中区中心。</summary>
    /// <param name="age">施放以来经过的世界秒数。</param>
    /// <param name="after">实际触地后经过的秒数，负值表示仍在空中。</param>
    internal (Vector3 Grip, Vector3 Head, Vector3 Axis, Vector3 Up, float Size) HammerAt(float age, float after)
    {
        if (Grand) return GrandHammerAt(age, after);
        if (after >= 0f)
        {
            float shrink = SmoothStep(0f, 1f, InverseLerp(.048f, FadeAfter, after));
            float size = Lerp(1f, .55f, shrink);
            if (blockedPoseAt >= 0f)
            {
                var stoppedPose = HammerAt(blockedPoseAt, -1f);
                return (blockedHead - stoppedPose.Axis * (ShaftLength * size), blockedHead,
                    stoppedPose.Axis, stoppedPose.Up, size);
            }
            Vector3 head = (Vector3)impact + Vector3.forward * (headHeight * size);
            return (head - (Vector3)forward * (ShaftLength * size), head, forward, Vector3.forward, size);
        }

        float raise = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseAt, age));
        float fall = DropProgress(age);
        float tilt = Lerp(Lerp(47f, 105f, raise), 0f, fall) * Deg2Rad;
        Vector3 axis = (Vector3)forward * Cos(tilt) + Vector3.forward * Sin(tilt);
        Vector3 up = Vector3.Cross(axis, side);
        Vector3 grip = (Vector3)((Vector2)foot + forward * Lerp(.31f - .13f * raise, Reach - ShaftLength, fall));
        grip.z = Lerp(foot.z + bodyHeight * (.49f + .18f * raise), headHeight, fall);
        float growth = Lerp(.55f, 1f, SmoothStep(0f, 1f, InverseLerp(.016f, .132f, age)));
        return (grip, grip + axis * (ShaftLength * growth), axis, up, growth);
    }

    /// <summary>共用的下落进度，最后一小段行得最快。</summary>
    /// <param name="age">施放以来经过的世界秒数。</param>
    private float DropProgress(float age)
    {
        float drop = InverseLerp(ReleaseTime, LandTime, age);
        return drop * Lerp(.22f, 1f, drop);
    }

    /// <summary>先画地面的落点和投影，再画离地的槌面与已经抛开的碎屑。</summary>
    /// <param name="age">施放以来经过的世界秒数。</param>
    /// <param name="after">实际触地后经过的秒数。</param>
    internal void Draw(float age, float after)
    {
        ground.Clear();
        back.Clear();
        front.Clear();

        if (Grand)
        {
            DrawGrand(age, after);
            ground.Publish();
            back.Publish();
            front.Publish();
            return;
        }

        if (after < 0f)
        {
            float warning = InverseLerp(0f, .10f, age);
            DrawOval(impact, halfDepth, halfWidth, Ink, .29f * warning);
            DrawOval(impact, halfDepth * .79f, halfWidth * .86f, Silver, .18f * warning);
        }
        else if (blockedPoseAt < 0f)
        {
            float contact = 1f - InverseLerp(.025f, .13f, after);
            DrawOval(impact, halfDepth, halfWidth, Ink, .61f * contact);
            DrawOval(impact + forward * (halfDepth * (.12f / HalfDepth)), halfDepth * .58f, halfWidth * .88f, Flash,
                .87f * (1f - InverseLerp(.014f, .053f, after)));
        }

        if (age >= .016f && after < FadeAfter)
        {
            var (grip, head, axis, up, size) = HammerAt(age, after);
            float alpha = InverseLerp(.016f, .065f, age) * (1f - InverseLerp(.075f, FadeAfter, after));
            if (after < 0f || blockedPoseAt >= 0f)
            {
                float lifted = InverseLerp(headHeight, 2.2f, head.z);
                DrawOval(head, halfDepth * size * Lerp(.94f, .67f, lifted), halfWidth * size,
                    Ink, alpha * Lerp(.46f, .19f, lifted));
            }
            DrawShaft(grip - axis * (.13f * size), head - axis * (.34f * size), size, alpha);
            DrawHead(head, axis, up, size, alpha, blockedPoseAt < 0f && after is >= 0f and < .046f);
        }
        if (blockedPoseAt >= 0f && after is >= 0f and < .046f)
        {
            PixelWorldCanvas layer = InFront(stopPoint) ? front : back;
            layer.Disc(Project(stopPoint), 2.4f, 1.5f, Flash, 1f - after / .046f);
        }
        if (after >= 0f)
            for (int index = 0; index < 7; index++) DrawChip(after, index);

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>按实际落击朝向画贴在地面上的椭圆，无需抬高画布。</summary>
    private void DrawOval(Vector2 point, float depth, float width, string color, float opacity)
    {
        var pixels = new Vector2[OvalSides];
        for (int index = 0; index < pixels.Length; index++)
        {
            float angle = index * (2f * PI / OvalSides);
            pixels[index] = Project(point + forward * (depth * Cos(angle)) + side * (width * Sin(angle)));
        }
        ground.Poly(color, opacity, pixels);
    }

    /// <summary>柄身跨过脚下深度线时分开绘制，身后的部分沿用人物遮挡。</summary>
    private void DrawShaft(Vector3 from, Vector3 to, float size, float alpha)
    {
        float plane = foot.y + .08f;
        bool near = from.y <= plane;
        if (near == (to.y <= plane))
        {
            DrawGrip(near ? front : back, from, to, size, alpha);
            return;
        }
        Vector3 split = Vector3.Lerp(from, to, (plane - from.y) / (to.y - from.y));
        DrawGrip(near ? front : back, from, split, size, alpha);
        DrawGrip(near ? back : front, split, to, size, alpha);
    }

    /// <summary>以深色托住细柄，在同一边补一条金属反光。</summary>
    private void DrawGrip(PixelWorldCanvas layer, Vector3 from, Vector3 to, float size, float alpha)
    {
        Vector2 start = Project(from), end = Project(to);
        Vector2 offset = new Vector2(end.y - start.y, start.x - end.x).normalized * (.46f * size);
        layer.Bar(start, end, 1.45f * size, Ink, alpha);
        layer.Bar(start + offset, end + offset, .56f * size, Silver, alpha);
    }

    /// <summary>从实际翻转后的槌角填出可见分面。落拍只压亮靠地的一道棱。</summary>
    private void DrawHead(Vector3 head, Vector3 axis, Vector3 up, float size, float alpha, bool strike)
    {
        PixelWorldCanvas layer = InFront(head) ? front : back;
        Vector3 Vertex(int ring, int index)
        {
            var (height, width) = Rings[ring];
            Vector2 point = Outline[index] * (size * width);
            return head + axis * (point.x * halfDepth) + (Vector3)side * (point.y * halfWidth) +
                up * (height * headHeight * size);
        }

        for (int ring = 0; ring < Rings.Length - 1; ring++)
        for (int index = 0; index < Outline.Length; index++)
        {
            int next = (index + 1) % Outline.Length;
            Vector3 lower = Vertex(ring, index), lowerNext = Vertex(ring, next);
            Vector3 upper = Vertex(ring + 1, index), upperNext = Vertex(ring + 1, next);
            Vector3 normal = Vector3.Cross(lowerNext - lower, upper - lower);
            if (Vector3.Dot(normal, View) <= 0f) continue;
            string color = strike && ring == 0 ? Flash : IronFace(normal, ring);
            layer.Poly(color, alpha, Project(lower), Project(lowerNext), Project(upperNext), Project(upper));
        }

        bool top = Vector3.Dot(up, View) >= 0f;
        int cap = top ? Rings.Length - 1 : 0;
        var pixels = new Vector2[Outline.Length];
        for (int index = 0; index < pixels.Length; index++) pixels[index] = Project(Vertex(cap, index));
        layer.Poly(IronFace(top ? up : -up, 1), alpha, pixels);
    }

    /// <summary>实际朝光的面选实色，厚实的槌脚保留一圈冷暗钢边。</summary>
    private static string IronFace(Vector3 normal, int ring)
    {
        float light = Vector3.Dot(normal.normalized, Light);
        if (ring == 0) return light > .45f ? Steel : Ink;
        if (light > .64f) return ring == 2 ? Edge : Silver;
        return light > .14f ? Steel : Shade;
    }

    /// <summary>少量钢屑从槌脚两侧飞开，先抬离地影，再向外落回。</summary>
    private void DrawChip(float after, int index)
    {
        int key = index * 5;
        float age = after - Lerp(0f, .032f, PixelMotion.Noise(seed, key));
        float life = Lerp(.13f, .24f, PixelMotion.Noise(seed, key + 1));
        if (age < 0f || age >= life) return;
        float progress = age / life;
        float across = index % 2 == 0 ? 1f : -1f;
        float launch = Lerp(-.50f, .85f, PixelMotion.Noise(seed, key + 2));
        Vector2 direction = (side * across + forward * launch).normalized;
        float distance = Lerp(.35f, .77f, PixelMotion.Noise(seed, key + 3)) * PixelMotion.EaseOut(progress);
        float spread = halfWidth * ((blockedPoseAt >= 0f ? .11f : .41f) / HalfWidth);
        Vector2 floor = (Vector2)stopPoint + side * (spread * across) + direction * distance;
        float lift = Max(0f, stopPoint.z) * (1f - progress * progress) +
            Lerp(.13f, .32f, PixelMotion.Noise(seed, key + 4)) * (4f * progress * (1f - progress));
        Vector2 pixel = Project((Vector3)floor + Vector3.forward * lift);
        float opacity = 1f - InverseLerp(.53f, 1f, progress);
        PixelWorldCanvas layer = InFront(floor) ? front : back;
        Vector2 tip = new Vector2(direction.x, -direction.y) * Lerp(2.4f, .64f, progress);
        Vector2 cross = new Vector2(-tip.y, tip.x) * .32f;
        layer.Poly(Ink, opacity, pixel - tip * .55f, pixel + cross, pixel + tip, pixel - cross);
        layer.Bar(pixel, pixel + tip * .70f, .50f, progress < .23f ? Flash : Silver, opacity);
    }

    /// <summary>沿真实地图深度判断该块铁在人物的哪一侧。</summary>
    private bool InFront(Vector2 point) => point.y <= foot.y + .08f;

    /// <summary>离地高度只抬高屏幕坐标，地面坐标仍用于遮挡和结算。</summary>
    private Vector2 Project(Vector3 point) => new(DrawingSize * .5f + (point.x - foot.x) * Density,
        DrawingSize * .5f - (point.y + point.z - foot.y) * Density);

    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
