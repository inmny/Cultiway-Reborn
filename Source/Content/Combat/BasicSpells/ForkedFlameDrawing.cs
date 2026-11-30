using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ForkedFlameCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两支矮火各自往外翻卷，地面暗影停在实际经过的位置。</summary>
internal sealed partial class ForkedFlameDrawing : IDisposable
{
    /// <summary>用靠近原版人物的像素大小留出两支火的完整范围。</summary>
    private readonly int size;
    private const float Density = 12f;

    /// <summary>地表、人物背后和人物身前各用自己的画层。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>固定的画布脚点和每次施放的稳定种子。</summary>
    private Vector3 foot;
    private Vector2 anchor;
    private readonly Vector2 forward;
    private readonly int seed;

    /// <summary>建立随本次施放回收的像素画布。</summary>
    /// <param name="root">当前原版施放的画层根。</param>
    /// <param name="foot">起手时实际脚位。</param>
    /// <param name="forward">本次施放的中央方向。</param>
    /// <param name="seed">本次变化和余屑所用的稳定种子。</param>
    /// <param name="appearance">火脊的目标大小与生长时间。</param>
    /// <param name="primary">当前阵位是否承担三臂主相。</param>
    internal ForkedFlameDrawing(Transform root, Vector3 foot, Vector2 forward, int seed, SpellAppearance appearance, bool primary,
        float contactScale = 1f)
    {
        this.forward = forward;
        this.seed = seed;
        this.appearance = appearance;
        crown = primary && appearance.Target > 1f;
        size = crown ? 864 : appearance.Target > 1f ? 624 : Mathf.CeilToInt(112f * Mathf.Max(1f, contactScale));
        ground = new PixelWorldCanvas(root, "岔火 · 地面", RenderSortingLayerNames.Objects_4, -100, size, size, Density);
        back = new PixelWorldCanvas(root, "岔火 · 背层", RenderSortingLayerNames.Objects_4, -90, size, size, Density);
        front = new PixelWorldCanvas(root, "岔火 · 前层", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        Place(foot, false);
    }

    internal void Place(Vector3 point, bool raised)
    {
        foot = point;
        anchor = (Vector2)point + (raised ? Vector2.up * point.z : Vector2.zero);
        ground.Place(anchor, false);
        back.Place(anchor, false);
        front.Place(anchor, false);
    }

    /// <summary>按两支各自的真实长度、停点和余温绘制，再补已经实际接触的火星。</summary>
    /// <param name="branches">两条独立伸展和受挡的支路。</param>
    /// <param name="sparks">实际触身和挡面。</param>
    /// <param name="age">自起手以来经过的世界秒数。</param>
    internal void Draw(Branch[] branches, IReadOnlyList<Meeting> sparks, float age)
    {
        ground.Clear();
        back.Clear();
        front.Clear();
        if (age < ReleaseAt)
        {
            if (appearance.Target > 1f)
                DrawRidgeWarning(branches, age);
            DrawWarning(branches, age);
        }
        else
        {
            if (appearance.Target > 1f)
                DrawFork(branches, age);
            for (int index = 0; index < branches.Length; index++)
            {
                Branch branch = branches[index];
                if (appearance.Target > 1f && branch.Reach > 0f)
                    DrawRidge(branch, index, age);
                float cool = Mathf.Clamp01((age - branch.StopAt) / Fade);
                if (branch.Reach <= 0f || cool >= 1f) continue;
                DrawGround(branch, cool);
                DrawTongue(branch, index, age, cool);
            }
        }
        foreach (Meeting spark in sparks) DrawSpark(spark, age);
        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>小火先在脚前聚起，两路用短地面记号交代，标记止于起手时读到的挡点。</summary>
    /// <param name="branches">已经查过预警范围的两支。</param>
    /// <param name="age">正在蓄势的世界秒数。</param>
    private void DrawWarning(Branch[] branches, float age)
    {
        float heat = Mathf.SmoothStep(0f, 1f, age / ReleaseAt);
        foreach (Branch branch in branches)
        {
            for (float at = .57f; at + .11f <= branch.PreviewReach; at += .76f)
            {
                Vector2 left = At(branch.Axis, Vector2.zero, at - .09f, 0f, 0f);
                Vector2 right = At(branch.Axis, Vector2.zero, at + .11f, 0f, 0f);
                ground.Bar(left, right, 1.1f, "#4e302a", .78f * heat);
                ground.Bar(left, right, .45f, "#e89150", .73f * heat);
            }
        }
        Vector2 coal = At(forward, Vector2.zero, .16f + .11f * heat, 0f, foot.z + .30f);
        var layer = FlameLayer(forward);
        layer.Disc(coal, 1.1f + 1.65f * heat, 1.05f + .7f * heat, "#873327", .91f * heat);
        layer.Box(coal.x - 1f, coal.y - 1f, 2f, 2f, "#ffc370", heat);
    }

    /// <summary>暗影在地面锁定；近边暖块只占实际路径中的几块窄面。</summary>
    /// <param name="branch">真实已经走到的位置与方向。</param>
    /// <param name="cool">该支停下后的冷却比例。</param>
    private void DrawGround(Branch branch, float cool)
    {
        Vector2 axis = branch.Axis, near = Near(axis);
        float heat = 1f - cool;
        ground.Bar(At(axis, near, .19f, 0f, 0f), At(axis, near, branch.Reach - .10f, 0f, 0f),
            2.1f, "#352824", .62f * heat);
        for (float at = .41f; at + .14f <= branch.Reach; at += .61f)
        {
            Vector2 start = At(axis, near, at - .08f, .105f, 0f);
            ground.Bar(start, At(axis, near, at + .12f, .075f, 0f), .85f, "#bb653c", .78f * heat);
        }
    }

    /// <summary>火舌从细根鼓出翻卷的暗缘，近边压住实橙和短亮芯，停下后由根向前裂开。</summary>
    /// <param name="branch">绘画与碰撞共用的实际伸展。</param>
    /// <param name="index">这一支自己的翻卷节拍。</param>
    /// <param name="age">施放经过的世界秒数。</param>
    /// <param name="cool">这支火停下后的冷却比例。</param>
    private void DrawTongue(Branch branch, int index, float age, float cool)
    {
        Vector2 axis = branch.Axis, near = Near(axis);
        PixelWorldCanvas layer = FlameLayer(axis);
        float curl = Mathf.Sin((age - ReleaseAt) * (index == 0 ? 41f : 48f) + index * 2.4f) * .075f;
        float heat = 1f - cool;
        float tail = Mathf.Lerp(.09f, branch.Reach * .68f, cool);
        float tip = branch.Reach - .035f - cool * Mathf.Min(.33f, branch.Reach * .18f);
        float width = Mathf.Lerp(1f, .35f, cool) * Mathf.Lerp(.62f, 1f, branch.Reach / 1.35f);
        if (tip <= tail) return;

        Vector2 Point(float along, float across, float height) =>
            At(axis, near, Mathf.Lerp(tail, tip, along), across * width, foot.z + height - cool * .08f);

        layer.Poly("#702826", heat,
            Point(0f, 0f, .25f), Point(.22f, -.12f, .26f), Point(.49f, -.18f, .36f + curl),
            Point(.64f, -.13f, .30f), Point(.78f, -.18f, .36f - curl), Point(1f, 0f, .30f - curl),
            Point(.86f, .13f, .23f), Point(.67f, .19f, .17f), Point(.51f, .16f, .18f),
            Point(.36f, .20f, .15f), Point(.16f, .09f, .20f));
        layer.Poly("#df5027", heat,
            Point(.05f, .035f, .243f), Point(.34f, -.08f, .25f), Point(.52f, -.10f, .34f + curl),
            Point(.64f, -.035f, .27f), Point(.79f, -.105f, .32f - curl), Point(.98f, 0f, .30f - curl),
            Point(.81f, .09f, .22f), Point(.60f, .15f, .19f),
            Point(.43f, .12f, .19f), Point(.29f, .14f, .18f));

        float hot = Mathf.InverseLerp(.85f, .20f, cool);
        layer.Poly("#ffac4d", hot,
            Point(.13f, .016f, .245f), Point(.39f, -.045f, .27f), Point(.56f, .025f, .25f),
            Point(.70f, -.065f, .28f - curl), Point(.86f, .045f, .235f),
            Point(.67f, .125f, .205f), Point(.46f, .08f, .21f), Point(.32f, .125f, .192f));
        layer.Poly("#ffe0a0", hot,
            Point(.20f, .04f, .224f), Point(.37f, .01f, .246f), Point(.49f, .045f, .238f),
            Point(.41f, .085f, .215f), Point(.30f, .095f, .215f));

        if (cool <= 0f) return;
        for (int ember = 0; ember < 4; ember++)
        {
            float grain = PixelMotion.Noise(seed, index * 11 + ember);
            float fall = Mathf.InverseLerp(.07f + .18f * grain, .89f + .10f * grain, cool);
            if (fall <= 0f || fall >= 1f) continue;
            float at = branch.Reach * (.52f + .10f * ember) - .22f * fall;
            float lift = .15f + (.19f + .20f * grain) * Mathf.Sin(fall * Mathf.PI);
            Vector2 pixel = At(axis, near, at, (grain - .5f) * .35f, foot.z + lift);
            layer.Box(pixel.x, pixel.y, ember == 0 ? 2f : 1f, 1f,
                fall < .42f ? "#f9853d" : "#983e2e", 1f - fall);
        }
    }

    /// <summary>只从真正发生的碰触生出短火星；靠墙的一支向来路退开。</summary>
    /// <param name="spark">正式扫过的人身或挡面。</param>
    /// <param name="age">施放经过的世界秒数。</param>
    private void DrawSpark(Meeting spark, float age)
    {
        float progress = (age - spark.Time) / .135f;
        if (progress < 0f || progress >= 1f) return;
        Vector2 side = Near(spark.Axis);
        for (int index = 0; index < 3; index++)
        {
            float offset = (index - 1f) * (.035f + .10f * progress);
            Vector2 position = (Vector2)spark.Point - spark.Axis * ((.09f + .07f * index) * progress) + side * offset;
            float lift = spark.Point.z + Mathf.Sin(progress * Mathf.PI) * (.13f + .055f * index);
            Vector2 pixel = Project(position, lift);
            front.Box(pixel.x, pixel.y, index == 0 && progress < .33f ? 2f : 1f, 1f,
                progress < .27f ? "#ffe1a0" : "#df6533", 1f - progress);
        }
    }

    /// <summary>向画面里走的这支让人物遮住根部，向近处走的这支盖在身前。</summary>
    /// <param name="axis">火舌实际前进的方向。</param>
    private PixelWorldCanvas FlameLayer(Vector2 axis) => axis.y > .12f ? back : front;

    /// <summary>取在俯视画面中靠近观察者的一侧。</summary>
    /// <param name="axis">火舌实际前进的方向。</param>
    private static Vector2 Near(Vector2 axis) => axis.x >= 0f ? new Vector2(axis.y, -axis.x) : new Vector2(-axis.y, axis.x);

    /// <summary>从固定脚点取支路上的空气或地面像素。</summary>
    /// <param name="axis">支路方向。</param>
    /// <param name="near">支路靠镜头的一侧。</param>
    /// <param name="along">轴向距离。</param>
    /// <param name="across">横向距离。</param>
    /// <param name="lift">实际画面的离地高度。</param>
    private Vector2 At(Vector2 axis, Vector2 near, float along, float across, float lift) =>
        Project((Vector2)foot + axis * along + near * across, lift);

    /// <summary>将实际地面位置和世界高度分开投到原版画面。</summary>
    /// <param name="point">地面位置。</param>
    /// <param name="height">画面中向上抬起的高度。</param>
    private Vector2 Project(Vector2 point, float height) =>
        new(size * .5f + (point.x - anchor.x) * Density, size * .5f - (point.y - anchor.y + height) * Density);

    /// <summary>随本次施放一起回收三个绘图层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
