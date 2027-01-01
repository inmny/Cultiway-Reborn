using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameElbowCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画有亮芯和红橙两面的短火舌，经过真实折点时留下渐断的来火。</summary>
internal sealed class FlameElbowDrawing : IDisposable
{
    /// <summary>与原版人物相近的像素大小，以及末端火星的寿命。</summary>
    private const int Size = 96, WallSize = 24;
    private const float Density = 12f, ContactLife = .15f, ElbowLife = .19f;

    /// <summary>地图影、人物背后的火和人物前面的火分别绘制。</summary>
    private readonly PixelWorldCanvas ground, behind, front;

    /// <summary>撞墙时才添一小层火花，贴在原版墙的可见表面。</summary>
    private readonly Transform root;
    private PixelWorldCanvas wallFace;

    /// <summary>像素画布的地图原点及火星的稳定种子。</summary>
    private Vector2 origin;
    private readonly int seed;
    /// <summary>巨相的增长曲线和足以容纳火冠高度的画布宽度。</summary>
    private readonly SpellAppearance appearance;
    private readonly int canvasSize;

    /// <summary>把三张透明画布放到真实脚下。</summary>
    /// <param name="root">本次施放使用的原版画层根。</param>
    /// <param name="foot">施术者的实际脚位。</param>
    /// <param name="seed">本次火屑所用的种子。</param>
    /// <param name="appearance">火冠的大小和生长时间。</param>
    /// <param name="scale">本次真实作用的尺寸。</param>
    internal FlameElbowDrawing(Transform root, Vector2 foot, int seed, SpellAppearance appearance, float scale)
    {
        this.root = root;
        this.seed = seed;
        this.appearance = appearance;
        // 最大折线距离约十二格，最高火冠约十格。铺足画布，像素密度沿用普通折焰。
        canvasSize = appearance.Target > 1f ? 576 : scale > 1f ? 288 : Size;
        ground = new PixelWorldCanvas(root, "折焰 · 影", RenderSortingLayerNames.Objects_4, -100, canvasSize, canvasSize, Density);
        behind = new PixelWorldCanvas(root, "折焰 · 背层", RenderSortingLayerNames.Objects_4, -90, canvasSize, canvasSize, Density);
        front = new PixelWorldCanvas(root, "折焰 · 前层", RenderSortingLayerNames.EffectsTop_5, 1, canvasSize, canvasSize, Density);
        Place(foot);
    }

    internal void Place(Vector2 foot)
    {
        origin = foot;
        ground.Place(origin, false);
        behind.Place(origin, false);
        front.Place(origin, false);
    }

    /// <summary>先投真实位置的影和余势，再画当前唯一的亮火及触面反应。</summary>
    /// <param name="mouth">实际出手的小火聚点。</param>
    /// <param name="elbow">真正抵达的折点。</param>
    /// <param name="inbound">去折点的方向。</param>
    /// <param name="direction">当前火舌真正前往的方向。</param>
    /// <param name="flame">扫掠确认过的火舌位置和大小。</param>
    /// <param name="turned">是否已经真正抵达折点。</param>
    /// <param name="stop">最后实际碰触的位置和受力方向。</param>
    /// <param name="stopAt">真正停下的时点，仍在走时为正无穷。</param>
    /// <param name="age">本次施放已经过的世界秒数。</param>
    internal void Draw(Vector3 mouth, Vector3 elbow, Vector2 inbound, Vector2 direction, in AbilityCapsule flame,
        bool turned, in Contact stop, float stopAt, float age)
    {
        ground.Clear();
        behind.Clear();
        front.Clear();
        wallFace?.Clear();
        if (age < ReleaseAt)
        {
            DrawGather(mouth, inbound, age);
            if (appearance.Target > 1f) DrawGrandGather(mouth, inbound, age);
        }
        else
        {
            if (turned) DrawElbowWake(elbow, inbound, age - TurnAt);
            Vector2 face = Vector2.zero;
            if (stop.Kind is End.Enemy or End.Wall or End.Barrier or End.Boundary)
            {
                face = ScreenAxis(stop.Normal);
                face = face.sqrMagnitude > .01f ? face.normalized : ScreenAxis(direction);
            }
            bool grand = appearance.Target > 1f;
            float cool = Mathf.Clamp01((age - stopAt) / (grand ? GrandFall : ContactLife));
            float travelAge = Mathf.Min(age, stopAt);
            if (cool < 1f)
            {
                float press = turned
                    ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnAt, LeaveAt + .075f, travelAge))
                    : Mathf.SmoothStep(0f, .6f, Mathf.InverseLerp(TurnAt - .055f, TurnAt, travelAge));
                if (grand)
                {
                    DrawGrandFlame(mouth, elbow, inbound, direction, flame, turned, travelAge, cool, face, stop.Point);
                    if (stop.Kind != End.Open) DrawGrandLanding(stop, direction, face, cool);
                }
                else DrawFlame(flame, direction, press, travelAge, cool, face, stop.Point);
            }
            if (face != Vector2.zero) DrawContact(stop, face, age - stopAt);
        }
        if(age>=ReleaseAt && age-stopAt<.36f)
        {
            var start=Project(flame.A,flame.A.z);
            var axis=ScreenAxis(direction);
            float heat=1-Mathf.InverseLerp(.03f,.36f,age-stopAt);
            for(int j=-2;j<=2;j++)
            {
                var toe=start+Vector2.Perpendicular(axis)*j*2.1f-axis*3f;
                var tip=toe-axis*(6+1.62f*j)-Vector2.up*(8+4*Mathf.Sin(age*23+j));
                Brushwork.Tendril(front,toe,tip,2.8f,3,age*12+j,Pigment.Flame,heat);
            }
        }
        ground.Publish();
        behind.Publish();
        front.Publish();
        wallFace?.Publish();
    }

    /// <summary>火根贴脚聚起，低矮的火脊沿出手方向折出一道亮边。</summary>
    /// <param name="mouth">实际出焰点。</param>
    /// <param name="axis">起手方向。</param>
    /// <param name="age">本次施放时间。</param>
    private void DrawGrandGather(Vector3 mouth, Vector2 axis, float age)
    {
        float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, ReleaseAt, age));
        Vector2 at = Project(mouth, 0f), forward = ScreenAxis(axis), near = NearSide(forward);
        Vector2 heel = at - forward * (5f + 7f * gather);
        ground.Bar(heel, at, 8f * gather, "#65291e", .80f * gather);
        var layer = Layer(mouth);
        layer.Poly("#9a2b1b", gather, heel + near * 7f, heel - near * 5f - Vector2.up * (15f * gather),
            at - Vector2.up * (9f * gather), at + near * 5f);
        layer.Poly("#ffad44", gather, heel + near * 4f, heel - Vector2.up * (9f * gather),
            at - Vector2.up * (5f * gather), at + near * 3f);
    }

    /// <summary>沿已经扫过的两段接成一面折焰墙，再从实际停处向来路放倒。</summary>
    /// <param name="mouth">真实出焰点。</param>
    /// <param name="elbow">实际折点。</param>
    /// <param name="inbound">第一段来向。</param>
    /// <param name="direction">当前来向。</param>
    /// <param name="flame">实际扫掠得到的火舌。</param>
    /// <param name="turned">是否已经越过折点。</param>
    /// <param name="travelAge">作用停住前的世界秒数。</param>
    /// <param name="cool">停下后的消散程度。</param>
    /// <param name="face">接触面的屏幕朝向，无接触时为零。</param>
    /// <param name="contact">实际接触位置。</param>
    private void DrawGrandFlame(Vector3 mouth, Vector3 elbow, Vector2 inbound, Vector2 direction,
        in AbilityCapsule flame, bool turned, float travelAge, float cool, Vector2 face, Vector3 contact)
    {
        float size = Mathf.Clamp(appearance.At(travelAge, appearance.Seconds), 1f, 9f);
        float width = flame.Radius * Density;
        Vector2 from = Project(mouth, 0f), joint = Project(elbow, 0f), head = Project(flame.A, 0f);
        Vector2 incoming = ScreenAxis(inbound), outgoing = ScreenAxis(direction);
        Vector2 firstSide = new(-incoming.y, incoming.x), nextSide = new(-outgoing.y, outgoing.x);
        float firstLength = Vector2.Distance(from, turned ? joint : head);
        float secondLength = turned ? Vector2.Distance(joint, head) : 0f;
        float totalLength = firstLength + secondLength;
        Vector2 surface = Project(contact, 0f);
        if (totalLength < .01f) return;

        // 转角共用同一组横截面，地面暗底和高处火面便能一起折过去。
        Vector2 cornerSide = (firstSide + nextSide) * .78f;
        DrawSection(from, turned ? joint : head, firstSide, firstSide, turned ? cornerSide : firstSide, 0f, firstLength);
        if (secondLength > .01f)
            DrawSection(joint, head, nextSide, cornerSide, nextSide, firstLength, secondLength);

        void DrawSection(Vector2 start, Vector2 finish, Vector2 side, Vector2 nearStart, Vector2 nearFinish,
            float startAt, float length)
        {
            if (length < .01f) return;
            int slices = Mathf.Clamp(Mathf.CeilToInt(length / 4f), 3, 20);
            var previous = Sample(start, nearStart, startAt);
            for (int index = 1; index <= slices; index++)
            {
                float fraction = (float)index / slices;
                float offset = length * fraction;
                Vector2 centre = Vector2.Lerp(start, finish, fraction);
                float bend = Mathf.Min(length * .5f, width * 1.5f);
                Vector2 cross = side + (nearStart - side) * (1f - Mathf.Clamp01(offset / bend)) +
                    (nearFinish - side) * (1f - Mathf.Clamp01((length - offset) / bend));
                var next = Sample(centre, cross, startAt + offset);
                float hull = (previous.Heat + next.Heat) * .5f;
                if (hull > .01f)
                {
                    ground.Poly("#4e241d", hull, previous.Far, next.Far, next.Near, previous.Near);
                    ground.Poly("#cd5027", hull, previous.Far, next.Far, next.Root, previous.Root);
                    PixelWorldCanvas layer = centre.y < canvasSize * .5f ? behind : front;
                    layer.Poly("#692119", hull, previous.Far, previous.Crest, next.Crest, next.Far, next.Near, previous.Near);
                    layer.Poly("#9d2d20", hull, previous.Root,
                        Vector2.Lerp(previous.Crest, previous.Shoulder, .27f),
                        Vector2.Lerp(next.Crest, next.Shoulder, .27f), next.Root, next.Near, previous.Near);
                    layer.Poly("#df5526", hull, previous.Near, previous.Shoulder, next.Shoulder, next.Near);
                    layer.Poly("#ff983b", hull, previous.Root, previous.Bright, next.Bright, next.Root);
                    // 亮口断续，暗面和橙红火腹始终相连，远看仍有厚度。
                    if (index % 3 != 0)
                        layer.Poly("#ffcc67", hull * .80f, previous.Root,
                            Vector2.Lerp(previous.Root, previous.Bright, .58f), next.Bright, next.Root);
                }
                previous = next;
            }
        }

        // 从真正停处传回一拍塌落，亮芯先低伏，火根留到最后一层才退。
        (Vector2 Far, Vector2 Near, Vector2 Root, Vector2 Crest, Vector2 Shoulder, Vector2 Bright, float Heat)
            Sample(Vector2 centre, Vector2 side, float along)
        {
            float remaining = (totalLength - along) / totalLength;
            float fall = Mathf.Clamp01(Mathf.InverseLerp(.13f, 1f, cool) * 1.82f - remaining * .82f);
            float heightKeep = 1f - .94f * Mathf.SmoothStep(0f, 1f, fall);
            float heat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.20f, 1f, fall));
            float beat = Mathf.Sin(along * .32f + travelAge * 23f + (seed & 15) * .43f);
            float grain = Mathf.Sin(along * .67f - travelAge * 13f);
            float rise = size * (4.6f + 2.38f * beat + 1.4f * grain) * heightKeep;
            float belly = width * .76f + size * (1.95f + .52f * beat) * heightKeep;
            float tip = size * (1.32f + .90f * grain) * heightKeep;
            // 挡面只裁真正停处附近的地上投影，避免把折回的来路一起切掉。
            Vector2 Clip(Vector2 point)
            {
                if (remaining * totalLength > width * 1.7f) return point;
                return point - face * Mathf.Max(0f, Vector2.Dot(point - surface, face));
            }
            Vector2 far = Clip(centre - side * width), near = Clip(centre + side * width);
            Vector2 root = Clip(centre + side * (width * .38f));
            Vector2 crest = Clip(centre - side * tip) - Vector2.up * rise;
            Vector2 shoulder = Clip(centre + side * belly) - Vector2.up * (rise * .54f);
            Vector2 bright = Clip(centre + side * (belly * .68f)) - Vector2.up * (rise * .31f);
            return (far, near, root, crest, shoulder, bright, heat);
        }
    }

    /// <summary>火头到实际末端时压低并向两侧散开，留下贴地的末端亮纹。</summary>
    /// <param name="stop">实际的停处。</param>
    /// <param name="axis">抵达末端前的方向。</param>
    /// <param name="face">实际挡面的屏幕方向，无挡面时为零。</param>
    /// <param name="cool">落下与回暗的进度。</param>
    private void DrawGrandLanding(in Contact stop, Vector2 axis, Vector2 face, float cool)
    {
        Vector2 at = Project(stop.Point, 0f), forward = ScreenAxis(axis), near = NearSide(forward);
        float spread = Mathf.Lerp(9f, 24f, Mathf.SmoothStep(0f, 1f, cool));
        float heat = 1f - Mathf.SmoothStep(0f, 1f, cool);
        Vector2 Point(float back, float across)
        {
            Vector2 point = at - forward * back + near * across;
            return point - face * Mathf.Max(0f, Vector2.Dot(point - at, face));
        }

        ground.Poly("#8a2c20", heat, Point(0f, 0f), Point(6f, -spread), Point(21f, -spread * .5f),
            Point(23f, spread * .38f), Point(7f, spread));
        ground.Poly("#ffc363", heat, Point(0f, 0f), Point(8f, -spread * .62f), Point(16f, 0f), Point(7f, spread * .56f));
        for (int i = 0; i < 7; i++)
        {
            float grain = PixelMotion.Noise(seed, i + 200);
            Vector2 spark = Point(3f + grain * 19f * cool, (i - 3) * spread * .33f);
            ground.Box(spark.x, spark.y, 2f, 2f, "#f98235", heat);
        }
    }

    /// <summary>出焰口的亮芯向前挑开，露出压在后面的红火。</summary>
    /// <param name="mouth">实际出焰口。</param>
    /// <param name="axis">第一段方向。</param>
    /// <param name="age">起手后经过的秒数。</param>
    private void DrawGather(Vector3 mouth, Vector2 axis, float age)
    {
        float gather = Mathf.InverseLerp(.025f, ReleaseAt, age);
        float heat = Mathf.SmoothStep(0f, 1f, gather);
        var layer = Layer(mouth);
        Vector2 centre = Project(mouth, mouth.z);
        Vector2 forward = ScreenAxis(axis), near = NearSide(forward);
        Vector2 Point(float along, float across) => centre + forward * along + near * across;

        float reach = Mathf.Lerp(.6f, 2.25f, gather);
        layer.Poly("#b83426", heat,
            Point(-2.1f, .8f), Point(-1.05f, -.9f), Point(.18f, -1.65f), Point(reach, -.65f),
            Point(reach - .35f, .68f), Point(-.5f, 1.4f));
        layer.Poly("#ff9035", heat,
            Point(-1.4f, .3f), Point(-.35f, -1.05f), Point(reach - .25f, -.65f),
            Point(reach - .44f, .38f), Point(-.1f, .77f));
        layer.Poly("#fff2a6", heat,
            Point(-.43f, .25f), Point(.14f, -.72f), Point(reach - .51f, -.55f),
            Point(reach - .59f, .23f));
    }

    /// <summary>先投影，再沿实际方向画出红色后面、橙色前面及亮芯。折短时仍保留屏幕上的厚度。</summary>
    /// <param name="flame">当前受力火舌的真实首尾。</param>
    /// <param name="axis">实际来向。</param>
    /// <param name="press">火舌在折点前后收短的程度。</param>
    /// <param name="age">运动停住前实际经过的秒数。</param>
    /// <param name="cool">停下后火舌收缩的进度。</param>
    /// <param name="face">画面上指向实际接触面的方向，尚未碰触时为零。</param>
    /// <param name="contact">碰触时的真实位置。</param>
    private void DrawFlame(in AbilityCapsule flame, Vector2 axis, float press, float age, float cool,
        Vector2 face, Vector3 contact)
    {
        Vector3 centre = flame.A;
        Vector3 tail = flame.B;
        float heat = 1f - cool;
        Vector2 shade = Project(centre, 0f), shadeTail = Project(Vector3.Lerp(tail, centre, .72f * cool), 0f);
        ground.Disc(shade, 2.75f, 1.5f, "#35262c", .40f * heat);
        ground.Bar(shade, shadeTail, 1.1f, "#3b2c2c", .37f * heat);

        Vector2 forward = ScreenAxis(axis), near = NearSide(forward);
        float radius = flame.Radius * Density;
        float castStretch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseAt, ReleaseAt + .075f, age));
        float frontReach = radius * Mathf.Lerp(Mathf.Lerp(.84f, 1f, castStretch), .76f, press);
        float backReach = radius * Mathf.Lerp(Mathf.Lerp(1.5f, 1.06f, castStretch), 1f, press);
        Vector2 nose = Project(centre, centre.z) + forward * (frontReach - radius * .70f * cool);
        Vector2 heel = Vector2.Lerp(Project(tail, tail.z) - forward * backReach, nose, .65f * cool);
        Vector2 surface = Project(contact, centre.z);
        float breadth = Mathf.Lerp(1f, .47f, cool) * (1f + .06f * press);
        float crest = Mathf.Sin(age * 53f + seed * .73f) * .50f;
        float lip = Mathf.Sin(age * 41f + seed * .23f) * .36f;
        Vector2 Point(float along, float across)
        {
            Vector2 pixel = Vector2.Lerp(heel, nose, along) + near * (across * breadth);
            return pixel - face * Mathf.Max(0f, Vector2.Dot(pixel - surface, face));
        }

        var layer = Layer(centre);
        float body = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.27f, 1f, cool));
        float hot = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .68f, cool));
        layer.Poly("#a92e26", body,
            Point(0f, -1.65f + crest), Point(.23f, -1.05f), Point(.41f, -2.35f + crest),
            Point(.56f, -1.95f), Point(.76f, -2.42f - lip), Point(.93f, -1.60f), Point(1f, -.28f),
            Point(.94f, .89f), Point(.79f, 2.05f), Point(.57f, 2.34f + lip),
            Point(.35f, 1.37f), Point(.13f, 1.83f), Point(.23f, .47f));
        layer.Poly("#ed5029", body,
            Point(.09f, -1.25f + crest), Point(.31f, -.56f), Point(.45f, -1.93f + crest),
            Point(.60f, -1.53f), Point(.78f, -2.18f - lip), Point(.93f, -1.29f), Point(1f, -.22f),
            Point(.90f, .95f), Point(.73f, 1.72f), Point(.57f, 1.67f + lip),
            Point(.32f, .77f), Point(.18f, 1.05f), Point(.27f, .12f));
        layer.Poly("#ff9b38", hot,
            Point(.23f, -.59f), Point(.47f, -.91f + crest), Point(.58f, -1.39f + crest),
            Point(.80f, -1.90f - lip), Point(.96f, -.95f), Point(.98f, -.04f),
            Point(.82f, 1.36f), Point(.60f, 1.35f + lip), Point(.47f, .65f));
        layer.Poly("#fff0a2", hot,
            Point(.43f, -.22f), Point(.62f, -1.18f + crest), Point(.82f, -1.29f - lip),
            Point(.95f, -.50f), Point(.87f, .44f), Point(.71f, .80f + lip),
            Point(.55f, .42f));
    }

    /// <summary>紧贴走过的第一段留下短尾，连在折点上几拍，再从靠近折点的一端断开。</summary>
    /// <param name="elbow">碰撞推进真正抵达的折点。</param>
    /// <param name="inbound">压焰前的方向。</param>
    /// <param name="age">抵达折点后经过的世界秒数。</param>
    private void DrawElbowWake(Vector3 elbow, Vector2 inbound, float age)
    {
        if (age < 0f || age >= ElbowLife) return;
        float life = age / ElbowLife;
        float cut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeaveAt - TurnAt, LeaveAt - TurnAt + .055f, age));
        float heat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, 1f, life));
        Vector2 centre = Project(elbow, elbow.z);
        Vector2 forward = ScreenAxis(inbound), near = NearSide(forward);
        Vector2 Point(float along, float across) => centre + forward * along + near * across;
        float join = .4f - 3.65f * cut, width = Mathf.Lerp(1f, .45f, cut);
        var layer = Layer(elbow);
        layer.Poly("#a83328", heat,
            Point(-6.10f, -.78f), Point(-4.25f, -.48f), Point(-3.40f, -1.56f * width),
            Point(join, -1.05f * width), Point(join, .67f * width), Point(-3.95f, 1.47f * width),
            Point(-5.40f, .49f));
        layer.Poly("#e45a2c", heat * (1f - cut),
            Point(-4.7f, -.2f), Point(-3.18f, -1.03f * width),
            Point(join, -.6f * width), Point(join, .38f * width), Point(-3.25f, .6f * width));

        for (int index = 0; index < 2; index++)
        {
            float grain = PixelMotion.Noise(seed, index + 19);
            Vector2 chip = Point(-4.4f - index * 1.2f - cut * (1f + grain), (index - .5f) * (2f + cut));
            layer.Box(chip.x, chip.y, 1f, 1f, life < .57f ? "#e36732" : "#a2432c", heat * cut);
        }
    }

    /// <summary>在真实触面压出有厚度的亮片，收尾的火屑沿表面向来路退回。</summary>
    /// <param name="contact">实际触身或挡住的位置。</param>
    /// <param name="face">画面上指向触面的方向。</param>
    /// <param name="age">接触后经过的世界秒数。</param>
    private void DrawContact(in Contact contact, Vector2 face, float age)
    {
        if (age < 0f || age >= ContactLife) return;
        float life = age / ContactLife, heat = 1f - life;
        Vector3 touch = contact.Point;
        Vector2 at = Project(touch, touch.z);
        var layer = Layer(touch);
        if (contact.Kind == End.Wall)
        {
            if (wallFace == null)
            {
                wallFace = new PixelWorldCanvas(root, "折焰 · 墙面火星", RenderSortingLayerNames.Objects_4, 8,
                    WallSize, WallSize, Density);
                wallFace.Place((Vector2)touch + Vector2.up * touch.z, false);
            }
            layer = wallFace;
            at = Vector2.one * (WallSize * .5f);
        }

        Vector2 tangent = new(-face.y, face.x);
        Vector2 Point(float back, float across) => at - face * back + tangent * across;
        float drift = PixelMotion.EaseOut(life);
        if (life < .54f)
        {
            float spread = Mathf.InverseLerp(0f, .54f, life);
            float wing = Mathf.Lerp(1.75f, 3.15f, spread);
            float depth = Mathf.Lerp(3.2f, 1.0f, spread);
            layer.Poly("#d64728", heat,
                Point(.75f, -wing), Point(0f, -wing * .55f), Point(0f, wing * .7f),
                Point(.90f, wing), Point(depth, wing * .30f), Point(depth * .83f, -wing * .28f));
            layer.Poly("#ffad44", heat,
                Point(.40f, -wing * .78f), Point(0f, -wing * .40f), Point(0f, wing * .44f),
                Point(.60f, wing * .66f), Point(depth * .83f, .1f), Point(depth * .63f, -.6f));
            layer.Poly("#fff2ae", 1f - spread,
                Point(.16f, -wing * .52f), Point(0f, wing * .28f), Point(.61f, wing * .35f),
                Point(depth * .56f, .14f), Point(depth * .50f, -.55f));
        }
        for (int index = 0; index < 3; index++)
        {
            float grain = PixelMotion.Noise(seed, index + 31);
            Vector2 pixel = Point(.75f + (1.5f + 1.9f * grain) * life, (index - 1f) * (1f + 3f * drift));
            layer.Box(pixel.x, pixel.y, 1f, 1f, life < .42f ? "#ffc465" : "#bf492b", heat);
        }
    }

    /// <summary>远侧火片由原版整身遮挡，近侧火片在人物身前。</summary>
    /// <param name="point">火片当前的实际位置。</param>
    private PixelWorldCanvas Layer(Vector2 point) => point.y > origin.y + .10f ? behind : front;

    /// <summary>把地图上的来向转到向下数行的画布上。</summary>
    /// <param name="axis">真实运动或触面的方向。</param>
    private static Vector2 ScreenAxis(Vector2 axis) => new(axis.x, -axis.y);

    /// <summary>火舌较暗的一面偏向画面下方，换朝向时仍和亮面分开。</summary>
    /// <param name="forward">画面上的前进方向。</param>
    private static Vector2 NearSide(Vector2 forward) =>
        forward.x >= 0f ? new(-forward.y, forward.x) : new(forward.y, -forward.x);

    /// <summary>用原版地图向上投出高度；地面的影仍留在下方。</summary>
    /// <param name="point">地图位置。</param>
    /// <param name="height">从地面起算的实际高度。</param>
    private Vector2 Project(Vector2 point, float height) =>
        new(canvasSize * .5f + (point.x - origin.x) * Density, canvasSize * .5f - (point.y - origin.y + height) * Density);

    /// <summary>随本次施放回收所有像素层。</summary>
    public void Dispose()
    {
        wallFace?.Dispose();
        ground.Dispose();
        behind.Dispose();
        front.Dispose();
    }
}
