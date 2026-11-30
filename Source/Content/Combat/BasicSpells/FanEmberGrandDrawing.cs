using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相的内外火扇沿同一片地面翻开，卷边由根、焰背和火唇叠成。</summary>
internal sealed class FanEmberGrandDrawing : IDisposable
{
    /// <summary>四褶各取六段，翼尖和战场地块仍有稳定的像素轮廓。</summary>
    private const int Strips = 24, Density = 6;
    private const float AirOffset = 4f;

    /// <summary>按实际脚点固定画布，离地画层另留八格可见高度。</summary>
    private readonly FanEmberFootprint footprint;
    private readonly PixelWorldCanvas ground, air;
    private readonly int groundSize, airSize, seed;
    private readonly Vector2[] directions = new Vector2[Strips + 1];
    private readonly float[] limits = new float[Strips + 1];
    private readonly List<Vector2Int> blockers = new();
    private readonly List<Vector2> hits = new();

    /// <summary>以本次实际作用距离为画布宽度，离地火背使用独立画层。</summary>
    /// <param name="root">随本次施放回收的画层根。</param>
    /// <param name="footprint">伤害与轮廓共用的地面范围。</param>
    /// <param name="seed">特定这一次施放的余烬种子。</param>
    internal FanEmberGrandDrawing(Transform root, FanEmberFootprint footprint, int seed)
    {
        this.footprint = footprint;
        this.seed = seed;
        groundSize = 2 * Mathf.CeilToInt((footprint.Reach + 1f) * Density);
        airSize = groundSize + 2 * Mathf.RoundToInt(AirOffset * Density);
        ground = new PixelWorldCanvas(root, "扇焰 · 内外双扇", RenderSortingLayerNames.Objects_4,
            -99, groundSize, groundSize, Density);
        air = new PixelWorldCanvas(root, "扇焰 · 翻卷火背", RenderSortingLayerNames.EffectsTop_5,
            1, airSize, airSize, Density);
        Place(0f);
    }

    internal void Place(float height)
    {
        ground.Place(footprint.Origin + Vector2.up * height, false);
        air.Place(footprint.Origin + Vector2.up * (height + AirOffset), false);
        for (int i = 0; i <= Strips; i++) directions[i] = footprint.Direction(Lane(i));
    }

    /// <summary>命中的火星从实际扣血点上翻。</summary>
    /// <param name="point">受伤者结算时的真实脚点。</param>
    internal void MarkImpact(Vector2 point) => hits.Add(point - footprint.Origin);

    /// <summary>先显示掌前火根，再沿实地推开内外扇，收尽大形后只留结算点的火星。</summary>
    /// <param name="load">掌前聚火比例。</param>
    /// <param name="travel">扇面展开比例。</param>
    /// <param name="cool">结算后的收势比例。</param>
    /// <param name="heightScale">已经长到的画面高度倍率。</param>
    internal void Draw(float load, float travel, float cool, float heightScale)
    {
        ground.Clear();
        air.Clear();
        if (travel <= 0f)
        {
            Vector2 palm = Ground(footprint.Forward * Mathf.Lerp(.48f, .72f, load));
            ground.Disc(palm, 1.2f + 2.5f * load, 1.1f + 1.5f * load, "#a4321e", 1f);
            ground.Disc(palm, 1.0f + 1.2f * load, .9f, "#ffb93e", 1f);
        }
        else if (cool < .94f)
        {
            ReadEdges();
            footprint.CopyBlockers(blockers);
            ground.CutBehindWalls(footprint.Origin, blockers);
            DrawFolds(travel, cool, heightScale);
            DrawHits(cool);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>取每道折线能走到的真实前端。墙、岸与许可检查沿用实际扇面。</summary>
    private void ReadEdges()
    {
        for (int i = 0; i <= Strips; i++)
        {
            float edge = footprint.Edge(Lane(i));
            limits[i] = edge * Mathf.Min(1f, footprint.FirstStop(directions[i] * edge));
        }
    }

    /// <summary>四折中暗根先铺，内扇截住远层的亮度，外扇随后推开更长的双面火背。</summary>
    /// <param name="travel">扇面展开比例。</param>
    /// <param name="cool">结算后的收势比例。</param>
    /// <param name="heightScale">已经长到的画面高度倍率。</param>
    private void DrawFolds(float travel, float cool, float heightScale)
    {
        for (int i = 0; i < Strips; i++)
        {
            int fold = i / 6;
            int rib = i % 6;
            float delay = Mathf.Abs(fold - 1.4f) * .098f;
            float outer = Mathf.SmoothStep(.08f, 1f, Mathf.InverseLerp(delay, .97f, travel));
            float inner = Mathf.SmoothStep(.18f, .62f, Mathf.InverseLerp(delay * .48f, .69f, travel));
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.1f + delay, .91f - delay, cool));
            float left = limits[i], right = limits[i + 1];
            float root = Mathf.Lerp(FanEmberFootprint.Inner, 2.3f, fall);
            float outerLeft = left * outer * (1f - .24f * fall);
            float outerRight = right * outer * (1f - .24f * fall);
            float innerLeft = Mathf.Min(outerLeft, left * inner * (1f - .21f * fall));
            float innerRight = Mathf.Min(outerRight, right * inner * (1f - .21f * fall));
            if (Mathf.Min(outerLeft, outerRight) <= root) continue;

            // 用宽的实色地面承接两道火背，褶边的暗缝从内扇一直延续到外扇。
            bool seam = rib == 0 || rib == 5;
            DrawGroundStrip(i, root, root, outerLeft, outerRight, "#582026", 1f - .81f * fall);
            DrawGroundStrip(i, root, root, innerLeft * .93f, innerRight * .93f,
                seam ? "#73241d" : "#b13a19", 1f - .88f * fall);
            DrawGroundStrip(i, innerLeft * .98f, innerRight * .98f, outerLeft * .98f, outerRight * .98f,
                seam ? "#862c22" : "#da531a", 1f - .92f * fall);
            DrawGroundStrip(i, outerLeft * .92f, outerRight * .92f, outerLeft, outerRight,
                seam ? "#a73419" : "#ff8a25", 1f - .95f * fall);

            if (fall > .37f && (i + fold) % 3 == 1) continue;
            float lane = (Lane(i) + Lane(i + 1)) * .5f;
            float middle = footprint.Edge(lane);
            middle *= Mathf.Min(1f, footprint.FirstStop(footprint.Direction(lane) * middle));
            float cover = Mathf.Min(middle, left, right);
            float height = Mathf.Min(6.7f, heightScale) * (1f - fall) * cover / footprint.Reach;
            float curl = Mathf.Sin(travel * 8f - fold * 1.18f + fall * 4f);
            DrawWall(i, Mathf.Min(innerLeft, cover * inner), Mathf.Min(innerRight, cover * inner),
                height * .72f * Mathf.Clamp01((inner - .23f) * 3f), curl - .3f, true, fall);
            DrawWall(i, Mathf.Min(outerLeft, cover * outer), Mathf.Min(outerRight, cover * outer),
                height * Mathf.Clamp01((outer - .25f) * 1.9f), curl, false, fall);
        }
    }

    /// <summary>把一段地面裁在两道真实火路之间，像素从内根铺到外缘。</summary>
    /// <param name="i">这段地面的第一条火路。</param>
    /// <param name="nearLeft">左侧火路的内缘距离。</param>
    /// <param name="nearRight">右侧火路的内缘距离。</param>
    /// <param name="farLeft">左侧火路的外缘距离。</param>
    /// <param name="farRight">右侧火路的外缘距离。</param>
    /// <param name="color">这段火褶的实色。</param>
    /// <param name="alpha">收势时保留的颜色浓度。</param>
    private void DrawGroundStrip(int i, float nearLeft, float nearRight, float farLeft, float farRight,
        string color, float alpha)
    {
        if (Mathf.Min(farLeft - nearLeft, farRight - nearRight) <= .05f) return;
        Vector2 left = directions[i], right = directions[i + 1];
        ground.Poly(color, alpha, Ground(left * nearLeft), Ground(right * nearRight),
            Ground(right * farRight), Ground(left * farLeft));
    }

    /// <summary>火背沿行进方向后仰，暗底、宽的背面和卷向火心的亮唇各占一层。</summary>
    /// <param name="i">这段火壁的第一条火路。</param>
    /// <param name="nearLeft">靠左的贴地根部距脚点的距离。</param>
    /// <param name="nearRight">靠右的贴地根部距脚点的距离。</param>
    /// <param name="lift">当拍火背能扬起的高度。</param>
    /// <param name="curl">卷边倾斜的起伏量。</param>
    /// <param name="inside">是否使用内层火背的色板。</param>
    /// <param name="fall">当前火背的坍落进度。</param>
    private void DrawWall(int i, float nearLeft, float nearRight, float lift, float curl, bool inside, float fall)
    {
        if (Mathf.Min(nearLeft, nearRight) < 1.4f || lift < .21f) return;
        Vector2 left = directions[i], right = directions[i + 1];
        float leftLift = lift * Crest(i), rightLift = lift * Crest(i + 1);
        float slant = .35f + .13f * curl;
        float alpha = 1f - .85f * fall;
        Vector2 leftFoot = Air(left * nearLeft), rightFoot = Air(right * nearRight);
        Vector2 leftBack = Air(left * (nearLeft - leftLift * slant) + Vector2.up * leftLift);
        Vector2 rightBack = Air(right * (nearRight - rightLift * slant) + Vector2.up * rightLift);
        Vector2 leftLip = Air(left * (nearLeft - leftLift * (slant + .42f)) + Vector2.up * leftLift * .81f);
        Vector2 rightLip = Air(right * (nearRight - rightLift * (slant + .42f)) + Vector2.up * rightLift * .81f);
        Vector2 leftFold = Vector2.Lerp(leftFoot, leftBack, .32f);
        Vector2 rightFold = Vector2.Lerp(rightFoot, rightBack, .38f);
        air.Poly("#72201e", alpha, leftFoot, rightFoot, rightBack, leftBack);
        air.Poly(inside ? "#c33e1e" : "#ed591b", alpha, leftFold, rightFold, rightBack, leftBack);
        air.Poly(fall > .35f ? "#c44221" : inside ? "#ff9e34" : "#ffd568", alpha,
            leftBack, rightBack, rightLip, leftLip);
    }

    /// <summary>实伤才在这个人脚下留下短促的火星，抬离地面后逐粒熄灭。</summary>
    /// <param name="cool">结算后的收势比例。</param>
    private void DrawHits(float cool)
    {
        if (cool <= 0f || cool >= .72f) return;
        float age = cool / .72f;
        for (int hit = 0; hit < hits.Count; hit++)
        {
            Vector2 point = hits[hit];
            for (int spark = 0; spark < 5; spark++)
            {
                float grain = PixelMotion.Noise(seed + hit, spark);
                Vector2 offset = footprint.Side * ((grain - .5f) * 2.1f * age) +
                                 Vector2.up * (Mathf.Sin(Mathf.PI * age) * (.7f + grain * 1.65f));
                air.Disc(Air(point + offset), 1.9f - age, 1.25f, age < .42f ? "#ffec9e" : "#ea571d", 1f - age);
            }
        }
    }

    /// <summary>折峰从低根连上高唇，外侧两缘仍保有实色收边。</summary>
    /// <param name="edge">横跨火扇的折线编号。</param>
    private static float Crest(int edge) => .46f + .54f * Mathf.Abs(Mathf.Sin(edge / 6f * Mathf.PI));

    /// <summary>地面折线下标转成左右扇角。</summary>
    /// <param name="index">横跨火扇的折线编号。</param>
    private static float Lane(int index) => -1f + 2f * index / Strips;

    /// <summary>相对脚点的位置转换为贴地画布的像素。</summary>
    /// <param name="offset">相对施术者脚点的位移。</param>
    private Vector2 Ground(Vector2 offset) => new(groundSize * .5f + offset.x * Density,
        groundSize * .5f - offset.y * Density);

    /// <summary>相对脚点的位置转换为离地画布的像素。</summary>
    /// <param name="offset">相对施术者脚点的位移，包含画面上的离地高度。</param>
    private Vector2 Air(Vector2 offset) => new(airSize * .5f + offset.x * Density,
        airSize * .5f - (offset.y - AirOffset) * Density);

    /// <summary>结束时交还两个画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
