using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>三股泉脊从贴地分池掀起，汇向同一个真实脚点。</summary>
internal sealed class StaminaSpringGrandDrawing(Transform root, Vector2 forward) : IDisposable
{
    /// <summary>画布用与远景人物相近的像素大小。</summary>
    private const int Size = 352, Density = 8;
    private const float Centre = Size * .5f;

    /// <summary>贴地水根留在人物身后，翻起的水脊单独遮挡。</summary>
    private readonly PixelWorldCanvas floor = new(root, "饮泉 · 分流浅池", RenderSortingLayerNames.Objects_4,
        -109, Size, Size, Density);
    private readonly PixelWorldCanvas crest = new(root, "饮泉 · 合流泉脊", RenderSortingLayerNames.EffectsTop_5,
        -1, Size, Size, Density);
    private readonly Vector2 side = new(-forward.y, forward.x);

    /// <summary>用原术的聚芽、抬水及退水进度画地面水槽和高处卷水。</summary>
    /// <param name="foot">实际脚点，收势期间固定在最后一次有效位置。</param>
    /// <param name="scale">到当前帧为止长成的大小。</param>
    /// <param name="gather">水芽沿地面铺开的进度。</param>
    /// <param name="rise">水脊往脚点翻起的进度。</param>
    /// <param name="drain">触脚或空收后退水的进度。</param>
    /// <param name="recovered">是否确有体力恢复。</param>
    internal void Draw(Vector3 foot, float scale, float gather, float rise, float drain, bool recovered)
    {
        floor.Place(foot, false);
        crest.Place(foot, false);
        floor.Clear();
        crest.Clear();
        float size = Min(scale, 22f) * (.42f + .58f * gather) * (1f - .87f * SmoothStep(0f, 1f, drain));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.18f, 1f, drain));
        for (int stream = -1; stream <= 1; stream++)
        {
            float spread = stream * size * .39f;
            float back = size * (stream == 0 ? .88f : .71f);
            float width = size * (stream == 0 ? .13f : .095f);
            Vector2 inner = At(-back * .35f, spread * .52f);
            floor.Poly("#112d43", fade, At(-back, spread - width), At(-back, spread + width),
                At(-back * .32f, spread * .6f + width), At(0f, width * .36f),
                At(0f, -width * .36f), At(-back * .32f, spread * .6f - width));
            floor.Poly("#40aeb6", fade, At(-back * .96f, spread), At(-back * .70f, spread + width * .76f),
                inner, At(0f, 0f), At(-back * .58f, spread - width * .42f));
            floor.Bar(At(-back * .83f, spread + width * .37f), inner, .75f, "#76d7cd", fade);

            // 各股水从外缘向内压出短纹，宽水槽里仍能看见水流先后。
            for (int rib = 1; rib <= 5; rib++)
            {
                float mark = rib / 6f;
                float along = -back * (1f - .86f * mark);
                float middle = spread * (1f - .80f * mark);
                float sweep = width * (1f - .77f * mark);
                float strength = fade * Clamp01((gather - mark * .58f) * 3f);
                floor.Poly("#7cd4c8", strength, At(along - .18f, middle - sweep),
                    At(along + .48f, middle), At(along - .17f, middle + sweep),
                    At(along + .18f, middle));
            }

            float lift = SmoothStep(0f, 1f, Clamp01((rise - Abs(stream) * .13f) / .87f));
            if (lift <= 0f) continue;
            float high = size * (stream == 0 ? .36f : .25f) * lift * (1f - drain);
            float tipAlong = Lerp(-back * .82f, recovered ? .15f * drain : 0f, lift);
            float folding = SmoothStep(0f, 1f, InverseLerp(.76f, 1f, rise));
            float tipHeight = Lerp(high, foot.z * (1f - drain), folding);
            Vector2 tip = At(tipAlong, spread * (1f - lift), tipHeight);
            Vector2 shoulder = At(-back * .53f, spread * .82f, high);
            Vector2 backLip = At(-back * .75f, spread * .95f, high * .64f);
            Vector2 trough = At(-back * .43f, spread * .53f - width * .23f, high * .23f);
            Vector2 roll = At(tipAlong - width * .65f, spread * (1f - lift) + width * .44f,
                Lerp(high * .80f, tipHeight, .65f));
            crest.Poly("#195763", fade, At(-back, spread), backLip, shoulder, tip, roll,
                At(-back * .31f, spread * .46f - width, high * .21f), At(-back * .42f, spread * .72f));
            crest.Poly("#43b5b3", fade, At(-back * .81f, spread), backLip, shoulder, tip, roll, trough);
            crest.Poly("#94e1d6", fade, backLip, shoulder, tip,
                Vector2.Lerp(tip, trough, .19f), Vector2.Lerp(shoulder, trough, .43f));
            crest.Bar(shoulder, tip, 2.2f, "#d1fff0", fade);
            for (int fold = 1; fold <= 4; fold++)
            {
                float u = fold / 5f;
                Vector2 upper = Vector2.Lerp(backLip, shoulder, u);
                Vector2 lower = Vector2.Lerp(At(-back * .77f, spread), trough, u);
                crest.Bar(Vector2.Lerp(upper, lower, .22f), Vector2.Lerp(upper, lower, .62f),
                    1.25f, "#71cfc8", fade * lift);
            }
            if (recovered)
            {
                float leap = Sin(PI * drain);
                crest.Bar(tip, At(tipAlong + width * drain, spread * drain, tipHeight + .26f * leap),
                    .85f, "#dcfff0", fade);
            }
        }
        floor.Publish();
        crest.Publish();
    }

    /// <summary>把局部水槽位置和离地高度换为画布像素。</summary>
    /// <param name="along">沿施术者至受术者的距离。</param>
    /// <param name="across">与来向垂直的距离。</param>
    /// <param name="height">像素里呈现的离地高度。</param>
    private Vector2 At(float along, float across, float height = 0f)
    {
        Vector2 offset = forward * along + side * across;
        return new(Centre + offset.x * Density, Centre - (offset.y + height) * Density);
    }

    /// <summary>收尽后释放两层托管画布。</summary>
    public void Dispose()
    {
        crest.Dispose();
        floor.Dispose();
    }
}
