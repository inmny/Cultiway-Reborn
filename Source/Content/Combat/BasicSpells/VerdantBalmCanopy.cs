using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨叶沿真实来路翻面，实补后从触干处长出木枝和成片树冠。</summary>
internal sealed class VerdantBalmCanopy : IDisposable
{
    /// <summary>同一场实补后保留足够时间读到根纹、树冠和依次回落。</summary>
    internal const float SettleFor = 1.26f;
    /// <summary>画布尺寸、每格像素数和最长枝梢的范围上限。</summary>
    private const int Side = 1024, Density = 12;
    private const float MaxExtent = 27f;
    /// <summary>收叶完毕后才让枝梢沿来路降回根部。</summary>
    private const float WoodGrownAt = .55f, DropAt = .97f;
    /// <summary>送出的单叶用原来的青绿，长成的枝干用带苔色的深浅木面。</summary>
    private const string Dark = "#183930", Wood = "#608044", Face = "#9fc461", Light = "#ecf5ad";
    private const string BarkRim = "#33392c", BarkBody = "#6b6544", BarkLight = "#a3a16a";
    /// <summary>摆在真实根部或触干处的画布中心。</summary>
    private static readonly Vector2 Centre = Vector2.one * (Side * .5f);

    /// <summary>由根部到枝梢的节点，每个分枝接在已长到的节点上。</summary>
    private enum Joint
    {
        Root, Foot, Knee, Fork, Neck, Crown,
        LeftElbow, LeftFork, LeftTip, LeftSprig,
        FarElbow, FarTip, RightElbow, RightFork, RightTip, RightSprig, NearElbow, NearTip,
    }

    /// <summary>枝节的起点、相对触干处的末点、末端半宽和长到该处的时刻。</summary>
    /// <param name="parent">接出这一节的节点。</param>
    /// <param name="x">相对触干处的横向位置。</param><param name="y">相对触干处的画布高度。</param>
    /// <param name="halfWidth">末点半宽。</param><param name="arrives">枝尖长到末点的时间。</param>
    private readonly struct WoodNode(Joint parent, float x, float y, float halfWidth, float arrives)
    {
        /// <summary>起点和末点的资料。</summary>
        internal readonly Joint Parent = parent;
        internal readonly float X = x, Y = y, HalfWidth = halfWidth, Arrives = arrives;
    }

    /// <summary>主干先抬起，左右长枝在不同高度分开，前后小枝错开。</summary>
    private static readonly WoodNode[] Joints =
    [
        new(Joint.Root,        0f,      0f,    .014f, 0f),
        new(Joint.Root,       -.015f, -.055f,  .044f, .075f),
        new(Joint.Foot,        .008f, -.214f,  .037f, .18f),
        new(Joint.Knee,        .044f, -.383f,  .027f, .26f),
        new(Joint.Fork,        .016f, -.569f,  .016f, .38f),
        new(Joint.Neck,        .072f, -.718f,  .005f, .50f),
        new(Joint.Knee,       -.127f, -.304f,  .025f, .28f),
        new(Joint.LeftElbow,  -.299f, -.397f,  .016f, .38f),
        new(Joint.LeftFork,   -.474f, -.475f,  .004f, .51f),
        new(Joint.LeftFork,   -.216f, -.537f,  .004f, .48f),
        new(Joint.Neck,       -.131f, -.602f,  .010f, .43f),
        new(Joint.FarElbow,   -.239f, -.660f,  .003f, .52f),
        new(Joint.Fork,        .195f, -.430f,  .022f, .34f),
        new(Joint.RightElbow,  .324f, -.477f,  .014f, .43f),
        new(Joint.RightFork,   .483f, -.565f,  .004f, .54f),
        new(Joint.RightElbow,  .260f, -.661f,  .004f, .49f),
        new(Joint.Fork,        .102f, -.400f,  .013f, .33f),
        new(Joint.NearElbow,   .175f, -.469f,  .004f, .45f),
    ];

    /// <summary>每片树冠的枝梢、宽厚、侧倾、轮廓、收叶时刻和亮边位置。</summary>
    /// <param name="tip">承托叶簇的末梢。</param><param name="width">从叶簇中心向两侧的宽度。</param>
    /// <param name="depth">叶簇面向镜头的厚度。</param><param name="tilt">叶簇的侧倾。</param>
    /// <param name="shape">选用哪一道叶簇轮廓。</param><param name="foldAt">开始收叶的时间。</param>
    /// <param name="litEdge">受光边的位置，远处叶簇省略亮边。</param>
    private readonly struct LeafCluster(Joint tip, float width, float depth, float tilt, int shape,
        float foldAt, int litEdge = -1)
    {
        /// <summary>末梢、叶面轮廓和收叶资料。</summary>
        internal readonly Joint Tip = tip;
        internal readonly float Width = width, Depth = depth, Tilt = tilt, FoldAt = foldAt;
        internal readonly int Shape = shape, LitEdge = litEdge;
    }

    /// <summary>先铺远处树叶，再铺近处厚叶。相邻叶岛只在部分位置相接。</summary>
    private static readonly LeafCluster[] Clusters =
    [
        new(Joint.FarTip,     .178f, .099f, -.07f, 1, .79f),
        new(Joint.RightSprig, .174f, .099f, -.21f, 2, .77f),
        new(Joint.Crown,      .194f, .106f,  .05f, 0, .80f),
        new(Joint.LeftTip,    .191f, .122f,  .10f, 2, .73f, 4),
        new(Joint.RightTip,   .183f, .131f, -.16f, 1, .75f, 6),
        new(Joint.LeftSprig,  .184f, .136f, -.09f, 0, .81f, 2),
        new(Joint.NearTip,    .213f, .121f,  .12f, 2, .82f, 5),
    ];

    /// <summary>不同宽厚的叶岛共用三条手绘轮廓，缺口与突起沿不同的边。</summary>
    private static readonly Vector2[][] LeafShapes =
    [
        [new(-1f, .06f), new(-.94f, -.30f), new(-.72f, -.59f), new(-.49f, -.56f),
         new(-.43f, -.84f), new(-.15f, -.99f), new(.15f, -.91f), new(.28f, -.66f),
         new(.52f, -.80f), new(.70f, -.60f), new(.94f, -.43f), new(1f, -.10f),
         new(.88f, .24f), new(.68f, .27f), new(.61f, .61f), new(.31f, .69f),
         new(.12f, .49f), new(-.12f, .81f), new(-.46f, .77f), new(-.73f, .46f)],
        [new(-1f, -.02f), new(-.82f, -.26f), new(-.74f, -.62f), new(-.49f, -.81f),
         new(-.20f, -.73f), new(-.04f, -.97f), new(.24f, -.91f), new(.41f, -.67f),
         new(.64f, -.58f), new(.69f, -.31f), new(.93f, -.33f), new(1f, .02f),
         new(.87f, .35f), new(.61f, .53f), new(.32f, .47f), new(.16f, .78f),
         new(-.17f, .89f), new(-.45f, .68f), new(-.59f, .43f), new(-.89f, .41f)],
        [new(-1f, .15f), new(-.92f, -.20f), new(-.69f, -.46f), new(-.50f, -.42f),
         new(-.34f, -.73f), new(-.13f, -.88f), new(.14f, -.79f), new(.32f, -.54f),
         new(.55f, -.68f), new(.78f, -.53f), new(.88f, -.26f), new(1f, -.14f),
         new(.92f, .20f), new(.72f, .49f), new(.45f, .53f), new(.32f, .35f),
         new(.13f, .71f), new(-.16f, .86f), new(-.50f, .72f), new(-.73f, .45f)],
    ];

    /// <summary>地表根须各自的方向和长度。</summary>
    private static readonly Vector2[] RootTips =
    [
        new(-.69f, .09f), new(-.46f, -.21f), new(.27f, -.33f),
        new(.63f, .06f), new(.38f, .31f), new(-.25f, .25f),
    ];

    /// <summary>根部位置、来向、最大形体及分开的贴地和高枝画层。</summary>
    private readonly Vector2 root, axis;
    private readonly SpellAppearance appearance;
    private readonly PixelWorldCanvas ground, bough;
    /// <summary>从固定来向得出的高低、横宽、侧倾和左右朝向。</summary>
    private readonly float heightScale, widthScale, lean, facing;
    /// <summary>画布会复制轮廓，可以复用这一份坐标作画。</summary>
    private readonly Vector2[] leafOutline = new Vector2[LeafShapes[0].Length];
    /// <summary>左侧长枝的叶岛多一道小的透空间隙。</summary>
    private readonly Vector2[] piercedOutline = new Vector2[LeafShapes[0].Length + 7];

    /// <summary>开两张画布，把远景剪影放在与原版脚点、树干一致的位置。</summary>
    /// <param name="parent">施放画层的根。</param>
    /// <param name="root">原株根部格中心。</param>
    /// <param name="approach">由施术者指向根部的方向。</param>
    /// <param name="appearance">巨相目标和生长时间。</param>
    internal VerdantBalmCanopy(Transform parent, Vector2 root, Vector2 approach, SpellAppearance appearance)
    {
        this.root = root;
        axis = ToPixels(approach).normalized;
        this.appearance = appearance;
        float offset = Clamp(axis.y * 2f, -1f, 1f);
        heightScale = 1.15f - .21f * Abs(offset) + .033f * offset;
        widthScale = 1.07f + .08f * Abs(offset);
        lean = .14f * offset;
        facing = offset < -.35f ? -1f : 1f;
        ground = new PixelWorldCanvas(parent, "养枝 · 疏根", RenderSortingLayerNames.Objects_4, -105, Side, Side, Density);
        bough = new PixelWorldCanvas(parent, "养枝 · 高枝", RenderSortingLayerNames.EffectsTop_5, 0, Side, Side, Density);
    }

    /// <summary>叶尖先行，近手一端保持紧卷，阔面在接近原株时才翻出。</summary>
    /// <param name="tip">叶尖当前世界位置。</param>
    /// <param name="progress">由出手至实际接触的进度。</param>
    /// <param name="alpha">当前叶面的可见程度。</param>
    internal void PaintLeaf(Vector2 tip, float progress, float alpha)
    {
        bough.Place(tip, false);
        bough.Clear();
        float open = SmoothStep(0f, 1f, progress);
        float span = Lerp(4f, 24f + 3f * Min(appearance.Target, MaxExtent), open);
        Leaf(Centre, Centre - axis * span, Lerp(1f, span * .32f, open), open * alpha * .9f);
        bough.Publish();
    }

    /// <summary>先画根纹，再从触干处长出枝干，最后让叶岛在已经长到的梢头上舒展。</summary>
    /// <param name="contact">这一拍原版树干的接触点。</param>
    /// <param name="age">实际补到生命后的秒数。</param>
    internal void PaintBough(Vector2 contact, float age)
    {
        float reach = Density * Min(appearance.At(age, appearance.Seconds), MaxExtent);
        float drop = Phase(DropAt, SettleFor, age);
        float woodAge = Min(age, WoodGrownAt * (1f - drop));
        PaintRoots(reach, age);

        bough.Place(contact, false);
        bough.Clear();
        float woodAlpha = 1f - Phase(1.08f, SettleFor, age);
        for (int index = 1; index < Joints.Length; index++)
        {
            WoodNode joint = Joints[index], parent = Joints[(int)joint.Parent];
            if (woodAge <= parent.Arrives) continue;

            float extent = Phase(parent.Arrives, joint.Arrives, woodAge);
            Vector2 from = JointPoint(parent, reach, drop);
            Vector2 to = Vector2.Lerp(from, JointPoint(joint, reach, drop), extent);
            float startWidth = Min(parent.HalfWidth, joint.HalfWidth * 2.4f) * reach;
            float endWidth = joint.HalfWidth * reach * Lerp(.32f, 1f, extent);
            PaintWood(from, to, startWidth, endWidth, woodAlpha);
        }
        for (int index = 0; index < Clusters.Length; index++)
        {
            LeafCluster cluster = Clusters[index];
            WoodNode joint = Joints[(int)cluster.Tip], parent = Joints[(int)joint.Parent];
            float open = Phase(joint.Arrives, joint.Arrives + .17f, age) *
                         (1f - Phase(cluster.FoldAt, cluster.FoldAt + .14f, age));
            if (open <= 0f) continue;

            Vector2 tip = JointPoint(joint, reach, drop);
            Vector2 branch = (tip - JointPoint(parent, reach, drop)).normalized;
            PaintCluster(cluster, tip, branch, reach, open);
        }
        bough.Publish();
    }

    /// <summary>贴地细根随实补铺开，先于高枝回暗。</summary>
    /// <param name="reach">这一拍的树冠尺寸，单位为画布像素。</param>
    /// <param name="age">实补后经过的秒数。</param>
    private void PaintRoots(float reach, float age)
    {
        ground.Place(root, false);
        ground.Clear();
        float fade = 1f - Phase(.68f, 1.15f, age);
        for (int index = 0; index < RootTips.Length; index++)
        {
            float open = Phase(index * .018f, .26f + index * .023f, age);
            if (open <= 0f) continue;

            Vector2 outward = RootTips[index] * (reach * open);
            Vector2 end = Centre + outward;
            Vector2 drift = new(-outward.y, outward.x);
            Vector2 bend = Centre + outward * .52f + drift * (index % 2 == 0 ? .075f : -.12f);
            Taper(ground, Centre, bend, 4.7f * open, 2.1f * open, Dark, fade * .66f);
            Taper(ground, bend, end, 2.1f * open, .6f, Dark, fade * .57f);
            Taper(ground, Vector2.Lerp(Centre, bend, .19f), bend, 1.45f * open, .85f, Wood, fade * .69f);
            if (index % 2 == 0)
                Taper(ground, bend, Vector2.Lerp(bend, end, .54f) - drift * .17f, 1.6f * open, .55f,
                    Dark, fade * .54f);
        }
        ground.Publish();
    }

    /// <summary>把枝节放到触干处上方。收势时上部稍微向下压，再沿原路退回。</summary>
    /// <param name="joint">要放置的枝节。</param>
    /// <param name="reach">这一拍的树冠像素尺寸。</param>
    /// <param name="drop">落枝的经过程度。</param>
    private Vector2 JointPoint(WoodNode joint, float reach, float drop)
    {
        float side = joint.X * facing * widthScale - joint.Y * lean;
        float height = joint.Y * heightScale + (Abs(joint.X) * .26f - joint.Y * .12f) * drop;
        return Centre + new Vector2(side, height) * reach;
    }

    /// <summary>先画连续暗皮，再把浅木面压在朝左上受光的一侧。</summary>
    /// <param name="from">枝节起点。</param><param name="to">枝节末点。</param>
    /// <param name="startWidth">起点半宽。</param><param name="endWidth">末点半宽。</param>
    /// <param name="alpha">枝节当前可见程度。</param>
    private void PaintWood(Vector2 from, Vector2 to, float startWidth, float endWidth, float alpha)
    {
        Vector2 direction = (to - from).normalized;
        Vector2 side = new(-direction.y, direction.x);
        if (side.x + side.y * .72f > 0f) side = -side;
        if (from != Centre) from -= direction * (startWidth * .28f);
        Taper(bough, from, to, startWidth, endWidth, BarkRim, alpha);
        Taper(bough, from + side * (startWidth * .19f), to + side * (endWidth * .19f),
            startWidth * .66f, endWidth * .66f, BarkBody, alpha);
        Taper(bough, from + side * (startWidth * .49f), to + side * (endWidth * .49f),
            startWidth * .22f, endWidth * .22f, BarkLight, alpha);
    }

    /// <summary>以两端不同的宽度画出贴着枝势的木面。</summary>
    /// <param name="canvas">要画到的画布。</param><param name="from">起点。</param><param name="to">末点。</param>
    /// <param name="startWidth">起点半宽。</param><param name="endWidth">末点半宽。</param>
    /// <param name="color">本层颜色。</param><param name="alpha">本层可见程度。</param>
    private static void Taper(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float startWidth, float endWidth,
        string color, float alpha)
    {
        Vector2 direction = (to - from).normalized;
        Vector2 side = new(-direction.y, direction.x);
        canvas.Poly(color, alpha, from + side * startWidth, to + side * endWidth,
            to - side * endWidth, from - side * startWidth);
    }

    /// <summary>叶簇沿枝势翻出厚度，阴面留在下沿，少数亮片随外沿一同打开。</summary>
    /// <param name="cluster">这组叶簇的轮廓和尺寸。</param><param name="tip">实际承托叶簇的枝梢。</param>
    /// <param name="branch">枝梢生长的方向。</param><param name="reach">这一拍的树冠像素尺寸。</param>
    /// <param name="open">叶簇当前翻开的程度。</param>
    private void PaintCluster(LeafCluster cluster, Vector2 tip, Vector2 branch, float reach, float open)
    {
        bool far = cluster.LitEdge < 0;
        bool sunlit = tip.x < Centre.x;
        Vector2 centre = tip + branch * (reach * .021f * open);
        float tilt = cluster.Tilt - branch.x * facing * (1f - open) * .48f;
        Vector2 across = new Vector2(facing, tilt) * (reach * cluster.Width * widthScale * Lerp(.10f, 1f, open));
        float depth = reach * cluster.Depth * heightScale * Lerp(.045f, 1f, open * open);
        Vector2 down = Vector2.up * depth;
        float alpha = Phase(0f, .23f, open);
        Vector2[] shape = LeafShapes[cluster.Shape];
        bool hasGap = cluster.Tip == Joint.LeftTip;
        Vector2[] outline = hasGap ? piercedOutline : leafOutline;
        for (int index = 0; index < shape.Length; index++)
        {
            Vector2 point = shape[index];
            float curl = (1f - open) * point.x * point.x;
            outline[index] = centre + across * point.x * (1f - curl * .28f) + down * (point.y + curl);
        }
        if (hasGap)
        {
            int gapStart = shape.Length;
            Vector2 gap = centre - across * .48f + down * .24f;
            outline[gapStart] = gap - across * .10f - down * .025f;
            outline[gapStart + 1] = gap - across * .038f - down * .12f;
            outline[gapStart + 2] = gap + across * .09f - down * .075f;
            outline[gapStart + 3] = gap + across * .078f + down * .06f;
            outline[gapStart + 4] = gap - across * .047f + down * .105f;
            outline[gapStart + 5] = outline[gapStart];
            outline[^1] = outline[gapStart - 1];
        }
        bough.Poly(far ? "#35594b" : "#34563a", alpha, outline);
        Vector2 lit = new(-Abs(across.x) * .048f, -depth * .13f);
        for (int index = 0; index < shape.Length; index++)
        {
            Vector2 point = outline[index] - centre;
            outline[index] = centre + lit + new Vector2(point.x * .94f, point.y * .79f);
        }
        if (hasGap) outline[^1] = outline[shape.Length - 1];
        string face = far ? "#608a63" : sunlit ? "#7c9d57" : "#6f9654";
        bough.Poly(face, alpha, outline);
        if (open <= .36f) return;

        if (!far)
        {
            Vector2 edge = Vector2.Lerp(outline[cluster.LitEdge], centre, .10f);
            Vector2 next = Vector2.Lerp(outline[cluster.LitEdge + 1], centre, .16f);
            Vector2 crease = (centre - edge) * Lerp(.06f, .20f, open);
            bough.Poly(sunlit ? "#b4ca7f" : "#9cb874", Phase(.36f, .82f, open) * .90f,
                edge, Vector2.Lerp(edge, next, .8f), Vector2.Lerp(edge, next, .58f) + crease, edge + crease * .69f);
        }

        Vector2 upper = centre + new Vector2(-Abs(across.x) * .24f, -depth * .28f);
        Vector2[] scallop = LeafShapes[(cluster.Shape + 1) % LeafShapes.Length];
        float span = Abs(across.x) * (cluster.Shape == 0 ? .55f : .43f);
        for (int index = 0; index < scallop.Length; index++)
            leafOutline[index] = upper + new Vector2(scallop[index].x * span, scallop[index].y * depth * .42f);
        bough.Poly(far ? "#759b6c" : sunlit ? "#98b56c" : "#88a963",
            Phase(.36f, .82f, open) * .85f, leafOutline);
    }

    /// <summary>在指定起止秒数间平滑地走完一拍。</summary>
    /// <param name="start">起始时点。</param><param name="end">结束时点。</param><param name="at">当前时点。</param>
    private static float Phase(float start, float end, float at) => SmoothStep(0f, 1f, InverseLerp(start, end, at));

    /// <summary>同一枚阔叶折出两面，主脉走向连着叶柄并分出细脉。</summary>
    /// <param name="tip">叶尖。</param><param name="heel">叶柄。</param>
    /// <param name="width">叶肩半宽。</param><param name="alpha">可见程度。</param>
    private void Leaf(Vector2 tip, Vector2 heel, float width, float alpha)
    {
        Vector2 travel = (heel - tip).normalized;
        Vector2 side = new(-travel.y, travel.x);
        Vector2 shoulder = Vector2.Lerp(tip, heel, .46f), belly = Vector2.Lerp(tip, heel, .72f);
        Vector2 raised = shoulder + side * width;
        Vector2 low = belly - side * (width * .85f);
        bough.Poly(Dark, alpha, tip, raised, belly + side * (.69f * width), heel, low);
        bough.Poly(Face, alpha, tip, raised - side * 1.2f, belly + side * (.45f * width), heel);
        bough.Poly(Wood, alpha, tip, heel, low + side * 1.2f);
        bough.Bar(Vector2.Lerp(tip, heel, .17f), heel, .9f, Light, alpha);
        for (int vein = 1; vein <= 3; vein++)
        {
            Vector2 rib = Vector2.Lerp(shoulder, belly, vein * .23f);
            bough.Bar(rib, rib - travel * (width * .32f) + side * (width * .55f), .65f, Light, alpha * .78f);
        }
    }

    /// <summary>世界朝上换成画布向下数行的坐标。</summary>
    /// <param name="point">世界位移。</param>
    private static Vector2 ToPixels(Vector2 point) => new(point.x, -point.y);

    /// <summary>随施放结束清掉两层画稿。</summary>
    public void Dispose()
    {
        ground.Dispose();
        bough.Dispose();
    }
}
