using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一格焦表卷成几段暗壳，清焦后短暂露出暖土和少量焦屑。</summary>
internal sealed class CleanEarthDrawing : IDisposable
{
    /// <summary>清焦后原有收势所用的世界秒数。</summary>
    internal const float SettleTime = .34f;

    /// <summary>巨相的焦壳翻到最高点后，有时间碎裂并落回地表。</summary>
    private const float GrandSettleTime = .86f;

    /// <summary>远景焦岸画布的像素边长，与原画保持相同粒度。</summary>
    private const int BankSize = 512;

    /// <summary>远景使用更扎实的焦面与三层新土色。</summary>
    private const string BurntFace = "#3A2621", BurntRidge = "#64402F", RockCut = "#845139",
        WarmClay = "#C89152", ClayLip = "#F7D59A", LoamShade = "#A3643D";

    /// <summary>画布宽高和每地块像素数相同，把土片和碎屑都裁在目标格内。</summary>
    private const int Size = 16;

    /// <summary>焦壳暗面、背面和卷边，以及露出时的两层暖土。</summary>
    private const string Char = "#2D2725", Cinder = "#4D4038", Lip = "#796555",
        Soil = "#91775C", Fresh = "#B29A76";

    /// <summary>一格画布的像素中心。</summary>
    private static readonly Vector2 Middle = new(8f, 8f);

    /// <summary>从后到前的三段焦壳，方向与宽窄错开，在格角之间留空。</summary>
    private static readonly (Vector2 Outward, float HalfWidth)[] Rims =
        [(new(-.23f, -.97f), 3.8f), (new(.94f, -.34f), 2.65f), (new(-.64f, .77f), 3.65f)];

    /// <summary>固定在目标格下层的画布和独立的碎屑种子。</summary>
    private readonly PixelWorldCanvas ground;
    /// <summary>沿地面展开的焦线与新土扫痕。</summary>
    private readonly PixelWorldCanvas swept;
    /// <summary>独立于地表暗痕的离地焦壳画布。</summary>
    private readonly PixelWorldCanvas raised;
    /// <summary>阵位外观与放大所需的世界时间。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>以画布坐标记录的岸外朝向。</summary>
    private readonly Vector2 outward;
    /// <summary>碎屑的稳定种子。</summary>
    private readonly int seed;

    /// <summary>真实清焦后保留画层的时间。</summary>
    internal float Duration => raised == null ? SettleTime : GrandSettleTime;

    /// <summary>在原版人物下方建立只占一格的画布。</summary>
    /// <param name="parent">本次施放的世界根节点。</param>
    /// <param name="centre">真正被点选的地块中心。</param>
    /// <param name="seed">此次土屑的稳定种子。</param>
    /// <param name="appearance">焦壳外观与连续增长时间。</param>
    /// <param name="bank">朝向所在岸的地图方向。</param>
    internal CleanEarthDrawing(Transform parent, Vector2 centre, int seed, SpellAppearance appearance, Vector2 bank)
    {
        this.seed = seed;
        this.appearance = appearance;
        outward = new Vector2(bank.x, -bank.y);
        ground = new PixelWorldCanvas(parent, "净壤 · 翻土", RenderSortingLayerNames.Objects_4, -95, Size, Size, Size);
        ground.Place(centre, false);
        if (appearance.Target <= 1f) return;
        swept = new PixelWorldCanvas(parent, "净壤 · 两岸扫痕", RenderSortingLayerNames.Objects_4, -96,
            BankSize, BankSize, Size);
        swept.Place(centre, false);
        raised = new PixelWorldCanvas(parent, "净壤 · 翘起的焦层", RenderSortingLayerNames.Objects_4, 20,
            BankSize, BankSize, Size);
        raised.Place(centre, false);
    }

    /// <summary>沿实际路线移动原焦壳画层。</summary>
    internal void Place(Vector3 point, Vector3 size)
    {
        Vector2 centre = (Vector2)point + Vector2.up * point.z;
        ground.Place(centre, false);
        ground.SetWorldScale(size.x, size.y);
        swept?.Place(centre, false);
        raised?.Place(centre, false);
    }

    /// <summary>焦表错时向内收紧，内沿翘起时露出同为暗色的壳背。</summary>
    /// <param name="age">收拢阶段已经过的世界时间。</param>
    internal void Gather(float age)
    {
        float progress = age / CleanEarthCast.GatherTime;
        ground.Clear();
        for (int index = 0; index < Rims.Length; index++)
        {
            float curl = SmoothStep(0f, 1f, InverseLerp(.20f + index * .11f, .86f + index * .04f, progress));
            var (outward, halfWidth) = Rims[index];
            DrawRim(outward, halfWidth, Lerp(5.6f, 4.85f, curl), Lerp(3.15f, 1.5f, curl),
                Lerp(.1f, 2.55f, curl), SmoothStep(.38f, 1f, progress * 3.5f));
        }
        ground.Publish();
        if (raised != null) DrawRaised(age, SmoothStep(0f, 1f, progress), 0f);
    }

    /// <summary>成功后壳缘继续翻向格边，底下短暂见暖土，随后落屑并露回原版纹理。</summary>
    /// <param name="age">实际清除焦黑后经过的世界秒数。</param>
    internal void Turn(float age)
    {
        ground.Clear();
        float bed = .85f * (1f - SmoothStep(0f, 1f, InverseLerp(.075f, raised == null ? .19f : .68f, age)));
        if (raised != null && bed > 0f)
            ground.Box(.5f, .5f, 15f, 15f, WarmClay, bed * .83f);
        if (bed > 0f)
        {
            ground.Poly(Soil, bed, new(3f, 7f), new(5f, 5f), new(7f, 5f), new(9f, 4f),
                new(12f, 5f), new(13f, 7f), new(12f, 10f), new(10f, 10f), new(8f, 12f), new(5f, 11f));
            ground.Poly(Fresh, bed, new(4f, 7f), new(7f, 6f), new(9f, 6f), new(10f, 5f),
                new(12f, 6f), new(10f, 8f), new(8f, 8f), new(6f, 10f), new(5f, 9f));
            ground.Box(9f, 9f, 2f, 1f, Fresh, bed * .7f);
        }

        for (int index = 0; index < Rims.Length; index++)
        {
            float fold = PixelMotion.EaseOut(InverseLerp(0f, .095f + index * .018f, age));
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.065f, .18f + index * .012f, age));
            var (outward, halfWidth) = Rims[index];
            if (opacity > 0f)
                DrawRim(outward, halfWidth * Lerp(1f, .73f, fold), Lerp(4.85f, 6.2f, fold),
                    Lerp(1.5f, -.7f, fold), Lerp(2.55f, .25f, fold), opacity);
        }

        DrawCinders(age);
        ground.Publish();
        if (raised != null)
        {
            float release = Clamp01(age / GrandSettleTime);
            DrawRaised(CleanEarthCast.GatherTime + age, 1f, release);
        }
    }

    /// <summary>每岸的焦线向外滚动，厚尖翻到前方，暖土铺在后方并逐渐露回原地。</summary>
    /// <param name="age">此次翻壤从起手到现在的世界时间。</param>
    /// <param name="gather">原格焦层已收紧的比例。</param>
    /// <param name="release">确认清焦后，焦壳翻开再落土的比例。</param>
    private void DrawRaised(float age, float gather, float release)
    {
        var centre = Vector2.one * (BankSize * .5f);
        Vector2 along = new(-outward.y, outward.x);
        float growth = Clamp01((appearance.At(age, appearance.Seconds) - 1f) / 5f);
        float opening = growth * SmoothStep(0f, 1f, InverseLerp(.08f, .88f, gather));
        float roll = SmoothStep(0f, 1f, InverseLerp(0f, .83f, release));
        float settle = SmoothStep(0f, 1f, InverseLerp(.65f, 1f, release));
        float opacity = Clamp01(opening * 3f) * (1f - settle);
        float eachWidth = Lerp(6f, 125f, opening);
        float travel = opening * Lerp(16f, 142f, roll);
        float lift = opening * (8f + 41f * Sin(roll * PI));
        float slab = opening * (8f + 36f * Sin(roll * PI));
        float revealed = SmoothStep(0f, 1f, InverseLerp(0f, .28f, release));
        swept.Clear();
        raised.Clear();

        // 相邻尖缘共用端点；中段跑得快，两翼滞后，侧面保持弯弧而不是整条平移。
        const int teeth = 7;
        for (int index = 0; index < teeth; index++)
        {
            float left = 2f * index / teeth - 1f;
            float right = 2f * (index + 1) / teeth - 1f;
            float middle = (left + right) * .5f;
            float detail = PixelMotion.Noise(seed, index);
            Vector2 rimLeft = BankFront(left, centre, along, eachWidth, travel);
            Vector2 rimRight = BankFront(right, centre, along, eachWidth, travel);
            Vector2 tip = BankFront(middle, centre, along, eachWidth, travel)
                          + outward * (opening * (8f + detail * 12f));
            Vector2 rootLeft = centre + along * (left * eachWidth * .26f);
            Vector2 rootRight = centre + along * (right * eachWidth * .26f);
            float fade = opacity * Lerp(.60f, 1f, 1f - Abs(middle));
            float wake = fade * revealed;

            // 暖土沿前沿铺开，焦线随翻滚向外退；地块边界内的清焦反馈仍在独立画层。
            Vector2 seamLeft = Vector2.Lerp(rootLeft, rimLeft, .77f);
            Vector2 seamRight = Vector2.Lerp(rootRight, rimRight, .77f);
            swept.Poly(LoamShade, wake * .82f, rootLeft, seamLeft, seamRight, rootRight);
            swept.Poly(WarmClay, wake * .94f, Vector2.Lerp(rootLeft, seamLeft, .22f), seamLeft,
                seamRight, Vector2.Lerp(rootRight, seamRight, .16f));
            swept.Poly(ClayLip, wake * .72f, Vector2.Lerp(rootLeft, seamLeft, .63f), seamLeft,
                seamRight, Vector2.Lerp(rootRight, seamRight, .86f));
            swept.Poly(BurntFace, fade * .84f, seamLeft - outward * (opening * 5f), rimLeft, tip, rimRight,
                seamRight - outward * (opening * 6f));

            // 暗背、赭色断面和宽亮的内翻边同时围出立体土尖。
            Vector2 frontLeft = rimLeft - Vector2.up * lift;
            Vector2 frontRight = rimRight - Vector2.up * lift;
            Vector2 crest = tip - Vector2.up * (lift + opening * (10f + detail * 9f));
            Vector2 cut = outward * (slab * .48f) + Vector2.up * slab;
            raised.Poly(BurntRidge, fade, seamLeft, frontLeft, crest, frontRight, seamRight);
            raised.Poly(RockCut, wake, frontLeft, crest, frontRight, frontRight + cut * .83f,
                crest + cut, frontLeft + cut * .63f);
            raised.Poly(WarmClay, wake, frontLeft, crest, frontRight, frontRight + cut * .58f,
                crest + cut * .74f, frontLeft + cut * .43f);
            raised.Poly(ClayLip, wake, frontLeft, crest, frontRight, frontRight + cut * .27f,
                crest + cut * .38f, frontLeft + cut * .16f);

            float drop = InverseLerp(.57f + detail * .12f, .96f, release);
            if (drop > 0f)
            {
                Vector2 shard = crest + outward * (drop * opening * 28f) + Vector2.up * (drop * drop * 43f);
                raised.Poly(RockCut, fade * (1f - drop), shard - along * 5f, shard + along * 7f,
                    shard + Vector2.up * (5f + opening * 7f));
            }
        }
        swept.Publish();
        raised.Publish();
    }

    /// <summary>在从中央向两翼弯回的前沿上，取相邻土尖共用的位置。</summary>
    /// <param name="across">岸从左至右的位置，从负一到一。</param>
    /// <param name="centre">阵位画布的实际格心。</param>
    /// <param name="along">沿岸的画布方向。</param>
    /// <param name="width">此刻岸的半宽。</param>
    /// <param name="travel">此刻岸中间推过的地面距离。</param>
    private Vector2 BankFront(float across, Vector2 centre, Vector2 along, float width, float travel) =>
        centre + along * (across * width) + outward * (travel * (1f - across * across * .60f));

    /// <summary>按外侧贴地边和翘起的内沿勾出一段断壳，让壳背在翻卷中由宽变窄。</summary>
    /// <param name="outward">壳片朝向格边的方向。</param>
    /// <param name="halfWidth">壳片沿边缘展开的半宽。</param>
    /// <param name="reach">贴地边距格心的像素数。</param>
    /// <param name="depth">内沿距贴地边的水平像素数，翻过贴地边后为负。</param>
    /// <param name="lift">内沿抬高的像素数。</param>
    /// <param name="opacity">壳片当前的可见程度。</param>
    private void DrawRim(Vector2 outward, float halfWidth, float reach, float depth, float lift, float opacity)
    {
        Vector2 side = new(-outward.y, outward.x);
        Vector2 baseEdge = Middle + outward * reach;
        Vector2 lip = baseEdge - outward * depth - Vector2.up * lift;
        Vector2 left = baseEdge - side * halfWidth;
        Vector2 right = baseEdge + side * (halfWidth - .45f);
        Vector2 tipLeft = lip - side * (halfWidth - .65f);
        Vector2 tipRight = lip + side * (halfWidth - 1.1f) + outward * .72f;
        Vector2 kink = lip + side * .35f - outward * .55f;
        Vector2 lower = Vector2.up * (.65f + .16f * lift);

        ground.Poly(Char, opacity, left + lower, tipLeft, kink, tipRight, right,
            right + lower, baseEdge + outward * .6f + lower);
        ground.Poly(Cinder, opacity, left, tipLeft, kink, tipRight, right, baseEdge + outward * .6f);
        ground.Poly(Lip, opacity * .82f, Vector2.Lerp(tipLeft, kink, .15f), kink,
            Vector2.Lerp(kink, tipRight, .75f), Vector2.Lerp(right, tipRight, .56f),
            Vector2.Lerp(left, tipLeft, .68f));
    }

    /// <summary>少量小焦片从壳缘低低弹落，留在格内并很快散掉。</summary>
    /// <param name="age">真实翻土后经过的世界秒数。</param>
    private void DrawCinders(float age)
    {
        const int count = 4;
        for (int index = 0; index < count; index++)
        {
            Vector2 outward = Rims[index % Rims.Length].Outward;
            float noise = PixelMotion.Noise(seed, index);
            float progress = (age - Lerp(.025f, .065f, noise)) / Lerp(.115f, .18f, noise);
            if (progress < 0f || progress >= 1f) continue;

            float travel = PixelMotion.EaseOut(progress);
            Vector2 side = new(-outward.y, outward.x);
            Vector2 point = Middle + outward * Lerp(4.25f, 6.75f, travel) + side * Lerp(-1.7f, 1.7f, noise);
            point.y -= 1.15f * Sin(progress * PI);
            int width = index == 0 && progress < .45f ? 2 : 1;
            float opacity = .85f * (1f - SmoothStep(0f, 1f, InverseLerp(.38f, 1f, progress)));
            ground.Box(Round(point.x), Round(point.y), width, 1f, Cinder, opacity);
        }
    }

    /// <summary>结束时收走格心的全部临时像素。</summary>
    public void Dispose()
    {
        ground.Dispose();
        swept?.Dispose();
        raised?.Dispose();
    }
}
