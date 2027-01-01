using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>瞬发招式在交割处留下的动作。长轴为来向，短轴为侧向，落脚面在人物身后。</summary>
internal enum ContactStroke
{
    Sprout, Weave, Scatter, Pact, Shear, Return, Root, Palisade, Cover, Dash, Coil, Claw, Toss,
    Dive, Crush, Breath, Crown, Flare, Fork, Shower, Rift, Mist, Gaze, Jaws, Fan
}

/// <summary>回执冻结脚点、投影和来路。每个动作只读不可变画稿，不从绘制线程访问人物。</summary>
/// <param name="stroke">实际运动。</param>
/// <param name="piece">枝叶、羽片、獠牙等手绘部件。</param>
/// <param name="color">暗面到亮芯的色阶。</param>
/// <param name="count">单个形体的分件数。</param>
internal sealed class ContactInk(ContactStroke stroke, PixelImage piece, Pigment color, int count)
{
    /// <summary>脏腑与血珠。</summary>
    internal static readonly Pigment Blood = new("#341828", "#681c36", "#aa2f41", "#ed5547", "#fff1ca", "#f59078");
    /// <summary>毒液和蚀痕。</summary>
    internal static readonly Pigment Venom = new("#252336", "#383650", "#78843c", "#bfe861", "#ffffce", "#d1f595");

    /// <summary>第一处实效画主体，余下对象只在脚边显示接触，不重复绘制整片区域。</summary>
    /// <param name="results">原式能确认的收益。</param>
    /// <param name="radius">实际作用半径。</param>
    internal EffectRule[] Responses(SpellEventKind results, float radius) =>
    [
        new(results, e => Paint(e, radius, true), SpellRepeat.OncePerCast),
        new(results, e => Paint(e, radius, false), SpellRepeat.OncePerTarget)
    ];

    /// <summary>接触与退势都在当前场地画笔中完成。</summary>
    private void Paint(SpellEffectContext e, float radius, bool main)
    {
        var cast = (WorldSpellCast)e.World;
        if (cast.Visuals == null) return;
        var result = e.Result;
        var at = InkPose.Project(result.Point);
        var source = InkPose.Project(e.Part.Step.Origin);
        // 群体作用中心始终是瞄准处。首人抵消后不能把落区移到第二人脚下。
        if (main && radius > 0) at = InkPose.Project(e.Part.Step.Aim);
        var x = result.DirectionOr(e.Part.Step.Forward);
        if (x.sqrMagnitude < .001f) x = Vector2.right;
        x.Normalize();
        var size = main ? radius > 0 ? radius : 1.45f : .78f;
        int seed = unchecked((int)(cast.Id * 73 + result.Target));
        var pose = new InkPose(at, x, Vector2.Perpendicular(x), 0, 0, size, seed, stroke: at - source,
            ground: result.Point.y, working: 1);
        if (!main)
        {
            cast.Visuals.After(result.Kind == SpellEventKind.Blocked ? InkPatterns.Deflect : InkPatterns.Contact,
                pose, color, .32f, 1.2f);
            return;
        }
        float seconds = stroke is ContactStroke.Claw or ContactStroke.Shear or ContactStroke.Dash or ContactStroke.Fan
            ? .38f : radius > 0 ? .91f : .66f;
        cast.Visuals.After(Draw, pose, color, seconds, Max(size, pose.Stroke.magnitude) + 3);
    }

    /// <summary>分件按落脚面转折，向背面转去的部分在人物背后。</summary>
    internal void Draw(InkLines l, in InkPose pose, in Pigment ink)
    {
        var p = pose;
        var c = ink;
        float t = p.Phase, r = p.Scale, u = EaseOut(t), fade = 1 - SmoothStep(0, 1, Mathf.Clamp01((t - .52f) * 2.1f));
        var at = p.At;
        var up = Vector2.up;
        var right = Vector2.right;
        int initial = l.Marks.Count;
        Vector2 Around(float a, float distance, float depth = 1) => new(Cos(a) * distance, Sin(a) * distance * depth);
        void Shank(Vector2 a, Vector2 b, float width, bool rear = false)
        {
            l.Part(rear ? .13f : -.12f);
            l.Line(a - up * .07f, b - up * .07f, width + .09f, c.Edge, .9f, rear);
            l.Line(a, b, width, c.Mid, 1, rear);
            l.Line(a + up * .05f, Vector2.Lerp(a, b, .81f) + up * .05f, width * .38f, c.Lit, .94f, rear);
        }
        if (stroke == ContactStroke.Fork)
        {
            // 落雷有一条通向触点的主干，先亮出分支，随后只余折线上的小段电光。
            l.Part(-.12f);
            var last = at;
            for (int k = 1; k <= 11; k++)
            {
                float drift = Noise(p.Seed + FloorToInt(t * 11), k) - .5f;
                var joint = at + up * (.45f * k) + right * (drift * (.55f + .08f * k));
                float light = (.62f + .38f * Cos(t * 31)) * (1 - t);
                l.Line(last, joint, .46f, c.Mid, .55f * light);
                l.Line(last, joint, .21f, c.Lit, light);
                l.Line(last, joint, .093f, c.Core, 1 - t);
                if (k % 3 == 0) l.Line(joint, last + right * (drift * 2) - up * .48f, .09f, c.Fleck, light);
                last = joint;
            }
            InkPatterns.Forks(l, p, c);
        }
        if (stroke == ContactStroke.Flare) InkPatterns.Flare(l, p, c);
        if (stroke is ContactStroke.Crush or ContactStroke.Rift) InkPatterns.Crushed(l, p, c);
        for (int i = 0; i < count; i++)
        {
            float q = Noise(p.Seed, i), angle = 2 * PI * i / count + .31f;
            float lane = (i + .5f) / count * 2 - 1;
            float age = Mathf.Clamp01((t - q * .13f) * 1.16f);
            float open = EaseOut(age), spring = Sin(age * PI), h = (.6f + .4f * q) * spring;
            var ray = Around(angle, 1);
            var ground = at + ray * (r * open * (.52f + .42f * q));
            bool back = ray.y > 0;
            l.Part(back ? .13f : -.12f);
            switch (stroke)
            {
                case ContactStroke.Sprout:
                case ContactStroke.Root:
                case ContactStroke.Palisade:
                case ContactStroke.Cover:
                    bool root = stroke == ContactStroke.Root;
                    bool wall = stroke == ContactStroke.Palisade;
                    bool roof = stroke == ContactStroke.Cover;
                    var foot = wall ? at + p.Y * (lane * r) - p.X * (.4f * lane * lane) : ground;
                    var joint = Vector2.Lerp(at, foot, .63f) + up * (root ? .18f : h * (roof ? 2.5f : 1.1f));
                    var tip = foot + up * (h * (wall ? 2.9f : root ? .34f : 1.74f));
                    l.Part(foot.y - at.y);
                    l.Spot(foot, .37f, c.Edge, .48f * spring, flat: .46f);
                    if (wall)
                    {
                        var branch = p.X * ((i % 2 == 0 ? 1 : -1) * (.35f + .34f * h));
                        var fork = Vector2.Lerp(foot, tip, .58f) + branch;
                        Shank(foot, fork, .28f, back);
                        Shank(fork, tip, .17f, back);
                        l.Between(piece, fork, fork + branch * .82f + up * h, .61f, 1);
                        l.Between(piece, foot - p.X * .22f, tip + up * .16f, .91f, 1);
                        l.Spot(foot + branch * .4f, .22f, c.Base, .88f, flat: .55f);
                        break;
                    }
                    Shank(at, joint, .21f, back || root);
                    Shank(joint, tip, .15f, back || root);
                    l.Between(piece, wall ? foot : tip - up * .21f, tip + ray * .38f + up * .5f, .37f + .52f * h, 1);
                    break;
                case ContactStroke.Claw:
                case ContactStroke.Shear:
                case ContactStroke.Fan:
                case ContactStroke.Dash:
                    var axis = stroke == ContactStroke.Fan ? (p.X + p.Y * (.7f * lane)).normalized : p.X;
                    var lead = at + axis * ((open - .46f) * r * 1.6f) + p.Y * (lane * .71f);
                    var tail = stroke == ContactStroke.Dash ? at - p.Stroke :
                        lead - axis * (spring * (stroke == ContactStroke.Shear ? 2.6f : 1.2f));
                    if (stroke == ContactStroke.Fan) tail = at - p.Stroke;
                    var kink = Vector2.Lerp(tail, lead, .56f) + p.Y * (spring * (stroke == ContactStroke.Claw ? .48f : -.17f));
                    Shank(tail, kink, .1f);
                    Shank(kink, lead, .14f + .12f * spring);
                    l.Between(piece, lead - axis * .52f, lead + axis * .32f, .43f + .19f * h, 1);
                    break;
                case ContactStroke.Return:
                case ContactStroke.Weave:
                case ContactStroke.Breath:
                    bool draw = stroke == ContactStroke.Return;
                    float phase = draw ? Clamp((t - .19f * q) * 1.38f, 0, 1) : Repeat(t * 1.22f + q * .36f, 1);
                    var span = p.Stroke.sqrMagnitude > .05f ? p.Stroke : p.X * 1.3f;
                    var prev = at;
                    for (int j = 0; j <= 10; j++)
                    {
                        float f = Mathf.Clamp01(phase - .036f * j);
                        float side = Sin(PI * f) * (lane * 1.51f + .29f * Sin(f * 10 + i));
                        if (stroke == ContactStroke.Breath) side += f * lane * r;
                        var node = at - span * (draw ? f : 1 - f) + p.Y * side + up * (.37f + h * f);
                        if (j > 0) l.Line(prev, node, (.26f - j * .021f) * (draw ? 1 : .72f), j < 4 ? c.Lit : c.Mid, 1 - j * .06f);
                        else l.Picture(piece, node, .29f + .24f * spring, f * 4, 1);
                        prev = node;
                    }
                    break;
                case ContactStroke.Coil:
                case ContactStroke.Crown:
                case ContactStroke.Pact:
                case ContactStroke.Jaws:
                    bool jaws = stroke == ContactStroke.Jaws;
                    float a = angle + (jaws ? 0 : u * (stroke == ContactStroke.Coil ? 4 : 1.22f));
                    float distance = r * (jaws ? .93f - .59f * spring : stroke == ContactStroke.Pact ? 1 - .63f * u : .67f + .15f * spring);
                    var offset = Around(a, distance, r > 2 ? .9f : .65f);
                    var baseAt = at + offset;
                    var top = baseAt + up * (stroke == ContactStroke.Crown ? h * 1.8f : .43f + .24f * Sin(a + t * 8));

                    l.Part(offset.y);
                    l.Spot(baseAt, .39f, c.Edge, .48f, flat: .42f);
                    if (stroke == ContactStroke.Coil)
                    {
                        // 首尾逐节随盘绕方向起落，时轮的刻线与转针同轴。
                        bool broad = r > 2;
                        var prevCoil = top;
                        float length = 2 * PI / count;
                        for (int k = 1; k <= 10; k++)
                        {
                            float s = k * .1f;
                            float v = a - length * s;
                            var next = at + Around(v, distance, broad ? .9f : .65f) + up * (.43f + .24f * Sin(v + t * 8));
                            Shank(prevCoil, next, broad ? .12f : .33f - .16f * s, Sin(v) > 0);
                            if (broad && k % 3 == 0)
                                l.Line(next, next - Around(v, k == 6 ? .44f : .24f), .08f, c.Lit, .88f);
                            prevCoil = next;
                        }
                        if (broad && i == 0)
                        {
                            var hub = at + up * .43f;
                            Shank(hub, top, .17f); Shank(hub, hub + Around(a * .36f, r * .41f), .22f);
                            l.Picture(piece, hub, 1.26f, -.17f * t, 1);
                        }
                    }
                    l.Part(offset.y);
                    if (jaws) l.Between(piece, top, top - offset.normalized * .74f, .53f, 1);
                    else l.Picture(piece, top, .66f + .4f * h, .36f * Sin(a), 1);
                    break;
                case ContactStroke.Gaze:
                    // 上下睑分别收放，虹膜沿着同一条落脚线追视。
                    var eye = at + up * 1.11f;
                    for (int j = 0; j < 5; j++)
                    {
                        float a0 = (i + j * .2f) / count * 2 * PI;
                        float a1 = a0 + 2 * PI / (count * 5);
                        float aperture = .13f + .28f * spring;
                        Vector2 Lid(float v) => new(Cos(v) * r * .81f, Sin(v) * (.65f + .35f * Abs(Sin(v))) * r * aperture);
                        var edge = eye + Lid(a0);
                        var next = eye + Lid(a1);
                        l.Part(.03f);
                        l.Face(eye, edge, next, Sin(a0) < 0 ? c.Base : c.Edge, .84f);
                        Shank(edge, next, .14f);
                    }
                    if (i == count - 1)
                    {
                        l.Part(-.31f);
                        l.Picture(piece, eye + right * (.21f * Sin(t * 6)), 1.78f * spring + .52f, .06f * Sin(6 * t), 1);
                    }
                    break;
                case ContactStroke.Fork:
                case ContactStroke.Shower:
                    float fall = stroke == ContactStroke.Fork ? 1 - open : 1 - Repeat(t * 1.8f + q, 1);
                    var land = i == 0 ? at : at + ray * (r * q);
                    var start = land + up * (fall * 5 + .34f) + right * (q * fall);
                    if (stroke == ContactStroke.Fork)
                    {
                        var bend = Vector2.Lerp(start, land, .56f) + right * (.73f * Sin(i + Floor(t * 15)));
                        Shank(start, bend, .15f); Shank(bend, land, .14f);
                    }
                    else l.Line(start + up * .73f, start, .095f, c.Lit, .88f);
                    l.Picture(piece, start, .42f + .27f * q, 0, .9f);
                    l.Spot(land, .33f, c.Core, (1 - fall) * .9f, true, .48f);
                    break;
                case ContactStroke.Rift:
                case ContactStroke.Crush:
                    var crack = Vector2.Lerp(at, ground, .62f) + p.Y * (.33f * Sin(angle * 4));
                    Shank(at, crack, .17f, true); Shank(crack, ground, .12f, true);
                    l.Spot(ground, .47f, c.Edge, .53f, true, .48f);
                    l.Picture(piece, ground + up * (h * (stroke == ContactStroke.Crush ? 1.72f : .8f)),
                        .47f + .54f * q, angle + t * 3, 1, back);
                    break;
                case ContactStroke.Dive:
                case ContactStroke.Toss:
                case ContactStroke.Mist:
                case ContactStroke.Flare:
                case ContactStroke.Scatter:
                    float height = stroke == ContactStroke.Dive ? 2.3f * (1 - open) :
                        stroke == ContactStroke.Mist ? q + 1.27f * age :
                        stroke == ContactStroke.Flare ? age * 2.5f : h * 1.48f;
                    if (stroke == ContactStroke.Dive) ground = at + ray * ((1 - open) * 1.6f);
                    if (stroke == ContactStroke.Toss) ground = at + p.Y * lane * .74f;
                    var crown = ground + up * (height + .21f);
                    if (stroke == ContactStroke.Mist)
                    {
                        l.Spot(crown, .93f * spring, c.Base, .44f, back, .6f);
                        l.Spot(crown + up * .17f, .66f * spring, c.Mid, .38f, back, .56f);
                    }
                    else l.Spot(ground, .33f, c.Edge, .36f, true, .54f);
                    l.Picture(piece, crown, .58f + .49f * spring, lane * .45f + Sin(t * 5 + i) * .65f, .9f, back);
                    break;
            }
        }
        l.FadeFrom(initial, fade);
    }
}
