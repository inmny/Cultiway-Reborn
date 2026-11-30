using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用一片实色影布的薄面、暗厚根和窄冷边画出展开与回折。</summary>
internal sealed partial class DuskLullCast
{
    private DuskLullDrawing drawing;

    private void CreateDrawing() => drawing = Own(new DuskLullDrawing(Root, appearance.Target > 1f));

    private void Draw()
    {
        float last = resolvedAt < 0f ? time : resolvedAt;
        float gather = SmoothStep(0f, 1f, Clamp01(last / GatherTime));
        float progress = resolvedAt < 0f ? 0f : Clamp01((time - resolvedAt) / (slept ? SettleDuration : FoldTime));
        drawing.Draw(edge, heading, Vector3.one, gather, opening, progress, slept,
            appearance.At(last, appearance.Seconds) - 1f,
            releasedAt < 0f ? 0f : Vector2.Distance(launch, edge), last);
    }
}

internal sealed class DuskLullDrawing : IDisposable
{
    /// <summary>把一片影布的画层留在原版人物附近。</summary>
    private const int Density = 16, Size = 64;
    /// <summary>远景幕布的留边，覆盖最长幕尾和离地折顶。</summary>
    private const int GrandSize = 768;

    /// <summary>从深色边界到最窄的冷色受光缘。</summary>
    private const string Outline = "#21162e", RootSide = "#392748", Underside = "#4e3764",
        Cloth = "#66507e", TurningFace = "#876fa2", ColdHem = "#a6afd1";

    /// <summary>地上暗根在人物下方，飘动的布面在腿脚附近。</summary>
    private readonly PixelWorldCanvas ground, cloth;
    private readonly bool grand;

    /// <summary>画布随这一次施放一同退出。</summary>
    internal DuskLullDrawing(Transform root, bool grand = false)
    {
        this.grand = grand;
        int size = grand ? GrandSize : Size;
        ground = new PixelWorldCanvas(root, "暮眠 · 暗根",
            RenderSortingLayerNames.EffectsBack_3, 0, size, size, Density);
        cloth = new PixelWorldCanvas(root, "暮眠 · 薄布",
            RenderSortingLayerNames.EffectsTop_5, 0, size, size, Density);
    }

    /// <summary>布角先挑开，翻出厚侧，最后贴着实际触点折落。</summary>
    internal void Draw(Vector3 edge, Vector2 heading, Vector3 size, float gather, float opening,
        float progress, bool slept, float gain = 0f, float travel = 0f, float last = 0f)
    {
        if (grand)
        {
            DrawGrand(edge, heading, slept, gain, travel, last, gather, progress);
            return;
        }
        float fold = SmoothStep(0f, 1f, progress);
        float loosen = SmoothStep(0f, 1f, opening);
        float opacity = (.52f + .48f * gather) * (1f - fold * fold);
        float length = Lerp(.34f, 1.06f, Max(gather * .36f, loosen)) * (1f - .78f * fold);
        float width = Lerp(.09f, .28f, Max(gather * .43f, loosen)) * (1f - .68f * fold);
        float lift = edge.z * (1f - fold);
        float roll = Sin(loosen * PI) * (1f - fold);
        float curl = .08f * loosen + fold * (slept ? .35f : .24f);
        Vector2 axis = new(heading.x, -heading.y);
        Vector2 across = new(-axis.y, axis.x);
        Vector2 point = edge;
        Vector2 canvasCentre = Vector2.one * (Size * .5f);

        float plane = Sqrt(size.x * size.y);
        ground.SetWorldScale(plane);
        cloth.SetWorldScale(plane);
        float heightScale = size.z / plane;
        ground.Place(Snap(point), false);
        cloth.Place(Snap(point), false);
        ground.Clear();
        cloth.Clear();

        Vector2 At(float back, float side, float height = 0f) =>
            canvasCentre + Density * (axis * -back + across * side - Vector2.up * (height * heightScale));

        ground.Poly(Outline, .48f * opacity, At(.01f, 0f), At(length * .35f, -width * .62f),
            At(length * .88f, -width * .21f), At(length, width * .10f), At(length * .39f, width * .62f));

        Vector2 front = At(0f, 0f, lift);
        Vector2 lip = At(length * .14f, -width * .83f, lift + .12f * roll);
        Vector2 shoulder = At(length * .55f, -width, lift * .60f + .12f * roll);
        Vector2 heel = At(length, -width * .30f + curl * .36f, lift * .25f);
        Vector2 notch = At(length * .75f, width * .16f + curl * .31f, lift * .22f);
        Vector2 low = At(length * .62f, width * .81f, lift * .20f);
        Vector2 crease = At(length * (.41f + .27f * fold), width * .12f + curl * .38f, lift * .74f);
        Vector2 thick = Vector2.up * (1f + loosen * .9f) * (1f - .58f * fold);
        Vector2 rolled = At(length * .22f, width * .72f + curl * .38f, lift * .62f);

        cloth.Poly(Outline, opacity, front, lip, shoulder, heel, heel + thick,
            notch + thick, low + thick, rolled + thick);
        cloth.Poly(RootSide, opacity, heel, notch, low, rolled, rolled + thick * .77f,
            low + thick * .81f, notch + thick, heel + thick * .77f);
        cloth.Poly(Underside, opacity, front, crease, heel, notch, low, rolled);
        cloth.Poly(Cloth, opacity, front, lip, shoulder, heel, crease);
        cloth.Poly(TurningFace, opacity, lip, shoulder, crease, front);
        cloth.Poly(ColdHem, opacity * (1f - fold), lip, front, crease * .25f + front * .75f,
            lip * .75f + crease * .25f);
        if (slept && progress > .48f)
        {
            Vector2 scrap = At(length * .44f, width + .14f * fold);
            ground.Box(Floor(scrap.x), Floor(scrap.y), 2f, 1f, Underside, opacity);
        }

        ground.Publish();
        cloth.Publish();
    }

    /// <summary>暮幕由实际前缘牵开。地面铺出扇形布影，七道布褶提起后从两角落回触点。</summary>
    private void DrawGrand(Vector3 edge, Vector2 heading, bool slept, float gain, float travel,
        float last, float gather, float progress)
    {
        float spread = SmoothStep(0f, 1f, Clamp01(travel / 1.6f));
        float fall = SmoothStep(0f, 1f, Clamp01(progress * 1.65f));
        float fold = SmoothStep(0f, 1f, Clamp01((progress - .24f) / .76f));
        float opacity = (.48f + gather * .52f) * (1f - fold * fold);
        float length = (.26f + travel * .94f + gain * (.45f * gather + 1.03f * spread)) * (1f - .95f * fold);
        float width = (.13f + gain * (.37f * gather + 1.12f * spread)) * (1f - .94f * fold);
        float lift = (edge.z + gain * (.44f * gather + 1.54f * spread)) * (1f - fall);
        Vector2 point = edge;
        Vector2 axis = new(heading.x, -heading.y);
        Vector2 across = new(-axis.y, axis.x);
        Vector2 centre = Vector2.one * (GrandSize * .5f);
        float ripple = Sin(last * 13f);

        ground.Place(Snap(point), false);
        cloth.Place(Snap(point), false);
        ground.Clear();
        cloth.Clear();

        Vector2 At(float back, float side, float height = 0f) =>
            centre + Density * (-axis * back + across * side - Vector2.up * height);

        ground.Poly(Outline, opacity * .83f, At(0f, 0f), At(length * .48f, -width * .78f),
            At(length, -width), At(length * .84f, 0f), At(length, width), At(length * .48f, width * .78f));
        ground.Poly(ColdHem, opacity, At(0f, 0f), At(.23f, -width * .27f),
            At(.12f, 0f), At(.23f, width * .27f));

        for (int pleat = 0; pleat < 7; pleat++)
        {
            float left = (pleat - 3.5f) / 3.5f, right = (pleat - 2.5f) / 3.5f;
            float middle = (left + right) * .5f;
            float crest = lift * Lerp(.58f, 1f, 1f - Abs(middle));
            float billow = .08f * ripple * middle;
            Vector2 front = At(0f, 0f, edge.z * (1f - fall));
            Vector2 farRidge = At(length * .40f, left * width * .72f, crest * (.78f + billow));
            Vector2 nearRidge = At(length * .48f, right * width * .72f, crest * (.73f - billow));
            Vector2 seam = At(length * .64f, middle * width * .87f, crest);
            Vector2 farHem = At(length * (.86f + .13f * Abs(left)), left * width, crest * .12f);
            Vector2 nearHem = At(length * (.86f + .13f * Abs(right)), right * width, crest * .12f);
            Vector2 drop = Vector2.up * (1f + gain * .8f) * (1f - fold);

            ground.Poly(RootSide, opacity * .77f, At(0f, 0f), At(length * .88f, left * width * .89f),
                At(length * .78f, middle * width), At(length * .88f, right * width * .89f));
            cloth.Poly(Outline, opacity, front, farRidge, farHem, farHem + drop, nearHem + drop, nearRidge);
            cloth.Poly(RootSide, opacity, farHem, nearHem, nearHem + drop, farHem + drop);
            cloth.Poly(Cloth, opacity, front, farRidge, farHem, nearHem, seam);
            cloth.Poly(TurningFace, opacity, front, seam, nearHem, nearRidge);
            cloth.Poly(ColdHem, opacity * (.83f - .26f * Abs(middle)), farRidge, seam,
                Vector2.Lerp(seam, nearHem, .29f), Vector2.Lerp(farRidge, farHem, .19f));
            // 回卷时先露出下缘的一截暗缝，再让整块折面贴地。
            Vector2 farStitch = Vector2.Lerp(farRidge, farHem, .77f);
            Vector2 nearStitch = Vector2.Lerp(seam, nearHem, .69f);
            cloth.Poly(Underside, opacity * spread, farStitch, nearStitch,
                Vector2.Lerp(nearStitch, nearHem, .17f), Vector2.Lerp(farStitch, farHem, .33f));
        }

        if (slept)
        {
            float hem = width * fold;
            ground.Poly(TurningFace, opacity, At(0f, 0f), At(.36f * fold, -hem),
                At(.47f * fold, 0f), At(.36f * fold, hem));
        }

        ground.Publish();
        cloth.Publish();
    }

    public void Dispose()
    {
        ground.Dispose();
        cloth.Dispose();
    }

    /// <summary>贴到原版地图的整像素位置。</summary>
    /// <param name="point">实际影布前缘在地面的投影。</param>
    private static Vector2 Snap(Vector2 point) =>
        new Vector2(Round(point.x * Density), Round(point.y * Density)) / Density;
}
