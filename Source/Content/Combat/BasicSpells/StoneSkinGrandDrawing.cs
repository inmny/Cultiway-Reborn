using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneSkinCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class StoneSkinDrawing
{
    /// <summary>逐地块画出聚石坡，另外把向上翻起的楔面放到人物的后方。</summary>
    private const int GrandDensity = 8, GrandCanvas = 176;
    private static readonly Vector2 GrandCenter = new(GrandCanvas * .5f, GrandCanvas * .5f);
    private PixelWorldCanvas grandGround, grandRibs;

    /// <summary>阵位从受术者地面脚点生长，碎岩沿原术传递的方向退出。</summary>
    private void CreateGrandDrawing()
    {
        grandGround = new PixelWorldCanvas(parent, "石肤 · 地上砾槽", RenderSortingLayerNames.Objects_4, -84,
            GrandCanvas, GrandCanvas, GrandDensity);
        grandRibs = new PixelWorldCanvas(parent, "石肤 · 翻起岩肋", RenderSortingLayerNames.Objects_4, -61,
            GrandCanvas, GrandCanvas, GrandDensity);
    }

    /// <summary>石料在地面向内汇集，岩肋从两侧翘起盖过人物头顶，最后分段剥落。</summary>
    /// <param name="after">从实际加甲开始经过的世界秒数。</param>
    internal void DrawGrand(Vector2 foot, Vector2 forward, Vector2 debrisPoint, float time, float after, bool settled,
        bool applied, bool debrisLanded, bool mantle, float debrisDelay, float armorScale, SpellAppearance appearance,
        float? size = null)
    {
        if (grandGround == null) CreateGrandDrawing();
        grandGround.Place(foot, false);
        grandRibs.Place(foot, false);
        grandGround.Clear();
        grandRibs.Clear();
        float growth = size ?? appearance.At(time, appearance.Seconds);
        float extent = size.HasValue ? growth : Mathf.Clamp(growth, 1f, 5f);
        float lift = Mathf.SmoothStep(0f, 1f, time / GrandGather);
        float settle = !settled ? 0f : Mathf.SmoothStep(0f, 1f, applied
            ? Mathf.InverseLerp(.77f, GrandFinish, after)
            : after / GrandDrop);
        float alpha = (1f - settle) * Mathf.SmoothStep(.24f, 1f, lift * 2f);
        if (mantle) DrawMantle(after, lift, Mathf.Clamp(growth, 1f, 7f), forward, settled, applied, armorScale);
        else
        {
            // 岩肋相向扣成一件有接缝的甲，卸力时先松肩，再松足踝。
            float lockIn=applied?Mathf.SmoothStep(0,1,after/.23f):0;
            float shrink=1-.69f*lockIn;
            DrawGrandRibs(extent*shrink, lift, settle, alpha*(1-lockIn));
            for(int side=-1;side<=1;side+=2)
            for(int row=0;row<4;row++)
            {
                float seat=Mathf.Clamp01(lockIn*1.6f-row*.19f);
                float release=Mathf.Clamp01(settle*1.48f-.14f*(3-row));
                float x=.29f+row*.083f+(1-seat)*extent*.61f+release*.57f;
                var q=GrandPixel(side*x,.14f+row*.32f+.52f*(1-seat)-release*.33f);
                var axis=new Vector2(-side*1.4f,3.77f);
                Brushwork.Scute(grandRibs,q-axis*.6f,q+axis*.52f,2.35f+.35f*row,Pigment.Rock,
                    alpha*Mathf.Clamp01(lockIn*4)*(1-release));
            }
        }

        if (applied)
        {
            float shove = Mathf.Clamp01(after / debrisDelay);
            Vector2 footOffset = debrisPoint - foot;
            for (int i = 0; i < 7; i++)
            {
                float particle = i / 6f;
                Vector2 destination = Vector2.Lerp(foot, debrisPoint, shove) - foot;
                destination.y += Mathf.Sin(shove * Mathf.PI) * extent * (.24f + .24f * particle);
                destination.x += (particle - .5f) * (.22f + shove * .76f);
                Vector2 at = GrandPixel(destination.x, destination.y);
                grandRibs.Box(at.x, at.y, i % 2 == 0 ? 3f : 2f, 2f, i % 2 == 0 ? Chalk : Rock, alpha);
            }
            if (debrisLanded)
                grandGround.Disc(GrandPixel(footOffset.x, footOffset.y), 7f * settle, 3f * settle, Crumb, alpha);
        }

        grandGround.Publish();
        grandRibs.Publish();
    }

    /// <summary>依序画完旧式巨铠的窄石肋。</summary>
    private void DrawGrandRibs(float extent, float lift, float settle, float alpha)
    {
        int layers = Mathf.Clamp(Mathf.FloorToInt(extent + 1f), 2, 6);
        for (int i = 0; i < layers; i++)
        {
            float row = i / (layers - 1f);
            float y = (row - .5f) * extent * .82f;
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(row * .38f, 1f, settle));
            float reach = Mathf.Lerp(.66f, 1f, lift);
            float rise = (1.15f + extent * (.72f - .34f * row)) * lift * (1f - .92f * fall);
            DrawGrandRib(-1f, y, rise, extent * reach, alpha, row);
            DrawGrandRib(1f, y, rise, extent * reach, alpha, row);
        }
    }

    /// <summary>画出每一片独立的取石槽、明亮顶面和扭曲断面。</summary>
    /// <param name="side">取左侧或右侧的石料。</param>
    /// <param name="y">石槽沿前后的地面位置。</param>
    /// <param name="rise">当前翘起的高度。</param>
    /// <param name="extent">可见尺寸对应的地块数。</param>
    /// <param name="alpha">石料收尾时的透明度。</param>
    /// <param name="row">这一排在地面前后分布的位置。</param>
    private void DrawGrandRib(float side, float y, float rise, float extent, float alpha, float row)
    {
        float outer = .62f + extent * (.88f + .14f * row);
        Vector2 Point(float x, float height) => GrandPixel(side * x, y + height);
        grandGround.Poly(Soil, alpha, Point(.52f, -.32f), Point(outer - .28f, -.44f), Point(outer + .48f, -.26f),
            Point(outer + .63f, .09f), Point(outer, .42f), Point(.82f, .34f));
        grandGround.Poly(Crumb, alpha, Point(.93f, -.08f), Point(outer, -.17f),
            Point(outer + .26f, -.02f), Point(outer - .18f, .11f));

        float inner = Mathf.Lerp(outer * .81f, .54f + row * .28f, Mathf.Clamp01(rise));
        grandRibs.Poly(Edge, alpha, Point(outer, -.12f), Point(outer + .45f, .38f),
            Point((outer + inner) * .6f, rise * .76f), Point(inner + .16f, rise + .29f),
            Point(inner - .28f, rise + .12f), Point(inner - .23f, rise - .34f),
            Point(outer - .18f, .07f));
        grandRibs.Poly(Rock, alpha, Point(outer + .26f, .32f), Point(inner + .12f, rise + .15f),
            Point(inner - .14f, rise -.08f), Point(outer - .12f, .06f));
        float shoulder = Mathf.Lerp(inner, outer, .63f);
        grandRibs.Poly(Face, alpha, Point(outer + .33f, .39f), Point(shoulder, rise * .62f),
            Point(inner + .15f, rise + .23f), Point(inner - .08f, rise + .08f),
            Point(shoulder - .20f, rise * .41f));
        grandRibs.Poly(Chalk, alpha * .64f, Point(shoulder, rise * .61f), Point(shoulder - .41f, rise * .74f),
            Point(shoulder - .32f, rise * .62f), Point(shoulder + .24f, rise * .44f));
        grandRibs.Poly(Chalk, alpha, Point(inner + .12f, rise + .2f), Point(inner - .08f, rise + .09f),
            Point(inner + .03f, rise - .11f));
    }

    /// <summary>按画布坐标将地面位移和纵向高度投到像素面。</summary>
    /// <param name="x">相对脚点的横坐标。</param>
    /// <param name="height">相对脚点的纵向显示位置。</param>
    private static Vector2 GrandPixel(float x, float height) =>
        GrandCenter + new Vector2(x, -height) * GrandDensity;
}
