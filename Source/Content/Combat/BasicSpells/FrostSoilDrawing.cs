using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短冰息压到格内后，深蓝薄面撑开，晶脊从触点依次立起再伏回原版冻层。</summary>
internal sealed class FrostSoilDrawing : IDisposable
{
    /// <summary>空中画布留给下落的冰息，地面画布恰好盖住一个原版格。</summary>
    private const int Density = 20;

    /// <summary>单个格心上方留给高晶的画面范围和投影偏移。</summary>
    private const int CrownWidth = 864, CrownHeight = 480;
    private const float CrownLift = 6.4f;

    /// <summary>冰息的暗侧、透光面、窄亮边与晶尖。</summary>
    private const string Dark = "#214663", Face = "#4B93B4", Edge = "#9CD8EA", Tip = "#ECFAFC";

    /// <summary>每道晶片在触点附近的纵向、横向像素位置，和起立时差与高度。</summary>
    private static readonly (float Forward, float Across, float Delay, float Height)[] Ridges =
    {
        (.4f, -.4f, .00f, 4.6f),
        (2.1f, 2.5f, .08f, 3.7f),
        (3.9f, -2.5f, .15f, 4.9f),
        (6.0f, .9f, .22f, 3.6f),
        (-2.4f, -1.6f, .24f, 2.7f),
        (6.5f, 4.8f, .30f, 2.4f)
    };

    /// <summary>空中冰息可跨过地格，触地效果裁在选中格里。</summary>
    private readonly PixelWorldCanvas air, ground;

    /// <summary>只有巨相另画高晶，地面冰纹仍裁在真正冻结的格内。</summary>
    private readonly PixelWorldCanvas crown;
    private readonly SpellAppearance appearance;

    /// <summary>原寸冰息和远景冰息各用适合自身投影的画布。</summary>
    private readonly int airSize;

    /// <summary>位置保持在原版格心，触点在格内另算。</summary>
    private Vector2 centre;

    /// <summary>构造本次施放的画布，并让高晶沿格心向上展开。</summary>
    /// <param name="parent">施放所属的世界根节点。</param>
    /// <param name="centre">实际选中的格心。</param>
    /// <param name="appearance">高晶的大小与长成时间。</param>
    internal FrostSoilDrawing(Transform parent, Vector2 centre, SpellAppearance appearance)
    {
        this.centre = centre;
        this.appearance = appearance;
        airSize = appearance.Target > 1f ? 200 : 48;
        air = new PixelWorldCanvas(parent, "结霜 · 冰息", RenderSortingLayerNames.EffectsTop_5, 1,
            airSize, airSize, Density);
        ground = new PixelWorldCanvas(parent, "结霜 · 结晶", RenderSortingLayerNames.Objects_4, -94,
            Density, Density, Density);
        ground.Place(centre, false);
        if (appearance.Target > 1f)
        {
            crown = new PixelWorldCanvas(parent, "结霜 · 冰晶高脊", RenderSortingLayerNames.EffectsTop_5, -1,
                CrownWidth, CrownHeight, Density);
            crown.Place(centre + Vector2.up * CrownLift, false);
        }
    }

    /// <summary>把霜晶限定在实际冻结的那一格。</summary>
    internal void PlaceGround(Vector2 point)
    {
        centre = point;
        ground.Place(point, false);
        crown?.Place(point + Vector2.up * CrownLift, false);
    }

    /// <summary>改变冰息外观尺寸，不扩大地块选择。</summary>
    internal void SetBreathSize(Vector3 size) => air.SetWorldScale(size.x, size.z);

    /// <summary>两丝冷气从嘴边合拢，留出清楚的出手前一拍。</summary>
    /// <param name="point">实际嘴边的地图位置与高度。</param>
    /// <param name="direction">冰息来向。</param>
    /// <param name="progress">吸气经过的比例。</param>
    internal void Gather(Vector3 point, Vector2 direction, float progress)
    {
        PlaceAir(Project(point));
        Vector2 along = ScreenDirection(direction);
        Vector2 across = new(-along.y, along.x);
        Vector2 core = Vector2.one * (airSize * .5f);
        float spread = Lerp(4.5f, .7f, progress);
        float opacity = Sin(progress * PI * .76f);
        if (crown != null && appearance.Target > 4f)
        {
            float rim = Lerp(67f, 13f, SmoothStep(0f, 1f, progress));
            Vector2 left = core + along * (rim * .8f) - across * rim;
            Vector2 right = core + along * rim + across * (rim * .65f);
            Vector2 throat = core + along * (rim * .37f);
            air.Poly(Dark, opacity, left, core, right, core + along * rim * .63f);
            air.Poly(Face, opacity, left, core, throat);
            air.Poly(Edge, opacity, throat, core, right);
            air.Bar(left, throat, 3f, Tip, opacity);
        }
        air.Bar(core + along * (spread + 1f) - across * spread, core, .7f, Face, opacity);
        air.Bar(core + along * (spread + 2f) + across * spread * .6f, core, .7f, Edge, opacity);
        air.Disc(core, 1.3f, 1f, Tip, progress * .78f);
        air.Publish();
    }

    /// <summary>短息离嘴后变成有暗腹的两片，前缘在接近地面时压宽。</summary>
    /// <param name="tail">冰息尾部的实际位置。</param>
    /// <param name="front">冰息前缘的实际位置。</param>
    /// <param name="direction">平面来向，供正好重叠的一帧使用。</param>
    /// <param name="progress">冰息行进的比例。</param>
    internal void Breath(Vector3 tail, Vector3 front, Vector2 direction, float progress) =>
        DrawAir(tail, front, direction,
            crown == null ? Lerp(1.4f, 4.2f, progress) : Lerp(17f, 44f, progress), progress, 1f);

    /// <summary>冰息提前失去目标时，在当前停点卷短并消失。</summary>
    /// <param name="stop">冰息实际停住的位置和离地高度。</param>
    /// <param name="direction">当时的来向。</param>
    /// <param name="progress">空收经过的比例。</param>
    internal void Empty(Vector3 stop, Vector2 direction, float progress)
    {
        float remaining = 1f - progress;
        DrawAir(stop - (Vector3)(direction * (.35f * remaining)), stop, direction,
            2.6f * remaining, .8f, remaining);
    }

    /// <summary>在真实触点先压开暗蓝冰面，再逐片提亮立脊，最后露回冻层。</summary>
    /// <param name="contact">原版冻结实际发生的平面位置。</param>
    /// <param name="direction">触地时的冰息来向。</param>
    /// <param name="age">确认冻结后经过的秒数。</param>
    /// <param name="duration">本次结晶从展开到回落的秒数。</param>
    internal void Settle(Vector2 contact, Vector2 direction, float age, float duration)
    {
        if (age == 0f)
        {
            air.Clear();
            air.Publish();
        }
        ground.Clear();

        float progress = age / duration;
        Vector2 offset = (contact - centre) * Density;
        Vector2 across = new(-direction.y, direction.x);
        DrawFilm(offset, direction, across, progress);
        Vector2 origin = Vector2.one * (Density * .5f) + ScreenDirection(offset);
        if (crown != null) DrawCrown(origin, ScreenDirection(direction), age, progress);
        foreach (var ridge in Ridges)
        {
            Vector2 root = origin + ScreenDirection(direction * ridge.Forward + across * ridge.Across);
            DrawRidge(root, ridge.Height, ridge.Delay, progress);
        }
        ground.Publish();
    }

    /// <summary>冰纹先爬完整格，主脊抬起大片暗蓝晶面，两侧晶叉错时翻亮，最后一同伏回根部。</summary>
    /// <param name="origin">实际冰息触点在单格画布的位置。</param>
    /// <param name="along">冰息来向在屏幕上的方向。</param>
    /// <param name="age">确认冻结后经过的秒数。</param>
    /// <param name="progress">当前结晶动作的进度。</param>
    private void DrawCrown(Vector2 origin, Vector2 along, float age, float progress)
    {
        float reach = SmoothStep(0f, 1f, InverseLerp(0f, .24f, progress));
        float recession = 1f - SmoothStep(0f, 1f, InverseLerp(.57f, 1f, progress));
        Vector2 across = new(-along.y, along.x);
        Vector2 centreOfTile = Vector2.one * (Density * .5f);
        ground.Poly(Dark, .86f * reach * recession,
            Vector2.Lerp(origin, centreOfTile - along * 8f, reach),
            Vector2.Lerp(origin, centreOfTile - across * 9f, reach),
            Vector2.Lerp(origin, centreOfTile + along * 9f, reach),
            Vector2.Lerp(origin, centreOfTile + across * 8f, reach));
        float trace = reach * recession;
        ground.Bar(origin, Vector2.Lerp(origin, centreOfTile + along * 8f, reach), 2f, Edge, trace);
        ground.Bar(origin, Vector2.Lerp(origin, centreOfTile - across * 7f, reach), 1.4f, Face, trace);
        ground.Bar(origin, Vector2.Lerp(origin, centreOfTile + across * 7f, reach), 1.4f, Face, trace);

        crown.Clear();
        Vector2 baseCentre = new(CrownWidth * .5f, CrownHeight * .5f + CrownLift * Density);
        Vector2 foot = baseCentre + origin - centreOfTile;
        float size = appearance.At(age, appearance.Seconds);
        float height = Min(265f, 37f * size);
        float rise = SmoothStep(0f, 1f, InverseLerp(0f, .25f, progress));
        float forkRise = SmoothStep(0f, 1f, InverseLerp(.08f, .34f, progress));
        float spread = Min(322f, 46f * size) * reach * recession;
        Vector2 InsideCell(Vector2 root) => new(
            Clamp(root.x, baseCentre.x - 5f, baseCentre.x + 5f),
            Clamp(root.y, baseCentre.y - 8f, baseCentre.y + 8f));
        DrawFacet(InsideCell(foot + along * 4f - across * 3f), height * .60f * forkRise * recession,
            5f * reach, spread * .21f, -spread * (1f + .08f * along.x), recession);
        DrawFacet(foot, height * rise * recession, 7f * reach, spread * .19f,
            spread * (.07f + .11f * along.x), recession);
        DrawFacet(InsideCell(foot + across * 4f), height * .48f * forkRise * recession,
            4f * reach, spread * .24f, spread * (1f + .10f * along.x), recession);
        crown.Publish();
    }

    /// <summary>每片高晶由压住根部的暗面和透光窄面组成，沿各自的斜角拔高。</summary>
    /// <param name="foot">晶片在高晶画布的根部位置。</param>
    /// <param name="height">当前可见的晶片高度。</param>
    /// <param name="rootWidth">贴地根部的宽度，限制在冻结格内。</param>
    /// <param name="shoulder">离地晶肩的宽度。</param>
    /// <param name="lean">顶部在水平方向偏移的目标像素数。</param>
    /// <param name="opacity">晶面在回落时的可见程度。</param>
    private void DrawFacet(Vector2 foot, float height, float rootWidth, float shoulder, float lean, float opacity)
    {
        if (height < 2f) return;
        float bend = lean * SmoothStep(0f, 1f, InverseLerp(0f, 23f, height));
        Vector2 tip = foot + new Vector2(bend, -height);
        float width = shoulder * SmoothStep(0f, 1f, InverseLerp(0f, 42f, height));
        Vector2 right = foot + new Vector2(width + bend * .68f, -height * .64f);
        Vector2 left = foot + new Vector2(-width + bend * .45f, -height * .40f);
        Vector2 ridge = foot + new Vector2(bend * .56f, -height * .34f);
        crown.Poly(Dark, .98f * opacity, foot + Vector2.left * rootWidth * .68f, left, tip, right,
            foot + Vector2.right * rootWidth * .70f);
        crown.Poly(Face, .98f * opacity, foot, left, tip, ridge);
        crown.Poly(Edge, .94f * opacity, tip, ridge, Vector2.Lerp(tip, right, .45f));
        crown.Bar(tip, Vector2.Lerp(tip, ridge, .44f), 2.7f, Tip, opacity);
        var crack = Vector2.Lerp(left, ridge, .67f);
        crown.Bar(left, crack, 2f, Dark, opacity);
        crown.Bar(crack, Vector2.Lerp(ridge, tip, .30f), 1.7f, Edge, opacity);
        var shoulderEdge = Vector2.Lerp(right, tip, .36f);
        var split = Vector2.Lerp(ridge, tip, .32f);
        crown.Poly(Face, .95f * opacity, right, shoulderEdge, split);
        crown.Bar(shoulderEdge, split, 2f, Edge, opacity);
    }

    /// <summary>让暗面从触点急速向来向前方展开，外沿先薄下去，原版格子逐处露出。</summary>
    /// <param name="offset">触点相对格心的像素距离。</param>
    /// <param name="along">冰息来向。</param>
    /// <param name="across">与冰息来向垂直的方向。</param>
    /// <param name="progress">确认冻结后经过的收势比例。</param>
    private void DrawFilm(Vector2 offset, Vector2 along, Vector2 across, float progress)
    {
        float opening = SmoothStep(0f, 1f, InverseLerp(0f, .29f, progress));
        float extent = Lerp(2.3f, 10.8f, opening);
        ground.SpellInk(PixelSpellInk.FrostFilm, new Rect(1, 1, Density - 2, Density - 2),
                new Vector4(Density * .5f + offset.x, Density * .5f + offset.y, along.x, along.y),
                new Vector4(across.x, across.y, extent, opening), new Vector4(Density, progress));
    }

    /// <summary>单片先立暗侧，亮脊稍后显出，最后沿同一根部伏回。</summary>
    /// <param name="root">格内晶片的根部。</param>
    /// <param name="height">完全立起的像素高度。</param>
    /// <param name="delay">该片从触点传来的时差。</param>
    /// <param name="progress">确认冻结后经过的收势比例。</param>
    private void DrawRidge(Vector2 root, float height, float delay, float progress)
    {
        float lift = SmoothStep(0f, 1f, InverseLerp(delay, delay + .22f, progress));
        float fall = 1f - SmoothStep(0f, 1f, InverseLerp(.48f + delay * .7f, .92f, progress));
        float standing = lift * fall;
        if (standing <= .08f) return;

        float width = (height * .29f + .3f) * standing;
        Vector2 heel = root + new Vector2(-width, .65f);
        Vector2 toe = root + new Vector2(width, -.12f);
        Vector2 crest = root + new Vector2(-.65f * standing, -height * standing);
        Vector2 crease = root + new Vector2(-.20f, -.36f * height * standing);
        ground.Poly(Dark, lift * fall, heel, crest, toe, root + new Vector2(.2f, 1.3f));
        ground.Poly(Face, lift * fall, heel, crest, crease, root + new Vector2(.05f, .65f));
        float shine = InverseLerp(delay + .07f, delay + .18f, progress) * fall;
        ground.Bar(crest, crease, .52f, Tip, shine);
        ground.Bar(crease, toe, .43f, Edge, shine * .75f);
    }

    /// <summary>按首尾的实际投影画出有厚薄分界的冷气和一小道亮缘。</summary>
    /// <param name="tail">冰息后端的世界位置。</param>
    /// <param name="front">冰息前端的世界位置。</param>
    /// <param name="direction">世界平面上的来向。</param>
    /// <param name="width">最宽处的像素半径。</param>
    /// <param name="progress">用来转动前侧薄片的行进比例。</param>
    /// <param name="opacity">空收时的剩余可见程度。</param>
    private void DrawAir(Vector3 tail, Vector3 front, Vector2 direction, float width, float progress, float opacity)
    {
        Vector2 a = Project(tail);
        Vector2 b = Project(front);
        PlaceAir((a + b) * .5f);
        Vector2 delta = ScreenDirection((b - a) * Density);
        float length = delta.magnitude;
        Vector2 along = length > .1f ? delta / length : ScreenDirection(direction);
        Vector2 across = new(-along.y, along.x);
        Vector2 core = Vector2.one * (airSize * .5f) - delta * .5f;
        Vector2 At(float forward, float side) =>
            core + along * (forward * length) + across * (side * width);
        float fold = Lerp(-.32f, .30f, progress);
        air.Poly(Dark, opacity * .92f, At(0f, -.16f), At(.27f, -.65f), At(.67f, -.92f),
            At(.90f, -.63f), At(1f, 0f), At(.86f, .91f), At(.53f, .74f), At(.32f, .31f));
        air.Poly(Face, opacity * .90f, At(.12f, -.10f), At(.49f, -.66f), At(.90f, -.48f),
            At(1f, 0f), At(.70f, fold), At(.53f, .29f));
        air.Poly(Face, opacity * .61f, At(.37f, .38f), At(.77f, .26f), At(.88f, .71f), At(.60f, .61f));
        air.Bar(At(.49f, -.34f), At(.84f, -.26f), .57f, Edge, opacity);
        air.Bar(At(.84f, -.26f), At(1f, 0f), .48f, Tip, opacity * .94f);
        air.Publish();
    }

    /// <summary>把空中画布放在像素网格上，再开始重画。</summary>
    /// <param name="point">前后两端在俯视屏幕上的中点。</param>
    private void PlaceAir(Vector2 point)
    {
        air.Place(new Vector2(Round(point.x * Density), Round(point.y * Density)) / Density, false);
        air.Clear();
    }

    /// <summary>原版俯视图把离地高度显示在地图位置上方。</summary>
    /// <param name="point">地图位置和离地高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>把纵轴朝上的地图向量变成纵轴朝下的画布向量。</summary>
    /// <param name="value">地图向量。</param>
    private static Vector2 ScreenDirection(Vector2 value) => new(value.x, -value.y);

    /// <summary>本次施放结束时回收画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
        crown?.Dispose();
    }
}
