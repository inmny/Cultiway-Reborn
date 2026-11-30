using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以原版斜俯视画出暗根、两片错时火舌和真实触点。</summary>
internal sealed class FlareLiftDrawing : IDisposable
{
    /// <summary>接近原版人物的像素密度和画布中心。</summary>
    private const int Density = 16;
    private readonly Vector2 middle;

    /// <summary>本次点选、弯尖方向及短余屑的固定种子。</summary>
    private Vector2 root;
    private readonly Vector2 facing, side;
    private readonly int seed;
    private readonly float turn, shape;
    private readonly float canvasOffset;

    /// <summary>地影、人物背后的主体以及触身的几粒前侧火星。</summary>
    private readonly PixelWorldCanvas ground, tongue, near;

    /// <summary>建立三张小画布，人物仍交给原版整身显示。</summary>
    /// <param name="parent">施放的原版场景根。</param><param name="root">实际地面点。</param>
    /// <param name="facing">弯尖的前进方向。</param><param name="side">侧向。</param>
    /// <param name="shape">火舌抬高及收窄的比率。</param>
    /// <param name="seed">短火屑的固定种子。</param>
    internal FlareLiftDrawing(Transform parent, Vector2 root, Vector2 facing, Vector2 side, float shape, int seed)
    {
        this.facing = facing;
        this.side = side;
        this.seed = seed;
        this.shape = shape;
        int size = shape > 1f ? 100 : 76;
        middle = new Vector2(size * .5f, size * .68f);
        canvasOffset = (middle.y - size * .5f) / Density;
        turn = Abs(facing.x) < .08f ? (facing.y < 0f ? -1f : 1f) : Sign(facing.x);
        ground = new PixelWorldCanvas(parent, "挑焰 · 地影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        tongue = new PixelWorldCanvas(parent, "挑焰 · 火舌", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        near = new PixelWorldCanvas(parent, "挑焰 · 触点", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        Place(root);
    }

    internal void Place(Vector2 point, float height = 0f)
    {
        root = point;
        Vector2 centre = point + Vector2.up * (canvasOffset + height);
        ground.Place(centre, false);
        tongue.Place(centre, false);
        near.Place(centre, false);
    }

    /// <summary>先显出短而实的暗根，明确火会从脚下哪一点挑起。</summary>
    /// <param name="amount">起势经过的比例。</param>
    internal void Gather(float amount)
    {
        ResetFrame();
        DrawRoot(.44f + .56f * amount, .42f + .58f * amount);
        Publish();
    }

    /// <summary>两片火舌沿已到达的弧段展开，截断后从真实触点退暗。</summary>
    /// <param name="reach">火尖实际到过的弧段比例。</param><param name="age">出焰以来的世界秒数。</param>
    /// <param name="kind">火尖仍在升起或已经停下的原因。</param>
    /// <param name="end">实际触点及离地高度。</param><param name="after">从停止上挑起经过的秒数。</param>
    internal void Draw(float reach, float age, FlareLiftCast.EndKind kind, Vector3 end, float after)
    {
        ResetFrame();
        float rootFade = 1f - InverseLerp(.09f, .29f, after);
        DrawRoot(.92f - .27f * InverseLerp(0f, .25f, age), rootFade);
        float shadow = reach * (1f - InverseLerp(.02f, .19f, after));
        if (shadow > .05f)
        {
            Vector3 floor = FlareLiftCast.Path(root, facing, side, reach * .64f, shape);
            ground.Bar(middle, Project((Vector2)floor), 1.85f, "#352424", .52f * shadow);
        }

        float high = reach * (1f - InverseLerp(.013f, kind == FlareLiftCast.EndKind.Miss ? .09f : .14f, after));
        float low = reach * .63f * SmoothStep(0f, 1f, InverseLerp(.023f, .104f, age)) *
            (1f - InverseLerp(.052f, .20f, after));
        if (low > .035f)
            DrawTongue(low, age, true, 1f - InverseLerp(.025f, .20f, after));
        if (high > .032f)
            DrawTongue(high, age, false, 1f - InverseLerp(0f, .15f, after));
        if (kind is FlareLiftCast.EndKind.Hit or FlareLiftCast.EndKind.Block)
            DrawContact(end, reach, after, kind == FlareLiftCast.EndKind.Hit);
        Publish();
    }

    /// <summary>短边和偏斜实面从同一个点出发，沿地皮压扁。</summary>
    /// <param name="size">暗根本拍展开的大小。</param><param name="alpha">暗根退暗程度。</param>
    private void DrawRoot(float size, float alpha)
    {
        if (alpha <= 0f) return;
        var along = new Vector2(facing.x, -facing.y) * (5.1f * size);
        var across = new Vector2(side.x, -side.y) * (2.65f * size);
        ground.Poly("#271C24", alpha * .82f, middle - along, middle + across,
            middle + along * .82f + across * .46f, middle + along, middle - across * .76f);
        ground.Poly("#501E29", alpha, middle - along * .81f, middle + across * .32f, middle + along * .78f,
            middle + across * -.50f);
        tongue.Poly("#8B2930", alpha, middle - new Vector2(3.5f * turn * size, 0f),
            middle + new Vector2(-1.5f * turn, -2.0f) * size, middle + new Vector2(2.7f * turn, -1.1f) * size,
            middle + new Vector2(3.7f * turn, .58f) * size);
        tongue.Box(middle.x - 1f, middle.y - 1.35f * size, 2f, 1f, "#C83B2A", alpha * .84f);
    }

    /// <summary>分别改动肩、腹和尖端，色块随形体分层滑动。</summary>
    /// <param name="reach">当前仍可见的弧段。</param><param name="age">经过的世界秒数。</param>
    /// <param name="small">是否为迟到的副火舌。</param><param name="alpha">该片火舌的退暗程度。</param>
    private void DrawTongue(float reach, float age, bool small, float alpha)
    {
        Vector2 basePoint = middle + new Vector2((small ? -.7f : .8f) * turn, 0f);
        Vector2 bend = Slice(reach, .26f, age, small);
        Vector2 belly = Slice(reach, .53f, age, small);
        Vector2 shoulder = Slice(reach, .79f, age, small);
        Vector2 tip = Slice(reach, 1f, age, small);
        float beat = Sin(age * (small ? 37f : 27f) + (small ? 2f : .4f));
        float width = (small ? 3.3f : 4.25f) * Lerp(.47f, 1f, Clamp01(reach * 2.6f)) * (1f + .11f * beat);
        Vector2 broad = new(turn * width, 0f);
        tongue.Poly(small ? "#7D252D" : "#73212A", alpha,
            basePoint - broad * .39f, bend - broad * .74f, belly - broad * 1.02f,
            shoulder - broad * .52f, tip, shoulder + broad * .40f, belly + broad * .48f,
            bend + broad * .69f, basePoint + broad * .65f);
        tongue.Poly(small ? "#D0462E" : "#ED592B", alpha,
            basePoint + broad * .14f, bend - broad * .47f, belly - broad * .84f,
            shoulder - broad * .40f, tip, shoulder + broad * .25f, belly + broad * .24f,
            bend + broad * .39f);
        if (reach < .11f) return;

        float start = small ? .46f : .24f + .15f * beat;
        Vector2 inside = Vector2.Lerp(bend, belly, start) + broad * .05f;
        tongue.Poly(small ? "#FF8135" : "#FFA43E", alpha, inside, belly - broad * .60f,
            shoulder - broad * .23f, Vector2.Lerp(shoulder, tip, .77f), shoulder + broad * .10f,
            belly + broad * .12f);
        if (!small)
            tongue.Poly("#FFD77A", alpha, Vector2.Lerp(belly, inside, .36f) - broad * .14f,
                belly - broad * .43f, shoulder - broad * .12f, Vector2.Lerp(shoulder, tip, .48f),
                shoulder + broad * .04f);
    }

    /// <summary>主火尖跟着真实弧段，副火舌只在已到达的低处向反侧翻卷。</summary>
    /// <param name="reach">可见段末端。</param><param name="slice">这一片内的位置。</param>
    /// <param name="age">经过的时间。</param><param name="small">是否副火舌。</param>
    private Vector2 Slice(float reach, float slice, float age, bool small)
    {
        Vector2 point = Project(FlareLiftCast.Path(root, facing, side, reach * slice, shape));
        float wave = Sin(slice * PI);
        float lateral = small ? -7.7f * slice + 1.4f * Sin(age * 37f + slice * 4.7f) * wave
            : (-2.0f + Sin(age * 25f - slice * 4f)) * wave;
        point.x += turn * lateral * Clamp01(reach * 2.4f);
        return point;
    }

    /// <summary>触身光停在实测触点，小火屑向已经走过的一侧回落。</summary>
    /// <param name="end">实际停止的位置。</param><param name="reach">停止时已经到达的弧段。</param>
    /// <param name="age">从停止上挑起的秒数。</param><param name="hit">是否触到人物。</param>
    private void DrawContact(Vector3 end, float reach, float age, bool hit)
    {
        Vector2 point = Project(end);
        Vector2 before = Project(FlareLiftCast.Path(root, facing, side, Max(0f, reach - .15f), shape));
        Vector2 back = (before - point).normalized;
        Vector2 across = new(-back.y, back.x);
        PixelWorldCanvas layer = hit ? near : tongue;
        float hot = 1f - InverseLerp(0f, hit ? .066f : .052f, age);
        if (hot > 0f)
        {
            layer.Poly(hit ? "#FFB54F" : "#E65B31", hot, point, point + back * 3.8f + across * 1.6f,
                point + back * 7f, point + back * 3.4f - across * 1.05f);
            if (hit) layer.Box(point.x - .5f, point.y, 1f, 1f, "#FFE49A", hot);
        }
        for (int index = 0; index < 5; index++)
        {
            float drift = PixelMotion.Noise(seed, index * 2);
            float local = age - .009f * index;
            float life = .10f + .14f * PixelMotion.Noise(seed, index * 2 + 1);
            if (local <= 0f || local >= life) continue;
            float travel = local / life;
            Vector2 chip = point + back * (1.8f + travel * (2.7f + drift * 4f)) +
                across * (drift - .5f) * (1.5f + 5.2f * travel) + Vector2.up * (3f * travel * travel);
            tongue.Box(chip.x, chip.y, index < 2 && travel < .4f ? 2 : 1, 1f,
                travel < .42f ? "#FA833B" : "#9F3930", 1f - travel * .87f);
        }
    }

    /// <summary>用原版画面方向投影相对地面的实际高度。地影传零高度。</summary>
    /// <param name="point">地图位置及实际离地高度。</param>
    private Vector2 Project(Vector3 point) =>
        middle + new Vector2(point.x - root.x, root.y - point.y - point.z) * Density;

    /// <summary>擦掉上一帧的像素。</summary>
    private void ResetFrame()
    {
        ground.Clear();
        tongue.Clear();
        near.Clear();
    }

    /// <summary>将当前像素交给原版镜头。</summary>
    private void Publish()
    {
        ground.Publish();
        tongue.Publish();
        near.Publish();
    }

    /// <summary>回收本次实际创建的画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        tongue.Dispose();
        near.Dispose();
    }
}
