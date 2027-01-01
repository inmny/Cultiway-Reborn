using System;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把屋前木枕立成三座错开的榫架，再沿已修补的屋面向内扣合。</summary>
internal sealed class MendTimberGrandDrawing : IDisposable
{
    /// <summary>一格在固定世界画布上的像素数。</summary>
    private const int Density = 8;
    private const int Size = 256;
    private static readonly Vector2 Centre = new(Size / 2f, Size / 2f);

    /// <summary>木枕压地，斜柱在人物和屋檐上方立起。</summary>
    private readonly PixelWorldCanvas ground, timber;
    private readonly Vector2 foundation, along, across;

    /// <summary>将地面画层固定在真实屋基，前方取施法来向。</summary>
    /// <param name="root">本次施放的世界画层。</param>
    /// <param name="foundation">通过检查的建筑屋基。</param>
    /// <param name="approach">施术者到屋基的地图方向。</param>
    internal MendTimberGrandDrawing(Transform root, Vector2 foundation, Vector2 approach)
    {
        this.foundation = foundation;
        along = new Vector2(approach.x, -approach.y);
        across = new Vector2(-along.y, along.x);
        ground = new PixelWorldCanvas(root, "缮木 · 铺枕", RenderSortingLayerNames.EffectsBack_3, 0, Size, Size, Density);
        timber = new PixelWorldCanvas(root, "缮木 · 合榫", RenderSortingLayerNames.EffectsTop_5, 0, Size, Size, Density);
    }

    /// <summary>从来向铺枕，确认修补后逐架起柱，榫头对准真正的屋面触点。</summary>
    /// <param name="contact">原术的实际屋面触点。</param>
    /// <param name="time">整段演出已经过的时间。</param>
    /// <param name="resolvedAt">第一次结算的时点，结算前为负。</param>
    /// <param name="repaired">建筑是否实际修回生命。</param>
    /// <param name="size">当前巨相倍率。</param>
    /// <param name="settleTime">成功收势的时长。</param>
    internal void Draw(Vector2 contact, float time, float resolvedAt, bool repaired, float size, float settleTime)
    {
        ground.Clear();
        timber.Clear();
        if (MapBox.isRenderGameplay() && World.world.quality_changer.shouldRenderBuildings())
        {
            ground.Place(foundation, false);
            timber.Place(foundation, false);
            // 梁架围绕真实屋基搭建，翻面仍保留原屋的位置。
            size = Mathf.Clamp(Mathf.Sqrt(size), 1, 2.37f);
            Vector2 offset = contact - foundation;
            Vector2 socket = Centre + new Vector2(offset.x, -offset.y) * Density;
            float age = time - resolvedAt;
            float unfold = Mathf.SmoothStep(0f, 1f, time / MendTimberDrawing.ContactTime);
            float opacity = resolvedAt < 0f ? Mathf.Clamp01(time * 10f) : repaired
                ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.73f, settleTime, age))
                : 1f - Mathf.Clamp01(age / MendTimberDrawing.EmptyTime);
            for (int index = 0; index < 3; index++)
            {
                float retract = repaired ? Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(.62f - index * .035f, settleTime, age)) : 0f;
                float depth = (3.4f + index * 5.4f) * size;
                float span = (5.8f + index * 1.2f) * size;
                Vector2 foot = Centre - along * (depth * unfold * (1f - retract * .72f));
                Vector2 brace = across * (span * (1f - retract * .65f));
                Vector2 railStart = Centre - along * (depth * unfold * .24f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 railOffset = brace * (side * .67f);
                    Beam(ground, railStart + railOffset * .36f, foot + railOffset,
                        1.3f + size * .32f, opacity * .87f);
                }
                Beam(ground, foot - brace, foot + brace, 1.4f + size * .44f, opacity);
                if (!repaired) continue;

                float beat = Mathf.InverseLerp(index * .09f, .32f + index * .09f, age);
                if (beat <= 0f) continue;
                float rise = Mathf.SmoothStep(0f, 1f, beat);
                float seat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, beat));
                float height = Mathf.Lerp(14f, 7.4f, index * .5f) * size * rise *
                    (1f - seat * .22f) * (1f - retract);
                Vector2 ridge = Vector2.Lerp(foot, socket, seat * .72f) + Vector2.down * height;
                timber.Bind(WorldPlane.Upright(foundation.y - (foot.y - Centre.y) / Density), 35);
                Vector2 left = foot - brace;
                Vector2 right = foot + brace;
                Beam(timber, left, ridge, 1.2f + size * .43f, opacity);
                Beam(timber, right, ridge, 1.2f + size * .43f, opacity);
                Vector2 leftNotch = Vector2.Lerp(left, ridge, .52f);
                Vector2 rightNotch = Vector2.Lerp(right, ridge, .52f);
                Beam(timber, leftNotch, rightNotch, .8f + size * .25f, opacity);
                if (seat > 0f)
                {
                    Vector2 tooth = Vector2.Lerp(ridge, socket, seat);
                    Beam(timber, ridge, tooth, 1.5f + size * .45f, opacity * (1f - retract));
                    float hitAge = age - (.32f + index * .09f);
                    float impact = Mathf.InverseLerp(-.04f, 0f, hitAge) *
                        (1f - Mathf.InverseLerp(0f, .09f, hitAge));
                    timber.Disc(tooth, 2.2f + size, 1.3f + size * .42f, "#ffe3a1", opacity * impact);
                }
            }
        }
        ground.Publish();
        timber.Publish();
    }

    /// <summary>以暗木侧面、浅色切口和沿梁错开的榫齿画出一根实木梁。</summary>
    /// <param name="canvas">要绘制的地面或立柱画层。</param>
    /// <param name="start">木梁脚点。</param>
    /// <param name="end">木梁端点。</param>
    /// <param name="width">木梁的半宽。</param>
    /// <param name="opacity">木梁随演出变化的透明度。</param>
    private static void Beam(PixelWorldCanvas canvas, Vector2 start, Vector2 end, float width, float opacity)
    {
        Vector2 direction = end - start;
        if (direction.sqrMagnitude < 1f) return;
        Vector2 side = new Vector2(-direction.y, direction.x).normalized * width;
        canvas.Poly("#4d2619", opacity, start + side, end + side, end - side, start - side);
        canvas.Poly("#bc7135", opacity, start, end, end - side, start - side);
        canvas.Bar(start - side * .4f, end - side * .65f, .56f, "#f2bc70", opacity);
        int joints = Mathf.FloorToInt(direction.magnitude / 12f);
        for (int index = 1; index <= joints; index++)
        {
            Vector2 notch = Vector2.Lerp(start, end, (float)index / (joints + 1));
            canvas.Bar(notch + side, notch - side * .72f, .48f, "#65412a", opacity);
        }
        canvas.Bar(end + side * .6f, end - side * .78f, .88f, "#ffe3a1", opacity);
    }

    /// <summary>收回这次出手占用的两块画布。</summary>
    public void Dispose()
    {
        timber.Dispose();
        ground.Dispose();
    }
}
