using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Core.Visuals.Forms.FormPalette;

namespace Cultiway.Content.Visuals.Nature;

/// <summary>移动阵器的机架、机芯和可换作业端。</summary>
internal sealed partial class NaturalModel
{
    /// <summary>沿用旧傀儡图集的铜壳和眼灯色阶。</summary>
    private static readonly Color32[] WorkerBronze = Ramp(0x171625, 0x45242a, 0x835038, 0xc38b49, 0xf3c97e, 0xfff3ae);
    private static readonly Color32[] WorkerLight = Ramp(0x0d9ab6, 0x55eefa, 0xcbffff, 0xffffff);

    /// <summary>以腰轴为装配原点，按同一时相放置底盘、胸芯、双臂和背架。</summary>
    /// <param name="chassis">依次为双足、多足、悬浮。</param>
    /// <param name="left">左臂作业端，零为空腕。</param>
    /// <param name="right">右臂作业端，编号同左臂。</param>
    /// <param name="back">背架作业端，零为空架。</param>
    /// <param name="bodyPaint">机壳的三十二级色阶。</param>
    /// <param name="corePaint">矿晶的三十二级色阶。</param>
    /// <param name="phase">零到一为一轮动作。</param>
    /// <param name="small">小图简化曲面与压边。</param>
    /// <param name="distant">远景进一步减少曲面采样。</param>
    /// <param name="insert">可取回晶体或角材的真实构造。</param>
    internal NaturalModel(int chassis, int left, int right, int back, Color32[] bodyPaint, Color32[] corePaint,
        float phase, bool small, bool distant = false, int insert = 0)
    {
        this.small = small;
        this.distant = distant;
        if (bodyPaint is not { Length: >= 32 }) bodyPaint = WorkerBronze;
        if (corePaint is not { Length: >= 32 }) corePaint = Emerald;
        float angle = Tau * Repeat(phase, 1f);
        float swing = Sin(angle);
        float stroke = .5f - .5f * Cos(angle);
        float height = chassis switch
        {
            1 => 1.49f + .04f * swing * swing,
            2 => 1.94f + .09f * swing,
            _ => 1.7f + .07f * swing * swing
        };
        var waist = Vector3.up * height;
        WorkerBase(waist, chassis, angle, bodyPaint);
        WorkerBody(waist, swing, bodyPaint, corePaint, insert);
        WorkerArm(waist, -1, left, swing, stroke, bodyPaint);
        WorkerArm(waist, 1, right, swing, stroke, bodyPaint);
        WorkerRack(waist, back, stroke, bodyPaint);
        Fit(12f, -18f);
    }

    /// <summary>以左右、上下、前后三个半径控制鼓起的甲片和轴套。</summary>
    private void WorkerShell(Vector3 origin, float width, float height, float depth, Color32[] paint,
        Pattern pattern = Pattern.Plain)
    {
        int slices = width > .4f ? (small ? 10 : 20) : (small ? 6 : 12);
        Surface(slices, slices / 2, (around, along) =>
        {
            float latitude = (along - .5f) * PI * .99f;
            float belt = Cos(latitude);
            return origin + new Vector3(width * belt * Sin(Tau * around), height * Sin(latitude),
                depth * belt * Cos(Tau * around));
        }, paint, pattern);
    }

    /// <summary>立环环绕胸芯或背架，平环箍住冠檐和容器口。</summary>
    private void WorkerRing(Vector3 origin, float radius, float thickness, Color32[] paint, bool upright = false)
    {
        var normal = upright ? Vector3.forward : Vector3.up;
        var tangent = upright ? Vector3.up : Vector3.back;
        Surface(small ? 12 : 28, small ? 4 : 6, (around, section) =>
        {
            var radial = Vector3.right * Cos(Tau * around) + tangent * Sin(Tau * around);
            return origin + radial * (radius + thickness * Cos(Tau * section)) + normal * (thickness * Sin(Tau * section));
        }, paint);
    }

    /// <summary>沿弧线排布双面折脊，前面两侧嵌金，背面收成暗棱。</summary>
    private void WorkerPlume(Vector3 root, Vector3 span, Vector3 bend, float width, Color32[] paint)
    {
        var across = Vector3.Cross(Vector3.forward, span).normalized;
        int steps = distant ? 2 : small ? 3 : 6;
        var previous = root;
        var edge = across * (width * .38f);
        var ridge = Vector3.forward * (width * .25f);
        for (int step = 1; step <= steps; step++)
        {
            float along = step / (float)steps;
            float arch = Sin(PI * along);
            var next = root + span * along + bend * arch;
            var nextEdge = across * (width * (.38f * (1 - along) + .79f * arch + .018f));
            var nextRidge = Vector3.forward * (width * (.25f * (1 - along) + .14f * arch + .01f));
            for (int side = -1; side <= 1; side += 2)
            {
                var outer = previous + side * edge;
                var tip = next + side * nextEdge;
                var front = previous + ridge;
                var crest = next + nextRidge;
                var rear = previous - ridge;
                var underside = next - nextRidge;
                if (side < 0)
                {
                    (front, crest) = (crest, front);
                    (outer, tip) = (tip, outer);
                    (rear, underside) = (underside, rear);
                }
                if (distant)
                    Panel(front, crest, tip, paint, Pattern.Petal, outer);
                else
                {
                    var inner = Vector3.Lerp(front, outer, .8f);
                    var end = Vector3.Lerp(crest, tip, .8f);
                    Panel(front, crest, end, paint, Pattern.Petal, inner);
                    Panel(inner, end, tip, Gold, Pattern.Plain, outer);
                }
                Panel(outer, tip, underside, paint, Pattern.Plain, rear);
            }
            previous = next;
            edge = nextEdge;
            ridge = nextRidge;
        }
    }

    /// <summary>双足交替踏地，六足分两组三点支撑，浮托下的成对玉翎随腰轴起伏。</summary>
    private void WorkerBase(Vector3 waist, int chassis, float angle, Color32[] paint)
    {
        part = 1;
        separation = Vector3.down * .56f;
        var axle = waist + Vector3.down * .77f;
        WorkerShell(axle, .55f, .25f, .46f, paint, Pattern.Fruit);
        WorkerRing(axle, .49f, .051f, Gold);
        for (int side = -1; side <= 1; side += 2)
        {
            if (chassis == 2)
            {
                for (int feather = 0; feather < 3; feather++)
                {
                    var root = axle + new Vector3(side * (.17f + .14f * feather), 0, .13f - .13f * feather);
                    var span = new Vector3(side * (.09f + .05f * Sin(angle)), -.91f + .2f * feather, -.09f);
                    WorkerPlume(root, span, new Vector3(.076f * side, 0, .07f * Cos(angle + feather)),
                        .112f, feather == 1 ? Gold : Emerald);
                }
                continue;
            }
            int rows = chassis == 1 ? 3 : 1;
            for (int row = 0; row < rows; row++)
            {
                int group = row == 1 ? -side : side;
                float lift = Max(0, group * Sin(angle));
                float stride = group * Cos(angle);
                float lane = row - (rows - 1) * .5f;
                var hip = axle + new Vector3(side * .31f, 0, lane * .23f);
                var knee = chassis == 1
                    ? axle + new Vector3(side * (.94f - .17f * Abs(lane)), .13f + .1f * lift, .51f * lane + .09f * stride)
                    : axle + new Vector3(side * .39f, -.34f + .13f * lift, .12f + .14f * stride);
                var foot = chassis == 1
                    ? new Vector3(side * (1.15f - .21f * Abs(lane)), .09f + .13f * lift, .68f * lane + .16f * stride)
                    : new Vector3(side * .37f, .14f + .22f * lift, .32f * stride);
                float size = chassis == 1 ? .09f : .14f;
                Stem(hip, knee, size, Ink);
                Stem(knee, foot, size * .72f, Gold);
                Stem(knee, Vector3.Lerp(knee, foot, .68f), size, paint);
                WorkerShell(knee, size * 1.4f, size * 1.4f, size * 1.4f, paint);
                WorkerShell(foot + Vector3.forward * size * .54f, size * 1.54f, size, size * 2.1f, Ink);
                if (!distant)
                {
                    WorkerShell(knee + Vector3.forward * size, size * .83f, size * .83f, size * .6f, Emerald);
                    WorkerShell(foot + Vector3.forward * size, size * 1.43f, size * .86f, size * 1.7f, paint);
                }
            }
        }
    }

    /// <summary>覆面、挑眉和两枚冠角沿用守山机架的比例，胸前的矿晶独立拆出。</summary>
    private void WorkerBody(Vector3 waist, float swing, Color32[] paint, Color32[] crystal, int insert)
    {
        part = 2;
        separation = Vector3.up * .14f;
        var head = waist + new Vector3(0, .68f + .026f * swing, .12f);
        WorkerShell(waist + Vector3.down * .25f, .68f, .77f, .56f, Ink);
        WorkerShell(head, .72f, .54f, .61f, paint);
        WorkerShell(head + Vector3.forward * .21f, .64f, .41f, .49f, Ink);
        WorkerRing(head + Vector3.up * .17f, .62f, .063f, Gold);
        for (int side = -1; side <= 1; side += 2)
        {
            var brow = head + new Vector3(side * .135f, 0, .7f);
            WorkerPlume(brow, new Vector3(side * .35f, .128f, -.146f),
                new Vector3(0, .014f, .015f), .074f, WorkerLight);
            var horn = head + new Vector3(side * .44f, .29f, -.09f);
            WorkerPlume(horn, new Vector3(side * .32f, .64f, -.2f),
                new Vector3(.05f * side, -.065f, 0), .102f, Gold);
        }
        WorkerShell(head + new Vector3(0, -.14f, .7f), .095f, .143f, .105f, Gold);
        var socket = waist + new Vector3(0, -.19f, .55f);
        WorkerShell(socket, .47f, .47f, .14f, paint);
        WorkerRing(socket + Vector3.forward * .043f, .405f, .078f, Gold, true);
        part = 3;
        separation = Vector3.forward * .64f;
        var heart = socket + Vector3.forward * (.122f + .031f * swing);
        if (Insert(insert, heart + Vector3.forward * .09f, .76f)) return;
        WorkerShell(heart, .332f, .332f, .316f, crystal, Pattern.Fruit);
        WorkerShell(heart + Vector3.forward * .29f, .123f, .136f, .073f, WorkerLight);
        if (!small && !distant)
        {
            Surface(48, 1, (around, across) =>
            {
                float latitude = .24f * Sin(6 * Tau * around) + .105f * (across - .5f);
                return heart + Radial(Tau * around, .337f * Cos(latitude), .337f * Sin(latitude));
            }, Gold);
        }
    }

    /// <summary>肩羽绕同一根轴开合，伸腕时露出肘甲内的金杆。</summary>
    private void WorkerArm(Vector3 waist, int side, int tool, float swing, float stroke, Color32[] paint)
    {
        part = side < 0 ? 4 : 5;
        separation = new Vector3(side * .55f, 0, .18f);
        var shoulder = waist + new Vector3(side * .74f, .07f, .04f);
        WorkerShell(shoulder, .31f, .34f, .37f, paint);
        WorkerShell(shoulder + Vector3.forward * .33f, .17f, .17f, .088f, Emerald);
        for (int feather = 0; feather < 5; feather++)
        {
            float tilt = .6f - .32f * feather + .11f * swing;
            var root = shoulder + new Vector3(0, .14f, -.14f + .059f * feather);
            var span = new Vector3(side * Cos(tilt), Sin(tilt), 0) * (1.21f - .05f * feather);
            span += new Vector3(0, -.51f, -.28f);
            WorkerPlume(root, span, Vector3.up * .126f, .155f, feather % 2 == 0 ? paint : Emerald);
        }

        float reach = tool == 0 ? 0 : stroke;
        var elbow = shoulder + new Vector3(side * .26f, -.36f + .08f * side * swing, .39f);
        var wrist = waist + new Vector3(side * (1.12f + .08f * reach),
            -.39f - .2f * reach + .062f * side * swing, .8f + .31f * reach);
        if (tool == 1) wrist.y += Max(0, 1.66f - waist.y);
        Stem(shoulder, elbow, .126f, Ink);
        WorkerShell(elbow, .16f, .16f, .16f, paint);
        Stem(elbow, wrist, .081f, Gold);
        var sleeve = elbow + (wrist - elbow).normalized * .29f;
        Stem(elbow, sleeve, .115f, paint);
        if (!distant) WorkerShell(sleeve, .121f, .121f, .121f, Ink);
        WorkerShell(wrist, .174f, .174f, .174f, Gold);
        var joint = tool == 6 ? wrist + Vector3.up * .13f : wrist + new Vector3(side * .1f, -.136f, .096f);
        WorkerShell(joint, .129f, .129f, .129f, Ink);
        if (tool == 0) return;
        var pivot = tool switch
        {
            4 => joint + new Vector3(0, .08f, .59f),
            6 => wrist + Vector3.up * .31f,
            _ => joint + new Vector3(0, -.055f, .16f)
        };
        WorkerTool(tool, joint, pivot, side, Vector3.forward, reach, paint);
    }

    /// <summary>背环由两根斜梁托住，背部工具沿向后的插销装配。</summary>
    private void WorkerRack(Vector3 waist, int tool, float stroke, Color32[] paint)
    {
        part = 6;
        separation = Vector3.back * .63f;
        var hub = waist + new Vector3(0, .29f, -.62f);
        WorkerRing(hub, 1.08f, .06f, Gold, true);
        for (int side = -1; side <= 1; side += 2)
        {
            var end = hub + new Vector3(side * .936f, -.54f, 0);
            Stem(hub, end, .053f, paint);
            Stem(waist + new Vector3(side * .41f, -.25f, -.23f), end, .065f, Ink);
            WorkerShell(end, .104f, .104f, .104f, Gold);
        }
        Stem(waist, hub, .19f, Ink);
        WorkerShell(hub, .33f, .36f, .17f, paint, Pattern.Fruit);
        WorkerShell(hub + Vector3.back * .145f, .19f, .19f, .095f, Ink);
        if (tool == 0) return;
        var pivot = hub + Vector3.back * (tool == 4 ? .84f : .61f);
        WorkerTool(tool, hub, pivot, 1, Vector3.back, stroke, paint);
    }

    /// <summary>腕部和背部共用作业端，正反两面的扣件均朝机身外侧。</summary>
    private void WorkerTool(int tool, Vector3 joint, Vector3 pivot, int side, Vector3 outward, float stroke, Color32[] paint)
    {
        var pin = tool switch
        {
            3 => pivot - Vector3.up * .27f,
            4 => pivot - Vector3.up * .12f - outward * .452f,
            6 => pivot - Vector3.up * .127f,
            _ => pivot
        };
        Stem(joint, pin, .091f, Gold);
        switch (tool)
        {
            case 1:
                WorkerDrill(pivot, side, outward, stroke);
                break;
            case 2:
            case 5:
                WorkerPincers(pivot, outward, stroke, tool == 5);
                break;
            case 3:
                WorkerFurnace(pivot, outward, stroke, paint);
                break;
            case 4:
                WorkerBasket(pivot, outward, paint);
                break;
            case 6:
                WorkerSeat(pivot, paint);
                break;
        }
    }

    /// <summary>偏置的钻头向内收尖，螺棱随进给转动，三道金箍逐级缩小。</summary>
    private void WorkerDrill(Vector3 pivot, int side, Vector3 outward, float stroke)
    {
        var chuck = pivot + Vector3.right * (.29f * side) + outward * .08f;
        var tip = pivot + new Vector3(-.09f * side, -.73f - .1f * stroke, 0) + outward * .16f;
        Stem(pivot, chuck, .13f, Ink);
        WorkerShell(chuck, .268f, .126f, .268f, Ink);
        var axis = (tip - chuck).normalized;
        var radial = Vector3.Cross(axis, outward).normalized;
        var tangent = Vector3.Cross(axis, radial);
        Surface(small ? 8 : 24, small ? 4 : 12, (around, along) =>
        {
            float turn = Tau * around;
            float flute = Cos(4 * turn + Tau * (1.5f * along - stroke));
            float radius = (.263f + .033f * flute) * (1 - along) + .012f;
            return Vector3.Lerp(chuck, tip, along) + radius * (radial * Cos(turn) + tangent * Sin(turn));
        }, Silver, Pattern.Prism);
        for (int band = 0; band < 3; band++)
        {
            float width = .285f - .055f * band;
            WorkerShell(Vector3.Lerp(chuck, tip, .18f * band), width, .054f, width, Gold);
        }
    }

    /// <summary>采集爪靠细尖合拢，接合钳以两块平砧相对压合。</summary>
    private void WorkerPincers(Vector3 pivot, Vector3 outward, float stroke, bool joining)
    {
        var paint = joining ? Emerald : Leaves[1];
        WorkerShell(pivot, .236f, .112f, .117f, WorkerBronze);
        if (!joining)
        {
            WorkerShell(pivot + Vector3.down * .19f, .115f, .217f, .119f, paint, Pattern.Fruit);
            WorkerShell(pivot + Vector3.down * .18f + outward * .1f, .063f, .08f, .052f, WorkerLight);
        }
        for (int finger = -1; finger <= 1; finger += 2)
        {
            var root = pivot + Vector3.right * (finger * .169f);
            float gap = (joining ? .106f : .033f) + .17f * (1 - stroke);
            var tip = pivot + new Vector3(finger * gap, joining ? -.53f : -.64f, 0) + outward * .14f;
            WorkerShell(root, .1f, .1f, .1f, Gold);
            WorkerPlume(root, tip - root, Vector3.right * (.166f * finger), joining ? .121f : .082f, paint);
            if (joining)
            {
                WorkerShell(tip, .1f, .134f, .121f, WorkerBronze);
                var pad = tip - Vector3.right * (finger * .081f);
                WorkerShell(pad, .024f, .103f, .098f, Amber);
            }
        }
    }

    /// <summary>炉盖抬起露出内膛，金肋从炉肩接到顶盖下的风口。</summary>
    private void WorkerFurnace(Vector3 pivot, Vector3 outward, float stroke, Color32[] paint)
    {
        var bowl = pivot + Vector3.down * .31f;
        WorkerShell(bowl, .315f, .336f, .315f, Ruby, Pattern.Fruit);
        WorkerRing(bowl + Vector3.down * .15f, .28f, .035f, Gold);
        var vent = bowl + Vector3.up * .168f;
        WorkerShell(vent, .249f, .174f, .249f, Amber);
        var lid = vent + Vector3.up * (.046f + .138f * stroke);
        WorkerShell(lid, .322f, .106f, .322f, paint);
        WorkerRing(lid, .302f, .033f, Gold);
        WorkerShell(lid + Vector3.up * .098f, .074f, .085f, .074f, Gold);
        for (int side = -1; side <= 1; side += 2)
        {
            var offset = Vector3.right * (.218f * side) + outward * .12f;
            Stem(vent + offset, lid + offset, .028f, Gold);
        }
        WorkerShell(bowl + outward * .282f, .148f, .139f, .063f, Ink);
        WorkerShell(bowl + outward * .33f, .098f, .087f, .042f, Amber);
    }

    /// <summary>外壁、内衬和篮底围出空腔，双箍与玉扣沿用旧货篮的配色。</summary>
    private void WorkerBasket(Vector3 pivot, Vector3 outward, Color32[] paint)
    {
        var bottom = pivot + Vector3.down * .626f;
        var rim = pivot + Vector3.up * .093f;
        int slices = small ? 12 : 32;
        Vector3 Wall(float around, float height, float inset)
        {
            float radius = .318f + .151f * height + .05f * Sin(PI * height) - inset;
            return Vector3.Lerp(bottom, rim, height) + Radial(Tau * around, radius, 0);
        }
        Surface(slices, small ? 3 : 6, (around, height) => Wall(around, height, 0), paint, Pattern.Fruit);
        Surface(slices, small ? 3 : 6, (around, height) => Wall(1 - around, height, .049f), Ink);
        WorkerShell(bottom, .337f, .081f, .337f, WorkerBronze);
        WorkerRing(bottom + Vector3.up * .147f, .381f, .039f, Gold);
        WorkerRing(rim, .445f, .048f, Gold);
        var latch = pivot + outward * .47f + Vector3.down * .135f;
        WorkerShell(latch, .132f, .151f, .072f, Gold);
        WorkerShell(latch + outward * .043f, .092f, .112f, .064f, Emerald);
    }

    /// <summary>法宝座的承面中心为插销原点，三枚玉托围住空位。</summary>
    private void WorkerSeat(Vector3 pivot, Color32[] paint)
    {
        var basePoint = pivot + Vector3.down * .127f;
        WorkerShell(basePoint, .357f, .123f, .357f, paint, Pattern.Fruit);
        WorkerRing(basePoint + Vector3.up * .051f, .342f, .042f, Gold);
        int sides = distant ? 6 : small ? 9 : 18;
        var drop = Vector3.down * .063f;
        for (int face = 0; face < sides; face++)
        {
            var start = pivot + Radial(Tau * face / sides, .276f, 0);
            var end = pivot + Radial(Tau * (face + 1) / sides, .276f, 0);
            Panel(pivot, start, end, Ink, Pattern.Plain);
            Panel(start + drop, end + drop, end, Gold, Pattern.Plain, start);
        }
        for (int index = 0; index < 3; index++)
        {
            float angle = Tau * index / 3;
            var root = pivot + Radial(angle, .304f, -.07f);
            var tip = pivot + Radial(angle, .344f, .114f);
            Stem(root, tip, .048f, Gold);
            WorkerShell(tip, .065f, .084f, .065f, Emerald);
        }
    }
}
