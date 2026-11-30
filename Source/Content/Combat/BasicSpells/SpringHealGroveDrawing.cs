using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpringHealLeaves;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SpringHealCast
{
    /// <summary>共用画布按原像素密度绘制，尺寸为高倍率留出裁切空间。</summary>
    private const int GroveSize = 8192;

    /// <summary>倍率为一时的叶冠半宽和最高叶的高度，单位为地块。</summary>
    private const float CrownSpan = 1.58f, CrownHeight = 1.68f;

    /// <summary>长成后展开停留及向根部回落的时间，单位为世界秒。</summary>
    private const float GroveHold = .23f, GroveFade = .48f;

    /// <summary>阴面、根部、受光叶面及叶脉旁的一抹浅金。</summary>
    private const string RootShade = "#233A30", Bark = "#52654A", DeepLeaf = "#265846",
        WarmLeaf = "#C9DC76", VeinLight = "#F6DF8D";

    /// <summary>五片展开的叶，依次从外缘、侧翼叠到最高处。</summary>
    private static readonly Vector2[] CrownTips =
        [new(-1f, .46f), new(1f, .39f), new(-.69f, .81f), new(.65f, .75f), new(-.11f, 1f)];

    /// <summary>宽根伸出的五个方向，从施术者来向转向两侧和前方。</summary>
    private static readonly float[] RootAngles = [-128f, -65f, -14f, 53f, 124f];

    /// <summary>单张大画布的像素中心。</summary>
    private static readonly Vector2 GroveMiddle = Vector2.one * (GroveSize * .5f);

    /// <summary>地面先引路再铺根，空中叶冠从真实实收点撑起。</summary>
    private PixelWorldCanvas groveGround, groveCrown;

    /// <summary>治疗结算时固定的脚点和来向，供同一次春冠生长与收势。</summary>
    private Vector3 groveFoot;
    private Vector2 groveDirection;

    /// <summary>普通自疗和普通递叶仍使用原来大小的叶片。</summary>
    private bool UsesGrove => appearance.Target > 1f;

    /// <summary>给瞬间放大的配方也留出叶片舒展的时间。</summary>
    private float GroveGrowthTime => Mathf.Max(.18f, appearance.Seconds);

    /// <summary>按真实恢复后的时间求这一帧的外观倍率。</summary>
    /// <param name="age">实际恢复后经过的时间。</param>
    private float GroveScale(float age) => appearance.At(age, appearance.Seconds);

    /// <summary>分别为地面和空中叶冠申请共用画层。</summary>
    private void CreateGrove()
    {
        groveGround = Own(new PixelWorldCanvas(Root, "回春 · 引脉与展根", RenderSortingLayerNames.Objects_4, -107,
            GroveSize, GroveSize, Density));
        groveCrown = Own(new PixelWorldCanvas(Root, "回春 · 春冠", RenderSortingLayerNames.EffectsTop_5, 0,
            GroveSize, GroveSize, Density));
    }

    /// <summary>起手画递叶来路，实收后从固定脚点先铺开根须再撑起春冠。</summary>
    /// <param name="gather">收息起手到触及的进度。</param>
    /// <param name="age">结算后经过的时间，结算前是负数。</param>
    private void DrawGrove(float gather, float age)
    {
        if (age < 0f || restored <= 0f)
        {
            DrawGrovePath(gather, 1f - Mathf.InverseLerp(0f, EmptyAfter, age));
            return;
        }

        float open = Mathf.Clamp01(age / GroveGrowthTime);
        float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GroveGrowthTime + GroveHold,
            GroveGrowthTime + GroveHold + GroveFade, age));
        float scale = GroveScale(age) * Density;
        Vector2 foot = groveFoot;
        groveGround.Place(foot, false);
        groveCrown.Place(foot + Vector2.up * groveFoot.z, false);
        groveGround.Clear();
        groveCrown.Clear();
        DrawGroveRoots(scale, open, retreat);
        DrawGroveCrown(scale, open, retreat);
        groveGround.Publish();
        groveCrown.Publish();
    }

    /// <summary>以真实施术者和当前锁定脚点画贴地叶脉，满血落空时只让这一线退暗。</summary>
    /// <param name="gather">已走过的蓄势比例。</param>
    /// <param name="opacity">收势时这一线剩余的透明度。</param>
    private void DrawGrovePath(float gather, float opacity)
    {
        Vector2 start = SpatialActorPose.Foot(Source);
        Vector2 end = Transferred ? (Vector2)recipientFoot : start;
        groveGround.Place(start, false);
        groveGround.Clear();
        Vector2 travel = (end - start) * Density;
        if (travel.sqrMagnitude > .01f)
        {
            Vector2 forward = new Vector2(travel.x, -travel.y).normalized;
            Vector2 side = new(-forward.y, forward.x);
            Vector2 tip = GroveMiddle + forward * travel.magnitude * Mathf.SmoothStep(.03f, 1f, gather);
            Vector2 elbow = Vector2.Lerp(GroveMiddle, tip, .58f) + side * (1.5f + 2.5f * gather);
            PaintFold(groveGround, GroveMiddle, elbow, tip, 2f + gather * 2.5f, opacity * .9f, 0f);
            groveGround.Disc(tip, 2.2f, 1.5f, WarmLeaf, opacity * gather);
        }
        else
        {
            float radius = Mathf.Lerp(7f, 2f, gather);
            groveGround.Disc(GroveMiddle, radius, radius * .45f, RootShade, opacity * gather);
        }
        groveGround.Publish();
    }

    /// <summary>先长出暗根，再从每支根的弯处分叉。末端回收后仍短暂保留较暗的脚点。</summary>
    /// <param name="scale">外观倍率换算成像素后的长度。</param>
    /// <param name="open">春冠整体展开的比例。</param>
    /// <param name="retreat">春冠向脚下收回的比例。</param>
    private void DrawGroveRoots(float scale, float open, float retreat)
    {
        Vector2 incoming = groveDirection == Vector2.zero ? Vector2.right : groveDirection;
        Vector2 side = new(-incoming.y, incoming.x);
        float length = scale * Mathf.SmoothStep(.31f, 1.28f, Mathf.Clamp01(open / .65f)) * (1f - .56f * retreat);
        float opacity = .91f * (1f - retreat * retreat);
        for (int index = 0; index < RootAngles.Length; index++)
        {
            float angle = RootAngles[index] * Mathf.Deg2Rad;
            Vector2 world = incoming * Mathf.Cos(angle) + side * Mathf.Sin(angle);
            Vector2 root = new(world.x, -world.y);
            Vector2 fork = new(-root.y, root.x);
            Vector2 bend = GroveMiddle + (root * .36f + fork * .12f) * length;
            Vector2 tip = GroveMiddle + root * length * (.8f + .06f * index);
            float width = scale * (.13f + .02f * (index % 2)) * (1f - .62f * retreat);
            PaintFold(groveGround, GroveMiddle, bend, tip, width, opacity, .1f);
            if (open > .22f)
            {
                float split = Mathf.InverseLerp(.22f, .70f, open);
                Vector2 branchTip = bend + (root * .43f - fork * .29f) * length * split;
                groveGround.Bar(bend, branchTip, Mathf.Max(1f, width * .34f), Bark, opacity * .9f);
            }
        }
        groveGround.Disc(GroveMiddle, scale * .20f, scale * .11f, RootShade, opacity);
    }

    /// <summary>五片叶从同一脚点先竖起，再错时向侧翼舒展，最后从叶尖向根收拢。</summary>
    /// <param name="scale">外观倍率换算成像素后的长度。</param>
    /// <param name="open">春冠整体展开的比例。</param>
    /// <param name="retreat">春冠向脚下收回的比例。</param>
    private void DrawGroveCrown(float scale, float open, float retreat)
    {
        float lean = groveDirection.y * .22f;
        float collapse = retreat * retreat;
        for (int index = 0; index < CrownTips.Length; index++)
        {
            Vector2 shape = CrownTips[index];
            float delay = .28f * Mathf.Abs(shape.x);
            float unfold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(delay, .88f, open));
            float reach = Mathf.Lerp(.11f, 1f, unfold) * (1f - .82f * collapse);
            float lift = Mathf.Lerp(.14f, 1f, unfold) * (1f - .93f * retreat);
            Vector2 root = GroveMiddle + new Vector2(shape.x * .08f * scale, 0f);
            Vector2 tip = GroveMiddle + new Vector2((CrownSpan * shape.x + lean * shape.y) * reach,
                -CrownHeight * shape.y * lift) * scale;
            Vector2 bend = Vector2.Lerp(root, tip, .61f) + Vector2.right * (shape.x * scale * .16f * reach);
            float width = scale * Mathf.Lerp(.07f, .30f, unfold) * (1f - .73f * retreat);
            float opacity = Mathf.Lerp(.69f, .98f, unfold) * (1f - retreat);
            DrawCrownBlade(root, bend, tip, width, opacity, unfold * (1f - collapse));
        }
    }

    /// <summary>用厚暗边和受光折面撑起整片叶，亮筋从根部沿中线长到叶尖。</summary>
    /// <param name="root">叶柄的起点。</param>
    /// <param name="bend">主筋弯折且叶面最宽的地方。</param>
    /// <param name="tip">当前帧的叶尖。</param>
    /// <param name="width">折面的宽度。</param>
    /// <param name="opacity">叶面的可见程度。</param>
    /// <param name="vein">亮脉长出的比例。</param>
    private void DrawCrownBlade(Vector2 root, Vector2 bend, Vector2 tip, float width, float opacity, float vein)
    {
        Vector2 axis = (tip - root).normalized;
        Vector2 side = new(-axis.y, axis.x);
        Vector2 shoulder = Vector2.Lerp(root, bend, .74f);
        Vector2 taper = Vector2.Lerp(bend, tip, .44f);
        groveCrown.Poly(RootShade, opacity, root, shoulder - side * width * .76f, bend - side * width,
            taper - side * width * .51f, tip, taper + side * width * .49f, bend + side * width * .75f,
            shoulder + side * width * .52f);
        groveCrown.Poly(DeepLeaf, opacity, root, shoulder + side * width * .40f, bend + side * width * .60f,
            taper + side * width * .40f, tip, bend - side * width * .10f);
        groveCrown.Poly(Tender, opacity, Vector2.Lerp(root, shoulder, .49f), shoulder - side * width * .61f,
            bend - side * width * .82f, taper - side * width * .38f, tip, bend - side * width * .10f);
        groveCrown.Poly(WarmLeaf, opacity * vein, shoulder - side * width * .25f, bend - side * width * .69f,
            taper - side * width * .27f, Vector2.Lerp(taper, tip, .65f), bend - side * width * .19f);
        groveCrown.Bar(root, Vector2.Lerp(root, bend, Mathf.Clamp01(vein * 1.6f)),
            Mathf.Max(1f, width * .105f), Gold, opacity * vein);
        if (vein <= .5f) return;
        groveCrown.Bar(bend, Vector2.Lerp(bend, tip, Mathf.InverseLerp(.5f, 1f, vein) * .84f),
            Mathf.Max(1f, width * .074f), VeinLight, opacity * vein);
        groveCrown.Bar(Vector2.Lerp(shoulder, bend, .56f), taper + side * width * .28f,
            Mathf.Max(1f, width * .060f), WarmLeaf, opacity * vein * .76f);
    }
}
