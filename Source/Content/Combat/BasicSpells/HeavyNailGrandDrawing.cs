using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将铁楔的地面引线、空中铁冠与实扣后散出的碎铁分层绘制。</summary>
internal sealed class HeavyNailGrandDrawing : IDisposable
{
    /// <summary>画布和铁料色板。</summary>
    private const int Density = 12, Size = 336;
    private static readonly Vector2 Centre = Vector2.one * (Size / 2f);
    private static readonly Vector2 CrownCentre = Centre + Vector2.up * (3f * Density);
    private const string Edge = "#1e222b", Side = "#414956", Steel = "#677686", Rim = "#98a7af", Tip = "#dee6e4";

    /// <summary>贴地标记与悬空铁楔各自的画布。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>碎铁的固定种子。</summary>
    private readonly int seed;

    /// <summary>为本次磕击准备一对画布。</summary>
    /// <param name="parent">本招的画层根节点。</param>
    /// <param name="seed">碎铁的固定种子。</param>
    internal HeavyNailGrandDrawing(Transform parent, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(parent, "沉钉 · 铁楔地纹", RenderSortingLayerNames.Objects_4, -108,
            Size, Size, Density);
        front = new PixelWorldCanvas(parent, "沉钉 · 折冠铁楔", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>从脚前真实触点向上举起铁楔，磕下后折冠、崩铁并收势。</summary>
    /// <param name="point">实际脚前触点及其高度。</param>
    /// <param name="origin">本拍施术者的脚点，收势时停在出手位置。</param>
    /// <param name="direction">从施术者到目标的来向。</param>
    /// <param name="pose">折算为原术节奏的成形和下落时间。</param>
    /// <param name="recovery">触点锁定后的收势进度，起落时为负。</param>
    /// <param name="size">本拍已经长到的巨相大小。</param>
    /// <param name="landed">是否实际扣除了体力。</param>
    internal void Draw(Vector3 point, Vector3 origin, Vector2 direction, float pose, float recovery, float size, bool landed)
    {
        ground.Place(point, false);
        front.Place(new Vector2(point.x, point.y + point.z + 3f), false);
        ground.Clear();
        front.Clear();
        float gather = PixelMotion.EaseOut(InverseLerp(0f, HeavyNailCast.ReleaseAt, pose));
        float drop = Pow(InverseLerp(HeavyNailCast.ReleaseAt, HeavyNailCast.ContactAt, pose), 2.2f);
        float age = Max(0f, recovery);
        float alpha = 1f - SmoothStep(0f, 1f, age);
        size = Min(size, 10f);
        float spread = size * Density * .47f;
        Vector2 heading = new(direction.x, -direction.y);
        if (heading.sqrMagnitude < .001f) heading = Vector2.right;
        Vector2 cross = new(-heading.y, heading.x);

        Vector2 source = Centre + new Vector2(origin.x - point.x, point.y - origin.y) * Density;
        DrawGround(source, heading, cross, spread, gather, age, alpha, landed);
        if (alpha > 0f)
        {
            float lean = -direction.x * Lerp(.69f, .34f, drop);
            Vector2 axis = new(lean, .86f);
            Vector2 across = new(axis.y, -axis.x);
            Vector2 tip = CrownCentre - axis * (size * Density * .64f * gather * (1f - drop));
            float shaft = size * Density * Lerp(.26f, .93f, gather) * (1f - .8f * age);
            DrawWedge(tip, axis, across, shaft, spread * .79f, gather, age, alpha);
        }
        if (landed) DrawScraps(spread, age);
        ground.Publish();
        front.Publish();
    }

    /// <summary>两道断轨沿来向聚到实际磕点，命中后将余势沿两翼推出。</summary>
    /// <param name="source">施术者脚点在画布中的位置。</param>
    /// <param name="heading">来向在画布上的投影。</param>
    /// <param name="cross">垂直于来向的方向。</param>
    /// <param name="spread">铁冠对应的地影尺度。</param>
    /// <param name="gather">聚铁进度。</param>
    /// <param name="age">收势进度。</param>
    /// <param name="alpha">余势能见度。</param>
    /// <param name="landed">是否实际扣除了体力。</param>
    private void DrawGround(Vector2 source, Vector2 heading, Vector2 cross, float spread, float gather, float age,
        float alpha, bool landed)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 wing = cross * side;
            Vector2 heel = Centre + (-heading * .72f + wing * .66f) * spread * gather;
            Vector2 knee = Centre + (-heading * .23f + wing * .48f) * spread * gather;
            Vector2 toe = Centre + wing * Max(2f, spread * .08f);
            float reveal = PixelMotion.EaseOut(Clamp01(gather * 1.5f));
            Vector2 railStart = source + wing * 2f;
            Vector2 railEnd = Vector2.Lerp(railStart, knee, reveal);
            ground.Bar(railStart, railEnd, 3.6f, Edge, alpha * .80f);
            ground.Bar(Vector2.Lerp(railStart, railEnd, .42f), railEnd, 1.2f, Rim, alpha * .74f);
            ground.Bar(heel, knee, 4.6f, Edge, alpha * .82f);
            ground.Bar(knee, toe, 3f, Steel, alpha * .80f);
            ground.Bar(Vector2.Lerp(knee, toe, .32f), toe, 1.4f, Tip, alpha * .62f);
            if (gather > .18f)
            {
                float unfold = PixelMotion.EaseOut(InverseLerp(.18f, 1f, gather)) * (1f - .55f * age);
                Vector2 hinge = Centre + wing * (spread * .21f);
                Vector2 elbow = Centre + (wing * 1.12f - heading * .12f) * (spread * unfold);
                Vector2 brace = Centre + (wing * 1.64f - heading * .32f) * (spread * unfold);
                ground.Bar(hinge, elbow, 4.8f, Edge, alpha * .9f);
                ground.Bar(elbow, brace, 3.2f, Side, alpha * .9f);
                ground.Bar(Vector2.Lerp(elbow, brace, .16f), brace, 1.3f, Rim, alpha);
                ground.Disc(elbow, 2.5f, 1.9f, Tip, alpha * .77f);
            }
            if (!landed || age >= .75f) continue;
            Vector2 breaking = Centre + (heading * .25f + wing * .85f) * spread * PixelMotion.EaseOut(age * 1.3f);
            ground.Bar(Centre + wing * (age * spread * .4f), breaking, Lerp(4f, 1f, age), Edge, alpha);
            ground.Bar(Vector2.Lerp(Centre, breaking, .62f), breaking, 1.4f, Rim, alpha);
        }
        ground.Disc(Centre, Max(2f, spread * .29f), Max(1f, spread * .17f), Edge, alpha * .68f);
    }

    /// <summary>画出宽锤冠和分棱楔身，侧翼比主楔起得晚、收得快。</summary>
    /// <param name="tip">楔尖所在像素。</param>
    /// <param name="axis">下磕方向。</param>
    /// <param name="across">铁冠展开方向。</param>
    /// <param name="shaft">铁楔总长。</param>
    /// <param name="width">铁冠半宽。</param>
    /// <param name="gather">画面成形进度。</param>
    /// <param name="age">收势进度。</param>
    /// <param name="alpha">实体能见度。</param>
    private void DrawWedge(Vector2 tip, Vector2 axis, Vector2 across, float shaft, float width,
        float gather, float age, float alpha)
    {
        Vector2 At(float back, float side) => tip - axis * (back * shaft) + across * (side * width);
        for (int side = -1; side <= 1; side += 2)
        {
            float open = InverseLerp(side < 0 ? .22f : .44f, 1f, gather) * (1f - SmoothStep(0f, 1f, age * 1.35f));
            if (open <= 0f) continue;
            front.Poly(Edge, alpha, At(.30f, .25f * side), At(.55f, (1f + open * .71f) * side),
                At(.86f, (1f + open * 1.02f) * side), At(.94f, .65f * side));
            front.Poly(Side, alpha, At(.51f, .40f * side), At(.61f, (1f + open * .51f) * side),
                At(.85f, (1f + open * .82f) * side), At(.89f, .71f * side));
            front.Bar(At(.76f, (1f + open * .50f) * side), At(.85f, (1f + open * .80f) * side), 1.4f, Rim, alpha);
        }
        front.Poly(Edge, alpha, tip, At(.38f, -.57f), At(.72f, -.65f), At(.79f, -1.04f), At(.99f, -.86f),
            At(1f, .77f), At(.82f, 1.02f), At(.69f, .54f), At(.29f, .36f));
        front.Poly(Side, alpha, tip, At(.41f, -.47f), At(.75f, -.55f), At(.83f, -.87f), At(.95f, -.72f),
            At(.91f, -.02f), At(.47f, .04f));
        front.Poly(Steel, alpha, tip, At(.91f, -.02f), At(.95f, .62f), At(.83f, .78f), At(.64f, .42f), At(.28f, .27f));
        front.Bar(At(.88f, -.54f), At(.88f, .60f), 2.1f, Rim, alpha);
        front.Poly(Tip, alpha, tip, At(.22f, -.02f), At(.31f, .20f), At(.19f, .22f));
    }

    /// <summary>碎铁从实际脚点起跳，分成贴地小片和腾得更高的厚片。</summary>
    /// <param name="spread">碎铁可展开的尺度。</param>
    /// <param name="age">自确认命中开始的归一化时间。</param>
    private void DrawScraps(float spread, float age)
    {
        for (int index = 0; index < 14; index++)
        {
            float t = (age - .013f * index) / (.52f + .25f * PixelMotion.Noise(seed, index));
            if (t < 0f || t >= 1f) continue;
            float angle = index * 2.4f;
            float lift = (index % 3 == 0 ? .67f : .34f) * Sin(t * PI);
            Vector2 piece = CrownCentre + spread * new Vector2(Cos(angle) * t, Sin(angle) * t * .46f - lift);
            float alpha = 1f - InverseLerp(.54f, 1f, t);
            float half = index % 3 == 0 ? 2.7f : 1.45f;
            front.Poly(Side, alpha, piece + new Vector2(-half, 0f), piece + new Vector2(0f, -half),
                piece + new Vector2(half, -1f), piece + new Vector2(half * .55f, half));
            front.Bar(piece, piece + new Vector2(half, -1f), 1f, Rim, alpha);
        }
    }

    /// <summary>退尽后回收地面和悬空画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
