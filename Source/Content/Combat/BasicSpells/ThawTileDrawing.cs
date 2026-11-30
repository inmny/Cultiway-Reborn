using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将掌前的暖光聚成一小片实体，触地后摊平，原版地色从湿了的薄霜下露出。</summary>
internal sealed class ThawTileDrawing : IDisposable
{
    /// <summary>原版人物旁的画布像素密度。地面层恰好只有一格。</summary>
    private const int Density = 24, AirSize = 48;

    /// <summary>暖光的厚侧、受光面、折脊和最亮的一线。</summary>
    private const string Dark = "#704537", Warm = "#D78955", Face = "#F3C28A", Core = "#FFF0D1";

    /// <summary>空中主体在人身前，霜壳和湿痕贴在人物脚下的格子里。</summary>
    private readonly PixelWorldCanvas air, ground;

    /// <summary>只在本次和本格内变化的薄壳纹路。</summary>
    private readonly int seed;

    /// <summary>解冻前的原版霜色，以及解冻后实际读到的地表底色。</summary>
    private Color32 frost, restored;

    /// <summary>为一次融冰建立可回收的薄霜和暖光图层。</summary>
    /// <param name="parent">这次原版施放的世界根节点。</param>
    /// <param name="centre">实际目标格心。</param>
    /// <param name="seed">这次施放的稳定纹路种子。</param>
    internal ThawTileDrawing(Transform parent, Vector2 centre, int seed)
    {
        this.seed = seed;
        air = new PixelWorldCanvas(parent, "融冰 · 暖光", RenderSortingLayerNames.EffectsTop_5, 1,
            AirSize, AirSize, Density);
        ground = new PixelWorldCanvas(parent, "融冰 · 薄霜与湿痕", RenderSortingLayerNames.Objects_4, -94,
            Density, Density, Density);
        ground.Place(centre, false);
    }

    /// <summary>记下这次接触前后的地表颜色，湿痕透出格子的真实底色。</summary>
    /// <param name="ice">结算前原版绘制的霜色。</param>
    /// <param name="land">结算后原版绘制的地色。</param>
    internal void ReadSurface(Color32 ice, Color32 land)
    {
        frost = ice;
        restored = land;
        air.Clear();
        air.Publish();
    }

    /// <summary>在地块结算前保存当拍原版的冻层颜色。</summary>
    internal void RememberFrost(Color32 ice) => frost = ice;

    /// <summary>从重新读出的真实地色播放原湿痕。</summary>
    internal void RestoreSurface(Color32 land) => ReadSurface(frost, land);

    /// <summary>把湿痕画在实际接触的地块中。</summary>
    internal void PlaceGround(Vector2 point) => ground.Place(point, false);

    /// <summary>缩放暖光画法，地块触点仍只占一格。</summary>
    internal void SetLightSize(Vector3 size) => air.SetWorldScale(size.x, size.z);

    /// <summary>掌前的短弧往中间拢，暗缘和折脊先后凝成。</summary>
    /// <param name="point">实际掌前点及高度。</param>
    /// <param name="direction">地图上的出手方向。</param>
    /// <param name="progress">聚光走过的比例。</param>
    internal void Gather(Vector3 point, Vector2 direction, float progress)
    {
        PlaceLight(point);
        Vector2 along = ScreenDirection(direction);
        Vector2 across = new(-along.y, along.x);
        Vector2 centre = Vector2.one * (AirSize / 2f);
        for (int side = -1; side <= 1; side += 2)
        {
            float collect = SmoothStep(0f, 1f, InverseLerp(.06f + side * .05f, .85f, progress));
            Vector2 tail = centre - along * (6f - collect * 3f) + across * (side * (5.6f - 4.8f * collect));
            Vector2 bend = centre - along * 2f + across * (side * (4.2f - 3.7f * collect));
            Vector2 tip = centre + along * 2f + across * (side * (2.2f - 1.8f * collect));
            float alpha = SmoothStep(0f, 1f, progress * 3f) * (1f - collect * .7f);
            air.Bar(tail, bend, .54f, Dark, alpha);
            air.Bar(bend, tip, .62f, Warm, alpha);
        }
        float form = SmoothStep(0f, 1f, InverseLerp(.28f, .94f, progress));
        if (form > 0f) DrawLight(along, Lerp(3f, 9f, form), Lerp(1.4f, 3.4f, form), .48f, form);
        air.Publish();
    }

    /// <summary>实体折光先拖长再压低，临到格心时只擦亮格内迎光的一边。</summary>
    /// <param name="point">暖光本帧的真实位置及高度。</param>
    /// <param name="direction">来向在地图上的投影。</param>
    /// <param name="progress">从离手到接触走过的比例。</param>
    /// <param name="ice">原版当前仍冻结的地表颜色。</param>
    internal void Approach(Vector3 point, Vector2 direction, float progress, Color32 ice)
    {
        PlaceLight(point);
        float stretch = Sin(progress * PI);
        float dip = SmoothStep(0f, 1f, InverseLerp(.64f, 1f, progress));
        DrawLight(ScreenDirection(direction), 9f + 5f * stretch - 3f * dip,
            3.4f - .9f * stretch + .55f * dip, Lerp(.48f, -.32f, progress), 1f);
        air.Publish();

        float reflected = InverseLerp(.38f, .99f, progress);
        if (reflected <= 0f) return;

        frost = ice;
        DrawGround(direction, reflected, 0f, false);
    }

    /// <summary>暖光贴地摊开一拍，寒壳的硬边滑过湿地，最后露出原版纹理。</summary>
    /// <param name="direction">暖光触地时的实际来向。</param>
    /// <param name="age">真实解冻后经过的世界秒数。</param>
    internal void Settle(Vector2 direction, float age)
    {
        DrawGround(direction, 1f, age / ThawTileCast.SettleTime, true);
    }

    /// <summary>在实际停点收掉暖光，提前化开的地表立即露回。</summary>
    /// <param name="point">提前失效时暖光所在的位置和高度。</param>
    /// <param name="direction">暖光当时的来向。</param>
    /// <param name="age">空收后经过的世界秒数。</param>
    internal void Empty(Vector3 point, Vector2 direction, float age)
    {
        PlaceLight(point);
        float fade = 1f - SmoothStep(0f, 1f, age / ThawTileCast.EmptyTime);
        DrawLight(ScreenDirection(direction), 7f * fade, 2.5f * fade, -.5f, fade);
        air.Publish();
        ground.Clear();
        ground.Publish();
    }

    /// <summary>俯视显示时，离地高度只往屏幕上方抬。</summary>
    /// <param name="point">地图位置和离地高度。</param>
    private void PlaceLight(Vector3 point)
    {
        air.Place(new Vector2(Round(point.x * Density), Round((point.y + point.z) * Density)) / Density, false);
        air.Clear();
    }

    /// <summary>把地图方向换成纵轴朝下的画布方向。</summary>
    /// <param name="direction">实际地图方向。</param>
    private static Vector2 ScreenDirection(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>用暗厚侧托起一片刻面，折脊在行进与下落之间翻向另一侧。</summary>
    /// <param name="along">画布上的纵向。</param>
    /// <param name="length">主体长边的像素数。</param>
    /// <param name="width">主体厚侧的像素数。</param>
    /// <param name="fold">亮面在厚侧上翻动的比例。</param>
    /// <param name="alpha">暖光退场时的可见程度。</param>
    private void DrawLight(Vector2 along, float length, float width, float fold, float alpha)
    {
        Vector2 centre = Vector2.one * (AirSize / 2f);
        Vector2 across = new(-along.y, along.x);
        Vector2 At(float forward, float side) => centre + along * (forward * length) + across * (side * width);
        Vector2 tail = At(-.94f, .12f);
        Vector2 heel = At(-.40f, -.63f);
        Vector2 shoulder = At(.07f, -.98f);
        Vector2 tip = At(.30f, -.23f);
        Vector2 foot = At(.12f, .90f);
        Vector2 ridge = At(-.02f, fold);
        air.Poly(Dark, alpha, tail, heel, shoulder, tip, foot, At(-.34f, .63f));
        air.Poly(Warm, alpha, At(-.73f, .1f), heel, shoulder, tip, At(.045f, .67f), ridge);
        air.Poly(Face, alpha, At(-.38f, -.35f), At(.065f, -.82f), tip, At(.04f, .36f), ridge);
        air.Bar(ridge, At(.23f, -.24f), .65f, Core, alpha);
    }

    /// <summary>按真实格心和来向裁出冷壳，亮边随开口退开，湿色里一直透着原版地纹。</summary>
    /// <param name="direction">实际来向。</param>
    /// <param name="light">地格边缘当前受到的暖光强度。</param>
    /// <param name="progress">成功解冻后的收势比例。</param>
    /// <param name="melted">原版结算是否已经确认解冻。</param>
    private void DrawGround(Vector2 direction, float light, float progress, bool melted)
    {
        ground.Clear();
        Vector2 across = new(-direction.y, direction.x);
        float opening = Lerp(.10f, .78f, SmoothStep(0f, 1f, InverseLerp(0f, .65f, progress)));
        float drying = 1f - SmoothStep(0f, 1f, InverseLerp(.34f, 1f, progress));
        float warm = 1f - SmoothStep(0f, 1f, InverseLerp(0f, .28f, progress));
        Color32 coolEdge = Color32.Lerp(frost, new Color32(39, 81, 93, 255), .59f);
        Color32 glint = Color32.Lerp(frost, new Color32(240, 251, 241, 255), .53f);
        Color32 wet = Color32.Lerp(restored, new Color32(24, 52, 56, 255), .51f);
        ground.SpellInk(PixelSpellInk.ThawTile, new Rect(0, 0, Density, Density),
                new Vector4(direction.x, direction.y, Density, seed), new Vector4(light, opening, drying, melted ? warm : -1f),
                new Vector4(PixelWorldCanvas.PackRgb(frost), PixelWorldCanvas.PackRgb(coolEdge),
                    PixelWorldCanvas.PackRgb(glint), PixelWorldCanvas.PackRgb(wet)));
        ground.Publish();
    }

    /// <summary>随着本次施放退场，回收掌前和地面画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
