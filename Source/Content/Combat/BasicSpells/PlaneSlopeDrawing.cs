using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以实色画出薄锋厚背的岩削，触边后露出折面并沿山缘飞散碎角。</summary>
internal sealed class PlaneSlopeDrawing : IDisposable
{
    /// <summary>每格像素数、画布大小和像素坐标的中心。</summary>
    private const int Density = 12, Width = 64, Height = 44;

    /// <summary>从深侧到断口的岩石本色和收尾岩粉。</summary>
    private const string Ink = "#302e29", Shade = "#514940", Body = "#797060", Vein = "#938570",
        Face = "#b2a18a", Fresh = "#dac5a5", Powder = "#b1a18b";

    /// <summary>脚下暗影与岩片分层，原版山缘仍由游戏绘制。</summary>
    private readonly PixelWorldCanvas shadow, stone;

    /// <summary>真实触边的切线、外侧、滑行方向和相机中的侧向。</summary>
    private readonly Vector2 along, outward, direction, widthAxis;

    /// <summary>图层中心的像素坐标和本次碎角种子。</summary>
    private readonly Vector2 middle;
    private readonly int seed;

    /// <summary>巨相的岩背会逐层折起再坍落。</summary>
    private readonly SpellAppearance appearance;
    private readonly float grandSize;

    /// <summary>把脚下画层固定到目标格边，岩片画层抬到实际挡面。</summary>
    /// <param name="parent">本次施放所属画层根。</param>
    /// <param name="touch">准确的地图触边位置。</param>
    /// <param name="along">岩削从山缘擦过的方向。</param>
    /// <param name="outward">山缘朝外的方向。</param>
    /// <param name="direction">岩削到达触点的来向。</param>
    /// <param name="height">原版挡面在当前世界的实际高度。</param>
    /// <param name="seed">本次施放固定的种子。</param>
    /// <param name="appearance">横向岩床和层叠岩背的生长设定。</param>
    internal PlaneSlopeDrawing(Transform parent, Vector2 touch, Vector2 along, Vector2 outward,
        Vector2 direction, float height, int seed, SpellAppearance appearance)
    {
        this.along = along;
        this.outward = outward;
        this.direction = direction;
        this.seed = seed;
        this.appearance = appearance;
        grandSize = Clamp(appearance.Target, 1f, 4f);
        widthAxis = new Vector2(direction.y, -direction.x);
        if (widthAxis.y > 0f) widthAxis = -widthAxis;
        int width = grandSize > 1f ? 248 : Width;
        int canvasHeight = grandSize > 1f ? 228 : Height;
        middle = new Vector2(width * .5f, canvasHeight * .5f);
        shadow = new PixelWorldCanvas(parent, "削坡 · 岩影", RenderSortingLayerNames.EffectsBack_3, 0, width, canvasHeight, Density);
        stone = new PixelWorldCanvas(parent, "削坡 · 岩面", RenderSortingLayerNames.Objects_4, -105, width, canvasHeight, Density);
        shadow.Place(touch, false);
        stone.Place(touch + Vector2.up * height, false);
    }

    /// <summary>从暗侧折起一片岩石，再加速贴到山缘，前锋降到实际触边处。</summary>
    /// <param name="elapsed">已经经过的世界秒数。</param>
    internal void Approach(float elapsed)
    {
        float gather = SmoothStep(0f, 1f, InverseLerp(.015f, PlaneSlopeCast.ReleaseTime, elapsed));
        float travel = InverseLerp(PlaneSlopeCast.ReleaseTime, PlaneSlopeCast.ContactTime, elapsed);
        travel *= travel;
        Vector2 nose = -direction * (1.02f * (1f - travel));
        float lift = Lerp(.28f, 0f, travel);
        PaintApproach(gather, travel, nose, lift, elapsed);
    }

    internal void Place(Vector3 nose, float surface, Vector3 size)
    {
        shadow.Place(nose, false);
        stone.Place((Vector2)nose + Vector2.up * (surface + nose.z), false);
        shadow.SetWorldScale(size.x, size.y);
        stone.SetWorldScale(size.x, size.y);
    }

    internal void PaintApproach(float gather, float travel, Vector2 nose, float lift, float elapsed = 0f)
    {
        shadow.Clear();
        stone.Clear();
        float length = Lerp(.27f, 1.05f, gather) + .16f * travel;
        float width = Lerp(.125f, .31f, gather) - .055f * travel;
        if (grandSize > 1f)
        {
            float growth = GrandGrowth(elapsed);
            float span = growth - 1f;
            DrawRockBed(nose, span, gather, 0f);
            DrawTerraces(nose, lift, growth, gather, 0f);
            DrawBlade(nose, lift, length * growth + .45f * span, width + .47f * span,
                .21f + .92f * span, Lerp(.5f, 1f, gather), false);
            Publish();
            return;
        }

        GroundShadow(nose, length, width, gather);
        DrawBlade(nose, lift, length, width, Lerp(.09f, .31f, gather) - .1f * travel,
            Lerp(.5f, 1f, gather), false);
        Publish();
    }

    /// <summary>前锋在真实触边处断开，岩片向外收短，碎角沿边离开。</summary>
    /// <param name="age">自真实降地起经过的世界秒数。</param>
    internal void Settle(float age)
    {
        shadow.Clear();
        stone.Clear();
        float recoil = SmoothStep(0f, 1f, InverseLerp(0f, .20f, age));
        float solid = 1f - SmoothStep(0f, 1f, InverseLerp(.085f, .24f, age));
        Vector2 nose = (outward * .19f + along * .34f) * recoil;
        if (grandSize > 1f) DrawRubble(age);
        if (solid > 0f)
        {
            float flank = grandSize > 1f ? (GrandGrowth(PlaneSlopeCast.ContactTime) - 1f) * (1f - recoil) : 0f;
            GroundShadow(nose, (1.21f - .66f * recoil) * (1f + flank), .255f + .36f * flank, solid);
            if (flank > 0f) DrawTerraces(nose, .09f * recoil, 1f + flank, solid, recoil);
            DrawBlade(nose, .09f * recoil, (1.21f - .66f * recoil) * (1f + flank) + .45f * flank,
                .255f - .09f * recoil + .47f * flank, .21f + .06f * recoil + .92f * flank, solid, true);
        }
        DrawChips(age);
        Publish();
    }

    /// <summary>按本次施术时间折起岩背，限制在画布能收下的尺度内。</summary>
    /// <param name="elapsed">施放后的世界秒数。</param>
    private float GrandGrowth(float elapsed) => Clamp(appearance.At(elapsed, appearance.Seconds), 1f, grandSize);

    /// <summary>地面的暗岩床从真实切口附近向外展开，露出向前合拢的两块楔面。</summary>
    /// <param name="nose">岩刃尖端相对于切口的位置。</param>
    /// <param name="span">向场外铺开的幅度。</param>
    /// <param name="alpha">岩床可见程度。</param>
    /// <param name="recoil">触山后回撤的程度。</param>
    private void DrawRockBed(Vector2 nose, float span, float alpha, float recoil)
    {
        if (span <= 0f) return;
        Vector2 corner = nose + outward * (2.05f * span);
        Vector2 left = corner - along * (1.23f * span);
        Vector2 right = corner + along * (.82f * span);
        Vector2 tip = nose + outward * (.12f + .42f * recoil);
        Vector2 seam = Vector2.Lerp(tip, corner, .68f);
        shadow.Poly(Ink, alpha * .69f, At(tip, 0f), At(left, 0f), At(corner, 0f), At(right, 0f));
        shadow.Poly(Shade, alpha * .65f, At(tip, 0f), At(left, 0f), At(seam, 0f));
        shadow.Poly(Body, alpha * .54f, At(tip, 0f), At(seam, 0f), At(right, 0f));
    }

    /// <summary>在大岩刃后面逐层折起岩背，保留断层之间的暗缝。</summary>
    /// <param name="nose">前锋相对真实切口的地面位置。</param>
    /// <param name="lift">前锋离实际触边的高度。</param>
    /// <param name="growth">岩刃当前展开程度。</param>
    /// <param name="alpha">仍然可见的材质强度。</param>
    /// <param name="recoil">成功触边后的回折程度。</param>
    private void DrawTerraces(Vector2 nose, float lift, float growth, float alpha, float recoil)
    {
        float span = growth - 1f;
        for (int layer = 2; layer >= 0; layer--)
        {
            float raised = SmoothStep(0f, 1f, InverseLerp(.12f + layer * .40f, 1.5f + layer * .34f, span));
            if (raised <= 0f) continue;
            float offset = (layer + 1) * .34f * span;
            Vector2 front = nose - direction * (.30f + offset) + outward * offset;
            float shoulder = raised * (.48f + layer * .46f) * span * (1f - recoil);
            Vector2 lip = At(front, lift + shoulder);
            Vector2 heel = At(front - direction * (.54f * growth), lift + shoulder * .32f);
            Vector2 crest = At(front - direction * (.36f * growth) + outward * (.30f * span), lift + shoulder + .16f);
            Vector2 basePoint = At(front + outward * (.61f * span), lift + shoulder * .18f);
            stone.Poly(Ink, alpha * raised, lip, crest, heel, basePoint);
            stone.Poly(Shade, alpha * raised, lip, basePoint, heel);
            stone.Poly(layer == 2 ? Body : Vein, alpha * raised, lip, crest, heel);
            stone.Bar(lip, Vector2.Lerp(crest, heel, .22f), .55f, Face, alpha * raised);
        }
    }

    /// <summary>确认降地后，接触处抛起三块厚岩，依次落回外侧岩床并散尽。</summary>
    /// <param name="age">自实际降地起经过的世界秒数。</param>
    private void DrawRubble(float age)
    {
        float span = GrandGrowth(PlaneSlopeCast.ContactTime) - 1f;
        float bed = SmoothStep(.90f, 0f, InverseLerp(.25f, .67f, age));
        DrawRockBed(Vector2.zero, span * (1f - .46f * InverseLerp(0f, .67f, age)), bed, 1f);
        for (int shard = 2; shard >= 0; shard--)
        {
            float time = InverseLerp(shard * .045f, .50f + shard * .05f, age);
            if (time <= 0f) continue;
            float solid = 1f - SmoothStep(0f, 1f, InverseLerp(.59f, .70f, age));
            Vector2 foot = outward * (span * (.16f + shard * .31f) * time)
                + along * ((shard - 1) * span * .46f * time);
            float lift = 4f * time * (1f - time) * (.56f + shard * .21f) * span;
            float size = (.26f + shard * .095f) * span * (1f - .28f * time);
            Vector2 peak = At(foot - along * (.32f * size), lift + size * .69f);
            Vector2 edge = At(foot + along * size, lift + size * .17f);
            Vector2 heel = At(foot + outward * size, lift);
            Vector2 back = At(foot - along * (.85f * size), lift + size * .14f);
            stone.Poly(Ink, solid, peak, edge, heel, back);
            stone.Poly(Face, solid, peak, edge, back);
            stone.Poly(Shade, solid, edge, heel, back);
        }
    }

    /// <summary>前锋、后棱和两块断面共用同一组点，遮住的厚背仍留深色。</summary>
    /// <param name="nose">前锋相对触点的地面位置。</param>
    /// <param name="lift">前锋高于触边的距离。</param>
    /// <param name="length">岩片从前锋到厚背的长度。</param>
    /// <param name="width">岩片的半宽。</param>
    /// <param name="thickness">厚背最高处。</param>
    /// <param name="alpha">岩片当前可见程度。</param>
    /// <param name="split">触边后变成缺角断口。</param>
    private void DrawBlade(Vector2 nose, float lift, float length, float width, float thickness, float alpha, bool split)
    {
        Vector2 tip = At(nose, lift);
        Vector2 near = At(nose - direction * (.30f * length) + widthAxis * (.54f * width), lift + .04f);
        Vector2 heel = At(nose - direction * (.72f * length) + widthAxis * width, lift + thickness * .12f);
        Vector2 back = At(nose - direction * length + widthAxis * (.46f * width), lift + thickness * .45f);
        Vector2 crest = At(nose - direction * (.73f * length) - widthAxis * (.51f * width), lift + thickness);
        Vector2 far = At(nose - direction * (.45f * length) - widthAxis * width, lift + thickness * .77f);
        Vector2 bevel = At(nose - direction * (.21f * length) - widthAxis * (.43f * width), lift + thickness * .45f);
        Vector2 fold = At(nose - direction * (.58f * length) + widthAxis * (.26f * width), lift + thickness * .58f);
        if (split) tip = Vector2.Lerp(tip, near, .37f);

        stone.Poly(Ink, alpha, back, crest, far, bevel, tip, near, heel);
        stone.Poly(Shade, alpha, Vector2.Lerp(back, crest, .15f), fold, near, heel);
        stone.Poly(Body, alpha, back, crest, far, fold);
        stone.Poly(Vein, alpha, far, bevel, near, fold);
        stone.Poly(Face, alpha, far, bevel, tip, near, Vector2.Lerp(fold, far, .39f));
        if (split || length > .75f)
            stone.Bar(Vector2.Lerp(bevel, far, .16f), tip, .52f, split ? Fresh : Face, alpha);
    }

    /// <summary>接触边短促露出浅色新断面，大小不同的石角从这条边先后脱开。</summary>
    /// <param name="age">自真实降地起经过的世界秒数。</param>
    private void DrawChips(float age)
    {
        float cut = 1f - InverseLerp(.02f, .105f, age);
        if (cut > 0f)
        {
            stone.Bar(At(-along * .34f, 0f), At(along * .17f, 0f), .85f, Shade, cut);
            stone.Bar(At(-along * .18f, .035f), At(along * .13f, 0f), .58f, Fresh, cut);
        }

        int stoneCount = grandSize > 1f ? 10 : 6;
        for (int index = 0; index < stoneCount + 5; index++)
        {
            float scatter = PixelMotion.Noise(seed, index * 3);
            float kick = PixelMotion.Noise(seed, index * 3 + 1);
            float spin = PixelMotion.Noise(seed, index * 3 + 2);
            float time = age - .028f * scatter;
            float life = Lerp(.21f, .405f, spin);
            if (time < 0f || time >= life) continue;
            float fade = 1f - InverseLerp(life * .57f, life, time);
            Vector2 foot = along * (Lerp(-.30f, .16f, scatter) + time * Lerp(-1.05f, 2.35f, scatter))
                + outward * (time * Lerp(.5f, 2.65f, kick));
            float lift = Max(0f, time * (Lerp(.9f, 2.4f, spin) - time * 5f));
            if (grandSize > 1f)
            {
                foot += outward * (time * grandSize * kick) + along * (time * (scatter - .5f) * grandSize);
                lift += Max(0f, time * (grandSize * Lerp(1.2f, 2.2f, spin) - time * 15f));
            }
            Vector2 point = At(foot, lift);
            if (index >= stoneCount)
            {
                stone.Box(point.x, point.y, 1f + Floor(spin * 2f), 1f, Powder, fade * .72f);
                continue;
            }

            float size = Lerp(1.25f, grandSize > 1f ? 5f : 2.6f, kick);
            float angle = spin * 6f + time * Lerp(-12f, 13f, kick);
            Vector2 axis = new(Cos(angle), Sin(angle));
            Vector2 edge = new(-axis.y, axis.x);
            stone.Poly(Ink, fade, point + axis * size, point + edge * size * .68f,
                point - axis * size, point - edge * size * .49f);
            stone.Poly(kick > .5f ? Face : Vein, fade, point + axis * size,
                point + edge * size * .68f, point - axis * (.58f * size));
        }
    }

    /// <summary>暗影贴在岩削外侧的地面，给原版地形边缘留出位置。</summary>
    /// <param name="nose">岩削前锋的地面位置。</param>
    /// <param name="length">本拍的岩削长度。</param>
    /// <param name="width">本拍的岩削半宽。</param>
    /// <param name="alpha">本拍的可见程度。</param>
    private void GroundShadow(Vector2 nose, float length, float width, float alpha)
    {
        Vector2 head = nose + outward * .19f;
        Vector2 tail = head - direction * length;
        shadow.Poly(Ink, alpha * .45f, At(head, 0f), At(head - direction * (.33f * length) + outward * width, 0f),
            At(tail + outward * (.80f * width), 0f), At(tail, 0f));
    }

    /// <summary>把地面位置和高度投到本张像素画布上。</summary>
    /// <param name="point">相对实际接点的地面位置。</param>
    /// <param name="lift">高于当前画层基准的距离。</param>
    private Vector2 At(Vector2 point, float lift) =>
        middle + new Vector2(point.x * Density, -(point.y + lift) * Density);

    /// <summary>将脚下和岩片交给原版相机。</summary>
    private void Publish()
    {
        shadow.Publish();
        stone.Publish();
    }

    /// <summary>施放结束或换世界时回收两张画层。</summary>
    public void Dispose()
    {
        stone.Dispose();
        shadow.Dispose();
    }
}
