using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将短钉的厚背、斜落的亮尖和下散的银屑画在实际磕击点。</summary>
internal sealed class HeavyNailDrawing : IDisposable
{
    /// <summary>每格像素数、画布尺寸与触点的画布坐标。</summary>
    private const int Density = 16, Size = 48;
    private static readonly Vector2 Center = Vector2.one * (Size * .5f);

    /// <summary>铁的暗边、厚侧、迎光面和亮端色。</summary>
    private const string Edge = "#151923", Side = "#303845", Steel = "#535F6C",
        Rim = "#8E9CA7", Tip = "#D7E2E5", Flash = "#F2F6F3";

    /// <summary>地面短影与实际悬在脚前的铁身各用一层。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>为少量碎屑固定各自的方向与寿命。</summary>
    private readonly int seed;

    /// <summary>准备本次施放用的影子和短钉画布。</summary>
    /// <param name="root">游戏内施放画布的根节点。</param>
    /// <param name="seed">本次施放的碎屑种子。</param>
    internal HeavyNailDrawing(Transform root, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "沉钉 · 短影", RenderSortingLayerNames.Objects_4, -108,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "沉钉 · 铁身", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>先画投在地面的暗影，再画斜磕、止住或缩退的短钉。</summary>
    /// <param name="point">脚前位置或挡面，以及真实触点高度。</param>
    /// <param name="mirror">短钉是否从右向左斜磕。</param>
    /// <param name="poseAt">铁身已演到的世界秒数。</param>
    /// <param name="recovery">收势进度，起落时为负。</param>
    /// <param name="landed">是否实际扣到了体力。</param>
    /// <param name="slowed">是否在实扣后让目标的步子变慢。</param>
    internal void Draw(Vector3 point, bool mirror, float poseAt, float recovery, bool landed, bool slowed)
    {
        ground.Place(point, mirror);
        front.Place(new Vector2(point.x, point.y + point.z), mirror);
        ground.Clear();
        front.Clear();

        float gather = PixelMotion.EaseOut(InverseLerp(0f, HeavyNailCast.ReleaseAt, poseAt));
        float drop = InverseLerp(HeavyNailCast.ReleaseAt, HeavyNailCast.ContactAt, poseAt);
        drop *= drop;
        float shrink = PixelMotion.EaseOut(InverseLerp(landed ? .20f : 0f, .78f, recovery));
        float alpha = 1f - InverseLerp(.10f, 1f, shrink);
        Vector2 tip = Center + new Vector2(-Lerp(5f, 9f, gather), -Lerp(4f, 8f, gather)) * (1f - drop);
        if (recovery >= 0f && !landed)
            tip = Vector2.Lerp(tip, Center - new Vector2(2f, 1f), 1f - shrink);
        tip -= new Vector2(2f, 3f) * shrink;

        Vector2 shadow = new(tip.x - 2f, Center.y + .9f);
        float shadowStrength = alpha * Lerp(.16f, .46f, drop) / (1f + Max(0f, point.z));
        ground.Disc(shadow, Lerp(2f, 4.2f, gather) * (1f - .50f * shrink), Lerp(1f, 1.8f, drop),
            Edge, shadowStrength);
        if (alpha > 0f)
        {
            float length = Lerp(6f, 12f, gather) * (1f - .70f * shrink);
            float breadth = Lerp(1.5f, 2.8f, gather) * (1f - .65f * shrink);
            float angle = Lerp(.32f, .97f, drop) - .30f * shrink;
            DrawNail(tip, angle, length, breadth, alpha, landed && recovery < .27f);
        }
        if (landed) DrawChips(recovery);
        if (slowed && recovery < .85f)
        {
            float scrapeAlpha = 1f - InverseLerp(.28f, .85f, recovery);
            float length = Lerp(2f, 7f, PixelMotion.EaseOut(recovery));
            ground.Bar(Center + new Vector2(-2f, 0f), Center + new Vector2(length, 1f), 1.2f, Rim, scrapeAlpha);
            ground.Bar(Center + new Vector2(-1f, 2f), Center + new Vector2(length - 2f, 3f), .8f, Side, scrapeAlpha);
        }

        ground.Publish();
        front.Publish();
    }

    /// <summary>沿倾角画出宽头、厚暗体和收尖的小亮端。</summary>
    /// <param name="tip">钉尖的画布像素。</param>
    /// <param name="angle">铁身斜向落下的角度。</param>
    /// <param name="length">从小端到宽头的长度。</param>
    /// <param name="breadth">钉头的半宽。</param>
    /// <param name="alpha">收势时铁身的可见程度。</param>
    /// <param name="spark">是否在实际扣体力的一拍加强小端。</param>
    private void DrawNail(Vector2 tip, float angle, float length, float breadth, float alpha, bool spark)
    {
        Vector2 back = new(-Cos(angle), -Sin(angle));
        Vector2 across = new(-back.y, back.x);
        Vector2 At(float along, float width) => tip + back * (along * length) + across * (width * breadth);

        front.Poly(Edge, alpha, At(0f, 0f), At(.29f, -.65f), At(.76f, -.70f), At(.78f, -1f),
            At(.96f, -1f), At(1f, -.68f), At(1f, .78f), At(.88f, 1f), At(.72f, .70f), At(.28f, .58f));
        front.Poly(Side, alpha, At(.12f, .02f), At(.32f, -.49f), At(.77f, -.51f), At(.88f, -.74f),
            At(.94f, .71f), At(.75f, .46f), At(.30f, .39f));
        front.Poly(Steel, alpha, At(.16f, .03f), At(.32f, .36f), At(.75f, .46f),
            At(.88f, .72f), At(.92f, .07f), At(.75f, -.02f), At(.32f, -.07f));
        front.Bar(At(.80f, .68f), At(.91f, .70f), .53f, Rim, alpha);
        front.Poly(spark ? Flash : Tip, alpha, At(0f, 0f), At(.24f, -.33f),
            At(.28f, .10f), At(.15f, .29f));
    }

    /// <summary>实扣后从同一触点散出少量向下落的灰银屑。</summary>
    /// <param name="recovery">真实磕击后的收势进度。</param>
    private void DrawChips(float recovery)
    {
        for (int index = 0; index < 5; index++)
        {
            float age = (recovery - index * .036f) / (.61f + .20f * PixelMotion.Noise(seed, index));
            if (age < 0f || age >= 1f) continue;

            float sideways = (index - 1.6f) * 2.4f + PixelMotion.Noise(seed, index + 5) * 2f;
            Vector2 chip = Center + new Vector2(sideways * PixelMotion.EaseOut(age), 2f * age + 5f * age * age);
            float alpha = 1f - InverseLerp(.54f, 1f, age);
            front.Box(chip.x, chip.y, age < .32f ? 2f : 1f, 1f, Side, alpha);
            front.Box(chip.x, chip.y - 1f, 1f, 1f, age < .29f ? Tip : Rim, alpha);
        }
    }

    /// <summary>回收铁钉和地面影子的画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
