using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Core.Visuals.Forms.FormPalette;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>沿用蛟龙原画的霜色鬃毛和暖白腹甲。</summary>
    private static readonly Color32[] DragonFrost = Ramp(0x11355c, 0x1a759a, 0x49bdd1, 0x9ff0e8, 0xdcfef7, 0xffffee);
    private static readonly Color32[] DragonIvory = Ramp(0x342539, 0x805549, 0xd29967, 0xf7d394, 0xfff2bb, 0xfffbe3);

    /// <summary>按同一只蛟龙的生长点生成全身、取下的角冠或折出的角材。</summary>
    /// <param name="seed">个体外观种子，取材时沿用原值。</param>
    /// <param name="rank">雷角等阶，零阶本体无角。</param>
    /// <param name="damage">依次为左角、右角、鳞甲、左翼、右翼、有翼和仅取断段。</param>
    /// <param name="detached">只展示剩余角冠。</param>
    /// <param name="small">降低小图曲面密度。</param>
    /// <param name="distant">沿用远景采样。</param>
    /// <param name="bend">当地姿态对脊线的侧向舒展，零保持原有观察姿态。</param>
    internal NaturalModel(int seed, int rank, int damage, bool detached, bool small, bool distant = false, float bend = 0)
    {
        flex = bend;
        this.small = small;
        this.distant = distant;
        bool fragment = (damage & 64) != 0;
        bool whole = !detached && !fragment;
        if (whole)
        {
            part = 6;
            DragonHead(DragonPath(0));
            DragonLimbs();
            DragonBody(seed, (damage & 4) != 0);
            if ((damage & 32) != 0)
            {
                DragonWing(-1, (damage & 8) != 0);
                DragonWing(1, (damage & 16) != 0);
            }
        }
        if (rank > 0 || !whole)
        {
            int sides = damage & 3;
            if (fragment && sides == 0) sides = 1;
            for (int number = 1; number <= 2; number++)
            {
                bool broken = (sides & number) != 0;
                if (fragment && !broken) continue;
                part = number;
                int side = number == 1 ? -1 : 1;
                var root = whole ? DragonPath(0) + new Vector3(-.11f, .29f, .21f * side) :
                    new Vector3(0, 0, fragment && sides != 3 ? 0 : .21f * side);
                separation = whole ? new Vector3(0, .34f, .22f * side) : Vector3.forward * (.32f * side);
                DragonHorn(root, seed, Clamp(rank, 1, 5), side, broken, fragment);
            }
        }
        Fit(12f, -18f);
    }

    /// <summary>按位置独立取样，左右共用大形，各自的偏差不受生长、折损和采样密度影响。</summary>
    private static float DragonVariation(int seed, int site)
    {
        unchecked
        {
            uint value = (uint)seed ^ (uint)site * 0x9e3779b9u;
            value = (value ^ value >> 16) * 0x7feb352du;
            value = (value ^ value >> 15) * 0x846ca68bu;
            return ((value ^ value >> 16) & 65535) / 32767.5f - 1;
        }
    }

    /// <summary>角干逐节向上延伸。第一处分叉以下留出固定断点，两段共用同一圈凹凸边缘。</summary>
    private void DragonHorn(Vector3 root, int seed, int rank, int side, bool broken, bool fragment)
    {
        const float cut = .17f;
        float Shape(int site) => DragonVariation(seed, site) + .22f * DragonVariation(seed, site + 50 * side);
        float lean = .31f + .09f * Shape(1), bow = .087f + .044f * Shape(2);
        float spread = .11f + .055f * Shape(3), height = .90f + .085f * Shape(4);
        float twist = PI * Shape(5);
        Vector3 StemPoint(float along) => new(lean * along + bow * Sin(4 * along), height * along,
            side * (spread * along + .028f * Sin(9 * along)));
        if (fragment) root -= StemPoint(cut);
        Vector3 Trunk(float along) => root + StemPoint(along);
        float Girth(float along) => .101f * Pow(1 - along / 1.4f, .9f);
        var paint = HornRamp(rank);
        int columns = small ? 8 : 16;

        Vector3 Skin(float around, float along, float taper = 1)
        {
            var axis = (StemPoint(along + .001f) - StemPoint(along - .001f)).normalized;
            var right = Vector3.Cross(axis, Vector3.forward).normalized;
            float angle = around * Tau + twist + 2.4f * along + .13f * Sin(24 * along);
            var radial = right * Cos(angle) + Vector3.Cross(axis, right) * Sin(angle);
            float ridges = 1 + .052f * Cos(76 * along) + .048f * Cos(7 * angle + 4 * along);
            float split = Max(0, 1 - Abs(along - cut) / .045f);
            float edge = .012f * Sin(5 * angle) + .008f * Cos(3 * angle + twist);
            return Trunk(along) + radial * (Girth(along) * ridges * taper) + axis * (edge * split);
        }

        void Section(float start, float end, int rows, Color32[] color, float taper = 1)
        {
            Surface(columns, rows, (around, length) => Skin(around, Lerp(start, end, length), Lerp(1, taper, length)), color);
            if (small || color != paint || taper < 1) return;
            for (int stripe = 0; stripe < 2; stripe++)
            {
                float offset = .5f * stripe;
                Surface(3, rows, (across, length) =>
                {
                    float along = Lerp(start, end, length);
                    var point = Skin(offset + (across - .5f) * .034f, along);
                    return point + (point - Trunk(along)) * .03f;
                }, Gold);
            }
        }

        void CrossSection(float along, bool bottom)
        {
            int count = distant ? columns / 2 : columns;
            var middle = Trunk(along);
            for (int index = 0; index < count; index++)
            {
                var first = Skin((bottom ? index + 1 : index) / (float)count, along);
                var last = Skin((bottom ? index : index + 1) / (float)count, along);
                var inner = Vector3.Lerp(middle, first, .78f);
                var next = Vector3.Lerp(middle, last, .78f);
                Panel(first, last, next, DragonIvory, Pattern.Plain, inner);
                Panel(inner, next, middle, Ink, Pattern.Stone);
            }
        }

        if (!fragment)
        {
            CrossSection(0, true);
            Section(0, .035f, 1, Gold);
            Section(.035f, .092f, 2, Ink);
            Section(.092f, .116f, 1, Gold);
            Section(.116f, cut, 2, paint);
        }
        if (broken) CrossSection(cut, fragment);
        if (broken && !fragment) return;

        float start = cut;
        for (int stage = 1; stage <= rank; stage++)
        {
            float end = stage switch { 1 => .46f, 2 => .68f, 3 => .86f, 4 => 1.02f, _ => 1.16f };
            Section(start, end, small ? 3 : 8, paint);
            float joint = Lerp(start, end, .37f + .11f * Shape(6 + stage));
            var anchor = Trunk(joint);
            float direction = stage is 1 or 4 ? -1 : 1;
            float reach = (.30f - .025f * stage) * (1 + .31f * Shape(12 + stage));
            float rise = .39f - .038f * stage + .075f * Shape(18 + stage);
            float depth = side * (.066f + .095f * Shape(24 + stage));
            Vector3 Branch(float length) => anchor + new Vector3(
                direction * reach * (Sin(1.56f * length) + .1f * Sin(5 * length)),
                rise * length * (.49f + .51f * length), length * (depth + .046f * Sin(3 * length + stage)));
            float width = Girth(joint) * .61f;
            DragonTube(length => Branch(.81f * length), width, .29f * width, small ? 4 : 9, paint);
            DragonTip(Branch(1));
            start = end;
        }
        Section(start, start + .11f, small ? 2 : 4, paint, .43f);
        DragonTip(Trunk(start + .16f));
    }

    /// <summary>直接从角干或分枝最后一圈的实际顶点收拢到金尖。</summary>
    private void DragonTip(Vector3 tip)
    {
        for (int edge = vertices.Count - 1; vertices[edge].Uv.x > 0; edge--)
            Panel(vertices[edge - 1].Position, vertices[edge].Position, tip, Gold, Pattern.Tip);
    }

    /// <summary>沿弧线逐圈放置截面，上一圈的侧向决定下一圈的朝向。</summary>
    private void DragonTube(Func<float, Vector3> path, float width, float tip, int steps, Color32[] paint)
    {
        var lateral = Vector3.forward;
        Vector3 centerPoint = default, right = default;
        float thickness = 0;
        Surface(small ? 5 : 8, steps, (around, length) =>
        {
            if (around == 0)
            {
                centerPoint = path(length);
                var axis = (path(Min(1, length + .002f)) - path(Max(0, length - .002f))).normalized;
                right = Vector3.Cross(axis, lateral).normalized;
                lateral = Vector3.Cross(right, axis);
                thickness = Lerp(width, tip, length);
            }
            return centerPoint + thickness * (right * Cos(Tau * around) - lateral * Sin(Tau * around));
        }, paint);
    }

    /// <summary>从头至尾沿用蛟龙图集的盘身控制点。</summary>
    private static readonly Vector3[] DragonSpine =
    [
        new(.02f, .87f, .58f), new(.69f, 1.04f, .37f), new(1.29f, .82f, .12f),
        new(1.36f, .38f, -.12f), new(.83f, .04f, -.27f), new(-.36f, -.12f, -.29f),
        new(-1.12f, -.45f, -.06f), new(-1.26f, -.91f, .22f), new(-.52f, -1.27f, .34f),
        new(.52f, -1.34f, .33f), new(1.36f, -1.13f, .09f), new(1.74f, -.83f, -.29f),
        new(1.79f, -.57f, -.63f)
    ];

    /// <summary>相邻节之间平滑插值，肢体和鳞列都在同一条脊线上定位。</summary>
    private Vector3 DragonPath(float along) => Spine(along, flex);

    /// <summary>躯干、肢体和鳞列共用的脊线形变。</summary>
    private readonly float flex;
    private static Vector3 Spine(float along, float bend)
    {
        float position = along * (DragonSpine.Length - 1);
        int index = FloorToInt(position);
        float step = position - index;
        Vector3 Joint(int offset) => DragonSpine[Clamp(index + offset, 0, DragonSpine.Length - 1)];
        var before = Joint(-1);
        var current = Joint(0);
        var next = Joint(1);
        var after = Joint(2);
        return new Vector3(.32f * Sin(10 * along + 1.1f), .12f * Cos(9 * along), .24f * Sin(5 * along)) * bend + current + .5f * step * (next - before + step * (2 * before - 5 * current + 4 * next - after +
            step * (3 * (current - next) + after - before))) +
            new Vector3(.083f * Sin(10 * along), (.05f + .135f * along) * Sin(11 * along), .12f * Sin(9 * along));
    }

    /// <summary>沿身躯转弯的截面，零角指向背鳍，半圈处为腹线。</summary>
    private readonly struct DragonRing
    {
        internal readonly Vector3 Point;
        internal readonly Vector3 Axis;
        internal readonly Vector3 Back;
        private readonly Vector3 flank;
        private readonly float width;

        internal DragonRing(float along, float bend)
        {
            Point = Spine(along, bend);
            Axis = (Spine(Min(1, along + .002f), bend) - Spine(Max(0, along - .002f), bend)).normalized;
            Back = new Vector3(-Axis.y, Axis.x, 0).normalized;
            flank = Vector3.Cross(Axis, Back);
            width = .336f * Pow(Max(0, 1 - along * along), .72f) + .015f;
        }

        internal Vector3 At(float angle, float scale = 1) =>
            Point + width * scale * (Back * Cos(angle) + flank * Sin(angle));
    }

    /// <summary>先铺皮肤和腹节，再叠加错开的甲片、背鳍与尾穗。鳞伤只掀去伤处的甲片。</summary>
    private void DragonBody(int seed, bool wounded)
    {
        int rows = distant ? 18 : small ? 28 : 48;
        int bands = distant ? 7 : small ? 9 : 13;
        var ring = new DragonRing(0, flex);
        Surface(small ? 16 : 28, rows * (distant ? 4 : 2), (around, along) =>
        {
            if (around == 0) ring = new DragonRing(along, flex);
            return ring.At(Tau * around, .962f);
        }, Leaves[0]);
        part = 3;
        float wound = .412f + .024f * DragonVariation(seed, 41);
        float bandWidth = 5.12f / bands;
        for (int row = 0; row < rows; row++)
        {
            float along = row / (float)rows;
            var start = new DragonRing(along, flex);
            var middle = new DragonRing((row + .52f) / rows, flex);
            var end = new DragonRing((row + 1f) / rows, flex);
            for (int strip = -3; strip < 3; strip++)
            {
                float angle = PI + strip * .21f;
                var paint = strip is -3 or 2 ? Gold : DragonIvory;
                Panel(start.At(angle), start.At(angle + .21f), middle.At(angle + .21f, 1.055f),
                    paint, Pattern.Plain, middle.At(angle, 1.055f));
                Panel(middle.At(angle, 1.055f), middle.At(angle + .21f, 1.055f), end.At(angle + .21f),
                    paint, Pattern.Stone, end.At(angle));
            }
            if (row == 0 || row == rows - 1) continue;
            var overlap = new DragonRing((row + 1.27f) / rows, flex);
            for (int band = 0; band < bands; band++)
            {
                float angle = (band - (bands - 1) * .5f + (row % 2 == 0 ? .25f : -.25f)) * bandWidth;
                float distance = Abs(along + .5f / rows - wound) / .052f + Abs(angle - 1.54f) / .88f;
                bool missing = wounded && distance < 1;
                var paint = missing ? (distance < .62f ? Ruby : Wood) : (row + band) % 4 == 0 ? Leaves[0] : Emerald;
                var root = start.At(angle, .98f);
                var raised = middle.At(angle, missing ? .99f : 1.105f);
                var tip = missing ? end.At(angle, .98f) : overlap.At(angle, 1.048f);
                var left = middle.At(angle - bandWidth * .59f, 1.012f);
                var right = middle.At(angle + bandWidth * .59f, 1.012f);
                Panel(right, tip, raised, paint, Pattern.Prism, root);
                Panel(left, root, raised, paint, Pattern.Plain, tip);
            }
        }
        separation = Vector3.up * .16f;
        for (int index = 1; index <= 40; index += distant ? 3 : small ? 2 : 1)
        {
            float along = index / 41f;
            var spine = new DragonRing(along, flex);
            var basePoint = spine.At(0, .84f);
            float height = .1f + .22f * (1 - along) + .07f * Sin(index * 5);
            DragonTube(length => basePoint + spine.Back * (height * length) + spine.Axis * (.26f * length * length),
                .088f * (1 - .46f * along), .003f, small ? 2 : 5, index % 3 == 0 ? Gold : DragonFrost);
        }
        separation = Vector3.zero;
        var tail = DragonPath(1);
        for (int plume = -3; plume <= 3; plume++)
        {
            DragonTube(length => tail + length * new Vector3(.059f * plume + .23f * Sin(4 * length),
                .58f - .045f * Abs(plume), .12f * plume), .057f, .003f, small ? 5 : 9,
                plume % 2 == 0 ? Gold : DragonFrost);
        }
    }

    /// <summary>头骨、口鼻和关节按各自的长宽厚度成形。</summary>
    private void DragonOval(Vector3 point, float width, float height, float depth, Color32[] paint)
    {
        int steps = width > .2f ? (small ? 10 : 20) : (small ? 6 : 10);
        Surface(steps, steps / 2, (around, along) =>
        {
            float angle = Tau * around, latitude = (along - .5f) * PI * .999f;
            return point + new Vector3(width * Sin(angle) * Cos(latitude), height * Sin(latitude),
                depth * Cos(angle) * Cos(latitude));
        }, paint);
    }

    /// <summary>长吻、明眸、眉骨和獠牙贴合头部，双侧鬃毛和长须向外舒展。</summary>
    private void DragonHead(Vector3 head)
    {
        Vector3 At(float horizontal, float vertical, float depth = 0) => head + new Vector3(horizontal, vertical, depth);
        DragonOval(At(-.2f, .032f), .532f, .43f, .439f, Emerald);
        DragonOval(At(-.68f, -.083f), .427f, .201f, .293f, Emerald);
        DragonOval(At(-.746f, -.247f), .385f, .09f, .27f, Ink);
        DragonOval(At(-.674f, -.323f), .462f, .092f, .259f, DragonIvory);
        DragonOval(At(-1.01f, -.078f), .228f, .181f, .274f, Emerald);
        for (int side = -1; side <= 1; side += 2)
        {
            DragonOval(At(-1.117f, .018f, .15f * side), .069f, .053f, .065f, Ink);
            DragonOval(At(-.525f, .09f, .321f * side), .171f, .107f, .085f, Ink);
            DragonOval(At(-.57f, .087f, .388f * side), .108f, .057f, .043f, Gold);
            DragonOval(At(-.599f, .083f, .429f * side), .018f, .056f, .014f, Ink);
            if (!small) DragonOval(At(-.618f, .11f, .437f * side), .015f, .013f, .01f, DragonIvory);
            DragonTube(length => At(-.71f + .86f * length, .106f + .31f * length + .059f * Sin(Tau * length),
                side * (.29f + .09f * length + .108f * Sin(PI * length))), .07f, .009f, small ? 4 : 9, DragonIvory);
            DragonTube(length => At(.46f * length, .15f + .21f * length, side * (.22f + .31f * length)),
                .123f, .003f, 4, Gold);
            for (int tooth = 0; tooth < 3; tooth++)
            {
                DragonTube(length => At(-.94f + tooth * .139f + .05f * length,
                    -.183f - length * (.171f - tooth * .023f), side * (.222f + .025f * length)),
                    .044f, .002f, 1, DragonIvory);
            }
            for (int lockIndex = 0; lockIndex < 9; lockIndex += small ? 2 : 1)
            {
                float angle = lockIndex * .32f + .44f;
                var root = At(.06f + .06f * lockIndex, .36f * Cos(angle), .327f * side);
                float reach = .51f + .18f * Cos(lockIndex * 4);
                DragonTube(length => root + new Vector3(reach * length,
                    length * (.29f * Cos(angle) + .09f * Sin(7 * length)), side * .13f * Sin(PI * length)),
                    .114f, .003f, small ? 4 : 8, lockIndex % 3 == 0 ? Gold : DragonFrost);
            }
            if (!small)
            {
                for (int cheek = 0; cheek < 5; cheek++)
                {
                    var root = At(-.37f + .064f * cheek, -.04f - .048f * cheek, .421f * side);
                    DragonTube(length => root + new Vector3(.27f * length,
                        .06f * Sin(PI * length) + length * (.12f - .042f * cheek), side * .062f * length),
                        .042f, .002f, 5, cheek == 0 ? DragonIvory : DragonFrost);
                }
            }
            DragonTube(length => At(-1 - .61f * Sin(4.45f * length) - .09f * length,
                -.012f + length * (.165f * Sin(6 * length) - .85f), side * (.229f + .63f * length)),
                small ? .034f : .027f, .005f, small ? 14 : 28, Gold);
        }
        for (int tuft = -2; tuft <= 2; tuft += small ? 2 : 1)
        {
            DragonTube(length => At(-.945f + .37f * length * length + .074f * Sin(6 * length) * length,
                -.37f - .46f * length + .016f * tuft * tuft, .088f * tuft), .064f, .003f, small ? 5 : 11, DragonFrost);
        }
    }

    /// <summary>前后肢沿盘身分开落爪，肘后带鬃，腕下为三枚弯爪。</summary>
    private void DragonLimbs()
    {
        for (int side = -1; side <= 1; side += 2)
            for (int pair = 0; pair < 2; pair++)
            {
                bool front = pair == 0;
                var root = DragonPath(front ? .106f : .61f);
                var elbow = root + new Vector3(front ? .35f : .24f, front ? -.46f : -.32f, .57f * side);
                var paw = root + new Vector3(front ? -.06f : -.27f, front ? -1.06f : -.56f, .73f * side);
                DragonTube(length => Vector3.Lerp(root, elbow, length), .165f, .114f, 2, Emerald);
                DragonOval(elbow, .129f, .129f, .129f, Emerald);
                DragonTube(length => Vector3.Lerp(elbow, paw, length), .116f, .074f, 3, Emerald);
                Stem(Vector3.Lerp(elbow, paw, .72f), Vector3.Lerp(elbow, paw, .84f), .093f, Gold);
                DragonOval(paw, .136f, .087f, .104f, Emerald);
                for (int digit = -1; digit <= 1; digit++)
                {
                    DragonTube(length => paw + new Vector3(-.22f * length,
                        digit * .131f * length - .14f * length * length, .075f * length * side),
                        .052f, .002f, small ? 2 : 4, DragonIvory);
                    if (distant) continue;
                    var start = elbow + Vector3.up * ((digit + 1) * .067f);
                    var sweep = new Vector3(.275f + digit * .055f, .1f + digit * .048f, .07f * side);
                    DragonTube(length => start + sweep * length, .058f, .002f, 2, DragonFrost);
                }
            }
    }

    /// <summary>翼根沿肩后上扬，长飞羽与短覆羽交叠。受损处仅保留断轴和短羽。</summary>
    private void DragonWing(int side, bool broken)
    {
        part = side < 0 ? 4 : 5;
        separation = new Vector3(.09f, .11f, .42f * side);
        var shoulder = DragonPath(.128f);
        Vector3 Spar(float along) => shoulder + new Vector3(.63f * along, .69f * Sin(1.9f * along),
            side * (.12f + 1.13f * along));
        DragonTube(Spar, .145f, .04f, small ? 5 : 10, Emerald);
        for (int layer = 0; layer < 2; layer++)
        {
            int count = layer == 0 ? 10 : 8;
            for (int feather = 0; feather < count; feather++)
            {
                float along = (feather + 1f) / count;
                var root = Spar(along) + Vector3.up * (.046f * layer);
                float reach = layer == 0 ? 1 : .53f;
                var sweep = new Vector3(.87f + .32f * along, -.65f + .83f * along,
                    side * (.14f + .79f * along * along));
                bool torn = broken && feather is >= 4 and <= 6 && layer == 0;
                if (torn) reach = feather == 5 ? .18f : .37f;
                Vector3 Shaft(float length) => root + reach * (sweep * length +
                    Vector3.up * (.12f * Sin(PI * length) - .12f * length * length));
                var across = new Vector3(0, .6f - .51f * along, side).normalized;
                var normal = Vector3.Cross(sweep, across).normalized;
                float width = layer == 0 ? .155f : .126f;
                Surface(small ? 6 : 10, small ? 5 : 10, (around, length) =>
                {
                    float span = width * Pow(Max(.002f, Sin(PI * length)), .68f);
                    float angle = Tau * around;
                    return Shaft(length) + span * (across * Cos(angle) + normal * (.21f * Sin(angle)));
                }, layer == 0 ? DragonFrost : Emerald, Pattern.Petal);
                if (!small || torn) DragonTube(Shaft, .036f, torn ? .019f : .004f, small ? 4 : 9,
                    torn ? Wood : feather % 3 == 0 ? Gold : DragonIvory);
            }
        }
        separation = Vector3.zero;
    }
}
