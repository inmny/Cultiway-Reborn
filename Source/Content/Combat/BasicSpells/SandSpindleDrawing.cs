using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用相接的沙石切面画出低飞的螺锥，用真实触点放出短促碎屑。</summary>
internal sealed class SandSpindleDrawing : System.IDisposable
{
    /// <summary>每格十二个像素，八个面绕锥轴转动。</summary>
    private const int Density = 12, Canvas = 64, Sides = 8;

    /// <summary>由锥尖到锥尾的剖面位置与宽度，末端略削去棱角。</summary>
    private static readonly Vector2[] Profile =
    [
        new(0f, .025f), new(.23f, .25f), new(.46f, .49f), new(.68f, .72f),
        new(.89f, .94f), new(.96f, 1f), new(1f, .69f)
    ];

    /// <summary>由背光土褐到朝光浅赭的实色，尖端薄边另用浅砂色。</summary>
    private static readonly string[] Soil = ["#4B3328", "#644330", "#815638", "#A47044", "#C08A54", "#D8A564"];

    /// <summary>投影、断面、碎石受光边和尖端亮砂。</summary>
    private const string Shadow = "#352A26", Crack = "#52382B", Chip = "#B37F4B", Bright = "#E8BB79", Lip = "#F3D29B";

    /// <summary>脚下投影和实体各有独立画层，更新时沿像素格移动。</summary>
    private readonly PixelWorldCanvas shadow, material;
    /// <summary>巨相按起手、旋飞和碎开时的同一条时间线增长。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>巨相画布留出长尾、卷脊与断片掠出的空间。</summary>
    private readonly int canvas;
    private readonly int seed;
    private Vector2 centre;

    /// <summary>旋转的锥体剖面与当前画面里由远到近的各个实色面。</summary>
    private readonly Vector3[,] rings = new Vector3[Profile.Length, Sides];
    private readonly List<Face> faces = new(Profile.Length * Sides);

    /// <summary>记着一个石面的投影四角、远近和相邻亮脊的宽度。</summary>
    /// <param name="first">靠锥尖的第一角。</param>
    /// <param name="second">靠锥尾的第一角。</param>
    /// <param name="third">靠锥尾的第二角。</param>
    /// <param name="fourth">靠锥尖的第二角。</param>
    /// <param name="depth">排序用的相机远近。</param>
    /// <param name="tone">主体面的色板位置。</param>
    /// <param name="ridge">贴着主体面的亮脊宽度。</param>
    private readonly struct Face(Vector2 first, Vector2 second, Vector2 third, Vector2 fourth, float depth, int tone, float ridge)
    {
        /// <summary>用同一对边在主体旁填亮脊。</summary>
        internal readonly Vector2 First = first, Second = second, Third = third, Fourth = fourth;
        /// <summary>画面顺序、主体色和亮脊宽度。</summary>
        internal readonly float Depth = depth, Ridge = ridge;
        internal readonly int Tone = tone;
    }

    /// <summary>建立随本次施放回收的两张原版画布。</summary>
    /// <param name="root">共用施放的画布根。</param>
    /// <param name="seed">让同一枚砂锥的碎屑每帧保持连贯。</param>
    /// <param name="appearance">螺壳的巨相大小与增长时长。</param>
    internal SandSpindleDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        canvas = appearance.Target > 1f ? 288 : Canvas;
        shadow = new PixelWorldCanvas(root, "砂螺 · 地影", RenderSortingLayerNames.Objects_4, -108, canvas, canvas, Density);
        material = new PixelWorldCanvas(root, "砂螺 · 沙石", RenderSortingLayerNames.Objects_4, -57, canvas, canvas, Density);
    }

    /// <summary>掌前先卷进几粒沙，再把它们合成紧实的锥头。</summary>
    /// <param name="hand">本帧真实手部位置。</param>
    /// <param name="forward">人物实际瞄准朝向。</param>
    /// <param name="progress">起手经过的比例。</param>
    internal void Gather(Vector3 hand, Vector2 forward, float progress)
    {
        BeginFrame(hand);
        var pose = new SandSpindlePose(hand, Mathf.Lerp(.055f, .14f, progress));
        if (appearance.Target > 1f)
            DrawVaneshape(hand, forward, progress * .72f, 1f - progress * .46f);
        DrawCone(pose, forward, progress * 4f, Growth(progress * SandSpindleCast.ReleaseAt));
        Vector2 side = Side(forward);
        for (int index = 0; index < 6; index++)
        {
            float angle = index * 1.0472f + progress * 6.6f;
            float radius = Mathf.Lerp(.29f, .085f, progress) * Mathf.Lerp(.65f, 1.1f, Noise(index, 1));
            Vector3 point = hand + (Vector3)(side * (Mathf.Cos(angle) * radius) -
                forward * (radius * Noise(index, 2)));
            point.z += Mathf.Sin(angle) * radius * .75f;
            ChipAt(point, forward, 1f + (index % 2), .35f + progress * .65f);
        }
        Publish();
    }

    /// <summary>贴地飞行时先投影，再画有明暗的螺面和刚脱落的砂粒。</summary>
    /// <param name="pose">实际锥尖位置和成形尺寸。</param>
    /// <param name="forward">实际飞行的方向。</param>
    /// <param name="at">离手后实际飞过的世界秒数。</param>
    internal void Fly(in SandSpindlePose pose, Vector2 forward, float at)
    {
        BeginFrame(pose.Tip);
        float growth = Growth(at + SandSpindleCast.ReleaseAt);
        DrawShadow(pose, forward, growth: growth);
        if (appearance.Target > 1f)
            DrawVaneshape(pose.Tip, forward, pose.Size, .93f);
        DrawCone(pose, forward, 4f + at * 42f, growth);
        Vector2 side = Side(forward);
        for (int index = 0; index < 7; index++)
        {
            float shed = Mathf.Repeat(at * 9f + Noise(index, 3), 1f);
            float turn = at * 31f - shed * 4f + index * 2.4f;
            float lateral = (SandSpindlePose.Width * .83f + shed * .19f) * Mathf.Cos(turn);
            float behind = SandSpindlePose.Length + shed * .88f;
            Vector3 point = pose.Tip + (Vector3)((side * lateral - forward * behind) * pose.Size);
            point.z = Mathf.Lerp(pose.Tip.z + .25f * Mathf.Sin(turn), .025f, shed);
            float alpha = pose.Size * (1f - shed);
            ChipAt(point, forward, 1f + Noise(index, 4) * 2f, alpha);
        }
        Publish();
    }

    /// <summary>在真实触点断成几片厚石，再留下短促落下的碎粒。撞墙时碎屑向来侧退。</summary>
    /// <param name="pose">停下时最后的锥尖位置和尺寸。</param>
    /// <param name="point">已经确认的实际接触面。</param>
    /// <param name="forward">实际来向。</param>
    /// <param name="rebound">挡面朝外的方向，碰活物和力尽时为空。</param>
    /// <param name="age">触点成立之后经过的秒数。</param>
    /// <param name="duration">碎屑全部收回的时长。</param>
    internal void Break(in SandSpindlePose pose, Vector3 point, Vector2 forward, Vector2 rebound,
        float age, float duration, float impactAt)
    {
        BeginFrame(point);
        bool blocked = rebound != Vector2.zero;
        Vector2 away = blocked ? rebound : -forward;
        Vector2 tangent = Side(away);
        float fade = 1f - Mathf.InverseLerp(.09f, duration, age);
        float growth = Growth(impactAt) - 1f;
        if (growth > 0f)
            DrawVaneshape(point, forward, Mathf.Lerp(.9f, 1.16f, age / duration), fade,
                Mathf.SmoothStep(0f, 1f, age / duration));
        if (age < .13f)
        {
            float remain = 1f - age / .13f;
            DrawShadow(pose, forward, remain * .65f, 1f + growth * remain);
            Vector3 flash = point + (Vector3)(away * .075f);
            ChipAt(flash, tangent, Mathf.Lerp(2f, 5.1f, remain) * Mathf.Lerp(.6f, 1f, pose.Size), remain);
            for (int index = 0; index < 3; index++)
            {
                float spread = index - 1;
                Vector3 slab = point + (Vector3)(away * (.20f + index * .26f + age * 1.4f) +
                    tangent * (spread * (.11f + age * 2.3f)));
                slab.z = Mathf.Max(.06f, pose.Tip.z + spread * .15f - age * .8f);
                ChipAt(slab, away + tangent * (spread * .55f), (3.3f + 2.5f * remain) * Mathf.Lerp(.48f, 1f, pose.Size),
                    remain);
            }
        }

        int slabs = Mathf.CeilToInt(growth * 4f);
        for (int index = 0; index < slabs; index++)
        {
            float flight = age - Noise(index, 11) * .055f;
            if (flight < 0f) continue;
            float lateral = Mathf.Lerp(-1f, 1f, Noise(index, 12));
            Vector3 slab = point + (Vector3)(away * ((.38f + flight * 3f) * growth) +
                tangent * (lateral * growth * (.26f + flight * 2.6f)));
            slab.z = Mathf.Max(.04f, point.z + flight * growth * (2.8f + Noise(index, 2) * 1.7f) -
                flight * flight * 17f);
            float size = (4f + 3f * Noise(index, 4)) * (1f + growth * .52f);
            shadow.Disc(Pixel(slab, false), size * .7f, size * .34f, Shadow, fade * .36f);
            ChipAt(slab, away + tangent * lateral, size, fade);
        }
        for (int index = 0; index < 13; index++)
        {
            float delay = Noise(index, 5) * .052f;
            float flight = age - delay;
            if (flight < 0f) continue;
            float speed = Mathf.Lerp(.30f, 3.2f, Noise(index, 6));
            float scatter = Mathf.Lerp(-3.0f, 3.0f, Noise(index, 7));
            Vector3 chip = point + (Vector3)(away * (.14f + flight * speed) + tangent * (flight * scatter));
            chip.z = Mathf.Max(.025f, Mathf.Min(.51f, point.z) + Mathf.Lerp(.4f, 2.5f, Noise(index, 8)) *
                flight - 10.2f * flight * flight);
            float size = Mathf.Lerp(1.05f, 3.35f, Noise(index, 9)) * Mathf.Lerp(.7f, 1f, pose.Size);
            if (chip.z > .10f)
                shadow.Disc(Pixel(chip, false), size * .63f, size * .38f, Shadow, .29f * fade);
            ChipAt(chip, away + tangent * (scatter * .32f), size, fade * Mathf.Lerp(.60f, 1f, Noise(index, 10)));
        }
        Publish();
    }

    /// <summary>在真实锥尖后分层展开砂脊，脊根投到地面，受光折面随高度抬起。</summary>
    /// <param name="tip">本帧的锥尖或已经确认的触点。</param>
    /// <param name="forward">砂螺实际朝向。</param>
    /// <param name="spread">砂脊展开的程度。</param>
    /// <param name="alpha">散开后逐渐退去的砂脊。</param>
    /// <param name="collapse">触敌后卷脊逐层压回地面的程度。</param>
    private void DrawVaneshape(Vector3 tip, Vector2 forward, float spread, float alpha, float collapse = 0f)
    {
        Vector2 side = Side(forward);
        for (int pair = 3; pair >= 1; pair--)
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float width = .74f + pair * 1.52f;
            Vector3 root = tip - (Vector3)(forward * ((.35f + pair * .35f) * spread));
            Vector3 heel = tip + (Vector3)((-forward * (1.55f + pair * 1.2f) + side * (sign * (.22f + width))) * spread);
            Vector3 toe = heel + (Vector3)((forward * 1.58f - side * (sign * width * .46f)) * spread);
            Vector3 crest = Vector3.Lerp(root, heel, .72f);
            crest.z += (1.24f + pair * 1.12f) * spread * (1f - collapse);
            Vector3 shoulder = Vector3.Lerp(root, crest, .55f) + (Vector3)(forward * (.42f * spread));
            shoulder.z += .52f * spread * (1f - collapse);
            shadow.Poly(Shadow, alpha * .52f, Pixel(root, false), Pixel(toe, false), Pixel(heel, false));
            material.Poly(Soil[2], alpha, Pixel(root), Pixel(toe), Pixel(crest), Pixel(shoulder));
            material.Poly(Soil[5], alpha, Pixel(root), Pixel(shoulder), Pixel(crest), Pixel(heel));
            material.Poly(Lip, alpha, Pixel(root), Pixel(shoulder), Pixel(crest),
                Pixel(Vector3.Lerp(crest, heel, .16f)));
            for (int seam = 1; seam <= 3; seam++)
            {
                float fraction = seam * .18f;
                Vector3 cut = Vector3.Lerp(crest, toe, fraction);
                Vector3 light = Vector3.Lerp(shoulder, heel, fraction);
                material.Poly(Crack, alpha * .79f, Pixel(cut), Pixel(light),
                    Pixel(Vector3.Lerp(light, heel, .10f)));
            }
        }
    }

    /// <summary>取实际锥体脚下的渐宽投影，和飞起的实体分开绘制。</summary>
    /// <param name="pose">共用的锥尖和大小。</param>
    /// <param name="forward">锥轴的实际方向。</param>
    /// <param name="alpha">结束时投影保留的比例。</param>
    /// <param name="growth">可见砂壳的大小倍率。</param>
    private void DrawShadow(in SandSpindlePose pose, Vector2 forward, float alpha = 1f, float growth = 1f)
    {
        Vector2 tip = (Vector2)pose.Tip + Vector2.down * .045f;
        Vector2 stride = forward * (pose.Size * SandSpindlePose.Length * growth);
        Vector2 side = Side(forward) * (pose.Size * SandSpindlePose.Width * .84f * growth);
        Vector2 heel = tip - stride;
        shadow.Poly(Shadow, .46f * alpha, Pixel(tip, false),
            Pixel(tip - stride * .47f + side * .52f, false), Pixel(heel + stride * .10f + side, false),
            Pixel(heel + side * .57f, false), Pixel(heel - side * .57f, false),
            Pixel(heel + stride * .10f - side, false), Pixel(tip - stride * .47f - side * .52f, false));
    }

    /// <summary>先取随时间扭转的实体剖面，再从远到近铺暗面、本色和紧贴表面的交错亮脊。</summary>
    /// <param name="pose">实际锥尖和成形尺寸。</param>
    /// <param name="forward">实际飞行方向。</param>
    /// <param name="spin">世界时间定出的转角。</param>
    /// <param name="growth">锥体外壳在当前时点的大小。</param>
    private void DrawCone(in SandSpindlePose pose, Vector2 forward, float spin, float growth)
    {
        Vector2 side = Side(forward);
        faces.Clear();
        for (int ring = 0; ring < Profile.Length; ring++)
        {
            Vector2 profile = Profile[ring];
            Vector3 origin = pose.Tip - (Vector3)(forward * (profile.x * pose.Size * SandSpindlePose.Length * growth));
            for (int edge = 0; edge < Sides; edge++)
            {
                float angle = EdgeAngle(ring, edge, spin);
                float cut = edge % 2 == 0 ? 1f : .80f;
                float rim = edge % 2 == 0 ? Mathf.Sin(profile.x * 13f + edge * .5f) * .24f : 0f;
                float radius = profile.y * pose.Size * cut * (growth + (growth - 1f) * rim);
                rings[ring, edge] = origin + (Vector3)(side * (Mathf.Cos(angle) * radius * SandSpindlePose.Width));
                float up = Mathf.Sin(angle);
                rings[ring, edge].z += up * radius * SandSpindlePose.Depth *
                    (up > 0f ? 1f + (growth - 1f) * .32f : 1f / growth);
            }
        }

        for (int ring = 0; ring < Profile.Length - 1; ring++)
        for (int edge = 0; edge < Sides; edge++)
        {
            int next = (edge + 1) % Sides;
            float angle = (EdgeAngle(ring, edge, spin) + EdgeAngle(ring + 1, edge, spin)) * .5f + .39f;
            float light = Mathf.Clamp01(.41f + .40f * Mathf.Sin(angle) -
                .22f * side.x * Mathf.Cos(angle) + .09f * side.y * Mathf.Cos(angle));
            int tone = Mathf.Clamp(Mathf.RoundToInt(light * 5f) + (edge % 2 == 0 ? 0 : -1), 0, 5);
            float ridge = edge switch
            {
                0 or 5 => .34f,
                3 or 7 => .22f,
                _ => 0f
            };
            AddFace(rings[ring, edge], rings[ring + 1, edge], rings[ring + 1, next],
                rings[ring, next], tone, ridge);
        }

        int back = Profile.Length - 1;
        Vector3 heel = pose.Tip - (Vector3)(forward * (pose.Size * SandSpindlePose.Length * growth));
        for (int edge = 0; edge < Sides; edge++)
            AddFace(heel, rings[back, edge], rings[back, (edge + 1) % Sides], heel, edge % 2 == 0 ? 1 : 2, 0f);

        faces.Sort(static (left, right) => left.Depth.CompareTo(right.Depth));
        foreach (Face face in faces)
        {
            material.Poly(Soil[face.Tone], 1f, face.First, face.Second, face.Third, face.Fourth);
            if (face.Ridge <= 0f) continue;
            string tint = face.Tone >= 4 ? Bright : Soil[Mathf.Min(face.Tone + 2, 5)];
            material.Poly(tint, 1f, face.First, face.Second,
                Vector2.Lerp(face.Second, face.Third, face.Ridge),
                Vector2.Lerp(face.First, face.Fourth, face.Ridge * .85f));
            if (growth > 1.7f && face.Tone >= 3)
            {
                Vector2 first = Vector2.Lerp(face.First, face.Fourth, .62f);
                Vector2 second = Vector2.Lerp(face.Second, face.Third, .72f);
                Vector2 chip = Vector2.Lerp(second, face.Third, .54f);
                material.Poly(Crack, .85f, first, second, chip);
                material.Poly(Lip, .93f, first, second, Vector2.Lerp(second, chip, .33f));
            }
        }

        if (pose.Size >= .45f)
        {
            Vector2 tip = Pixel(pose.Tip);
            material.Box(tip.x - 1f, tip.y - 1f, 2f, 2f, Lip);
        }
    }

    /// <summary>以世界时间取得可见螺壳大小，原式始终画原来的体积。</summary>
    /// <param name="time">从起手算起的世界秒数。</param>
    private float Growth(float time) => Mathf.Clamp(appearance.At(time, appearance.Seconds), 1f, 3.8f);

    /// <summary>同一条棱经过各剖面时逐渐错开，向前飞的同时绕锥轴拧动。</summary>
    /// <param name="ring">从锥尖数的剖面编号。</param>
    /// <param name="edge">该剖面的棱角编号。</param>
    /// <param name="spin">此刻的全体转角。</param>
    private static float EdgeAngle(int ring, int edge, float spin) =>
        spin + edge * (Mathf.PI * 2f / Sides) + Profile[ring].x * 3.8f;

    /// <summary>把实体石面转成原版俯视画面，按其实际前后位置排队。</summary>
    /// <param name="first">靠锥尖的第一角。</param>
    /// <param name="second">靠锥尾的第一角。</param>
    /// <param name="third">靠锥尾的第二角。</param>
    /// <param name="fourth">靠锥尖的第二角。</param>
    /// <param name="tone">主体面的色板位置。</param>
    /// <param name="ridge">贴着主体面的亮脊宽度。</param>
    private void AddFace(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth, int tone, float ridge)
    {
        Vector3 middle = (first + second + third + fourth) * .25f;
        faces.Add(new Face(Pixel(first), Pixel(second), Pixel(third), Pixel(fourth), middle.z - middle.y, tone, ridge));
    }

    /// <summary>用暗断面和相邻亮边画一片小石，足够小时只留一粒砂。</summary>
    /// <param name="point">小石的实际地图位置和高度。</param>
    /// <param name="heading">石片飞出去的方向。</param>
    /// <param name="size">画面中的像素大小。</param>
    /// <param name="alpha">这片石头剩下的可见程度。</param>
    private void ChipAt(Vector3 point, Vector2 heading, float size, float alpha)
    {
        Vector2 pixel = Pixel(point);
        if (size < 1.7f)
        {
            material.Box(pixel.x, pixel.y, 1f, 1f, Bright, alpha);
            return;
        }
        Vector2 axis = new Vector2(heading.x, -heading.y).normalized * (size * .62f);
        Vector2 cross = Side(axis) * .72f;
        Vector2 head = pixel + axis, left = pixel + cross, tail = pixel - axis, right = pixel - cross * .75f;
        material.Poly(Crack, alpha, head, left, tail, right);
        material.Poly(Chip, alpha, head, left, tail + cross * .53f, pixel);
        if (size > 3.2f) material.Poly(Bright, alpha, head, left, Vector2.Lerp(left, pixel, .72f));
    }

    /// <summary>将两张画布放在当前锥尖或接触点附近，以整像素为单位平移。</summary>
    /// <param name="point">这一帧的实际画面中心。</param>
    private void BeginFrame(Vector2 point)
    {
        centre = new Vector2(Mathf.Round(point.x * Density), Mathf.Round(point.y * Density)) / Density;
        shadow.Place(centre, false);
        material.Place(centre, false);
        shadow.Clear();
        material.Clear();
    }

    /// <summary>原版画面向上折算高度，投影仍留在地面的原位。</summary>
    /// <param name="point">地图位置与实际高度。</param>
    /// <param name="lift">是否画实体的离地高度。</param>
    private Vector2 Pixel(Vector3 point, bool lift = true) => new(
        canvas * .5f + (point.x - centre.x) * Density,
        canvas * .5f - (point.y - centre.y + (lift ? point.z : 0f)) * Density);

    /// <summary>取得固定在本次施放上的碎石特征。</summary>
    /// <param name="index">碎石编号。</param>
    /// <param name="channel">要取的位置、颜色或速度特征。</param>
    private float Noise(int index, int channel) => PixelMotion.Noise(seed, index * 13 + channel);

    /// <summary>取垂直于当前行进方向的横向。</summary>
    /// <param name="heading">原来的行进方向。</param>
    private static Vector2 Side(Vector2 heading) => new(-heading.y, heading.x);

    /// <summary>绘成后把两张透明画布交给原版相机。</summary>
    private void Publish()
    {
        shadow.Publish();
        material.Publish();
    }

    /// <summary>回收本次所用的影子和实体画层。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        material.Dispose();
    }
}
