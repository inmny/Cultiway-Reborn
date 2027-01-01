using System;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把乱线的暗根和错拍细芯织成竖起的厚丝，实际线头仍决定走线的终点。</summary>
internal sealed class FrayWardGrandDrawing : IDisposable
{
    /// <summary>两层画布保持同一像素密度，留出地面展开和竖起的空间。</summary>
    private const int Span = 376, Density = 12;

    /// <summary>暗根、厚面、折面、细芯和裂口亮棱。</summary>
    private const string Ink = "#241733", Back = "#48325F", Face = "#7956A5",
        Rib = "#BA8CDE", Flash = "#F4CDFB";

    /// <summary>丝影在地面，织起的双面在人物前方。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>同一画布原点对应的像素位置。</summary>
    private static readonly Vector2 Centre = Vector2.one * (Span * .5f);

    /// <summary>为本次阵位建两个可一起回收的画层。</summary>
    /// <param name="root">本次施放的画层根节点。</param>
    internal FrayWardGrandDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "乱线巨相 · 地丝", RenderSortingLayerNames.Objects_4,
            -104, Span, Span, Density);
        air = new PixelWorldCanvas(root, "乱线巨相 · 竖丝", RenderSortingLayerNames.EffectsTop_5,
            1, Span, Span, Density);
    }

    /// <summary>先沿实线走过的范围展开丝影，再抬起暗根。触身时双面真正裂开，受阻时从原路收束。</summary>
    /// <param name="start">实际的出手掌位。</param>
    /// <param name="tip">当前实际线头或确定的触点。</param>
    /// <param name="axis">原线的地面来向。</param>
    /// <param name="scale">这一拍已长出的大小。</param>
    /// <param name="after">收势进度。</param>
    /// <param name="hit">是否确实拆了护身。</param>
    /// <param name="ended">线头是否已停下。</param>
    internal void Draw(Vector3 start, Vector3 tip, Vector2 axis, float scale, float after, bool hit, bool ended)
    {
        Vector2 startFoot = start, tipFoot = tip;
        Vector2 centre = (startFoot + tipFoot) * .5f;
        Vector2 side = new(-axis.y, axis.x);
        ground.Place(centre, false);
        air.Place(centre, false);
        ground.Clear();
        air.Clear();

        Vector2 Pixel(Vector2 point, float height = 0f) =>
            Centre + new Vector2(point.x - centre.x, centre.y - point.y - height) * Density;

        float remaining = 1f - SmoothStep(0f, 1f, after);
        float breadth = Sqrt(Clamp(scale, 1, 7)) * remaining;
        float open = hit ? Sin(PI * .89f * after) * breadth * .43f : 0;
        Vector2 heel = ended && !hit ? Vector2.Lerp(startFoot, tipFoot, after) : startFoot;
        float distance = Vector2.Distance(heel, tipFoot);
        if (distance > .001f && remaining > .01f)
        {
            // 一经三纬沿掌尖间的短轴起伏。断护后，各丝在被剪断的一侧分开。
            int steps = Clamp(CeilToInt(distance * 2.83f), 7, 21);
            for (int strand = 0; strand < 4; strand++)
            {
                float phase = strand * .5f * PI;
                var previous = Pixel(heel, start.z);
                Vector2 baseFoot = heel;
                for (int j = 1; j <= steps; j++)
                {
                    float t = j / (float)steps;
                    float knot = Sin(t * PI);
                    float turn = phase + 2 * PI * t * (1.19f + .26f * remaining);
                    float sway = breadth * knot;
                    float split = (strand < 2 ? 1 : -1) * open * t;
                    Vector2 here = Vector2.Lerp(heel, tipFoot, t);
                    Vector2 along = here + side * (.39f * Cos(turn) * sway + split);
                    float height = Lerp(start.z, tip.z, t) + (.32f + .24f * Sin(turn)) * sway;
                    Vector2 next = Pixel(along, height);
                    air.Bind(WorldPlane.Upright((baseFoot.y + along.y) * .5f), 5);
                    air.Bar(previous, next, 1.54f, Ink, remaining * .83f);
                    air.Bar(previous, next, .91f, Sin(turn) > 0 ? Rib : Face, remaining);
                    if ((j + strand) % 5 == 0)
                    {
                        air.Disc(next, 1.84f, 1.46f, Back, remaining);
                        air.Disc(next + Vector2.down, 1.08f, .81f, Flash, remaining);
                    }
                    if (strand == 0)
                        ground.Bar(Pixel(baseFoot), Pixel(along), 1.63f, Ink, .33f * remaining);
                    if (j == steps && hit)
                        Brushwork.Tendril(air, next, next + (next - previous) * (3 * open), 1.8f, 2.4f,
                            after * 9, Pigment.Arc, remaining);
                    previous = next;
                    baseFoot = along;
                }
            }
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>归还地面和离地画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
