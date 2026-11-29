using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿真岸铺出铜色热梳，从成沙的触点抽起错时折卷的汽幕。</summary>
internal sealed class DryShoreGrandDrawing(Transform parent) : IDisposable
{
    /// <summary>给中轴和两翼汽头留出单独散开的时间。</summary>
    internal const float SteamTime = 1.06f;

    /// <summary>按原版地块度量热梳和汽头。坐标原点在画布中心。</summary>
    private const int Size = 512, Density = 8;

    /// <summary>最大外观尺度按画布可容纳的汽头和飞屑设置。</summary>
    private const float MaxSize = 7f;

    /// <summary>暗铜热脊与湿汽的背面、正面和窄折边。</summary>
    private const string DarkCopper = "#582e30", Copper = "#be552c", Amber = "#ffb351";
    private const string SteamBack = "#365b76", SteamFace = "#abd1d5", SteamFold = "#fff2d5";

    /// <summary>贴地的梳脊留在真实来路上，卷汽向屏幕上方升高。</summary>
    private readonly PixelWorldCanvas floor = new(parent, "烘滩巨相 · 热梳", RenderSortingLayerNames.Objects_4,
        -94, Size, Size, Density);
    private readonly PixelWorldCanvas air = new(parent, "烘滩巨相 · 折汽", RenderSortingLayerNames.EffectsTop_5,
        0, Size, Size, Density);

    /// <summary>热梳从施术者身前叠起，行进时横向打开，尖端仍收束在真实前沿。</summary>
    /// <param name="point">本帧热根最前处。</param>
    /// <param name="along">热根实际来向。</param>
    /// <param name="size">当前外观尺度。</param>
    /// <param name="strength">起手或空收的可见程度。</param>
    /// <param name="travel">真实行进的经过比例。</param>
    internal void Heat(Vector3 point, Vector2 along, float size, float strength, float travel)
    {
        Begin(point);
        size = Min(size, MaxSize);
        Vector2 across = new(-along.y, along.x);
        float opening = SmoothStep(0f, 1f, travel);
        float spread = size * Lerp(1.42f, 2.20f, opening) * strength;
        float run = size * Lerp(.54f, 1.48f, strength);
        for (int rib = -3; rib <= 3; rib++)
        {
            float side = rib / 3f;
            float width = spread * (.095f + .055f * (1f - Abs(side)));
            Vector2 root = across * (side * spread) - along * (run * (.68f + .31f * Abs(side)));
            Vector2 shoulder = root * .57f - along * (run * .10f);
            Vector2 tip = across * (side * spread * .16f) - along * (run * .26f * Abs(side));
            floor.Poly(DarkCopper, .76f * strength, Pixel(root - across * width), Pixel(root + across * width),
                Pixel(shoulder + across * width * 1.42f), Pixel(tip), Pixel(shoulder - across * width * .92f));
            floor.Poly(Copper, .91f * strength, Pixel(root + across * width * .38f),
                Pixel(shoulder + across * width * .78f), Pixel(tip), Pixel(shoulder - across * width * .29f));
            Vector2 lift = Vector2.up * (point.z + size * Lerp(.56f, .12f, travel));
            air.Poly(Amber, .83f * strength, Pixel(shoulder + lift + across * width * .5f),
                Pixel(tip + lift * .45f), Pixel(shoulder + lift - across * width * .12f));
            floor.Bar(Pixel(root + across * width * .38f), Pixel(shoulder + across * width * .58f),
                1.3f, Amber, strength * .78f);
        }
        Publish();
    }

    /// <summary>确认原格成沙才从实际触点抽起折汽。各束先立后翻开，汽脚退去后才散尽。</summary>
    /// <param name="contact">本次浅水变沙的真实接触点。</param>
    /// <param name="inward">热根从沙岸入水的方向。</param>
    /// <param name="size">当前外观尺度。</param>
    /// <param name="age">成沙后经过的世界秒数。</param>
    internal void Steam(Vector2 contact, Vector2 inward, float size, float age)
    {
        Begin(contact);
        size = Min(size, MaxSize);
        Vector2 across = new(-inward.y, inward.x);
        float ebb = 1f - SmoothStep(0f, 1f, age / .61f);
        floor.Bar(Pixel(-across * .35f), Pixel(across * .35f), 2.4f, Amber, ebb);
        for (int fold = -3; fold <= 3; fold++)
        {
            float side = fold / 3f;
            float life = .86f - Abs(side) * .05f;
            float time = (age - Abs(side) * .14f) / life;
            if (time < 0f || time >= 1f) continue;

            float rise = SmoothStep(0f, 1f, time * 2f);
            float unfold = SmoothStep(0f, 1f, time * 1.9f);
            float fall = SmoothStep(0f, 1f, InverseLerp(.46f, 1f, time));
            float alpha = SmoothStep(0f, 1f, time * 12f) * (1f - fall);
            Vector2 root = across * (side * .36f);
            float height = size * (.24f + 2.18f * rise) * (1f - .46f * Abs(side));
            float direction = fold < 0 ? -1f : 1f;
            float width = size * (.15f + .35f * unfold) * (1f - .65f * fall);
            Vector2 At(float level, float lip)
            {
                float open = level * level * unfold;
                float curl = Sin(level * PI) * rise;
                float drift = size * (2.53f * side * open + .34f * direction * curl);
                float lift = height * Lerp(fall * .64f, 1f, level);
                return Pixel(root + across * (size * side * .54f * unfold * level) +
                    new Vector2(drift + lip * width, lift));
            }

            Vector2 shadowTip = across * (size * side * 1.32f * unfold) - inward * (size * .84f * unfold);
            float shadowWidth = size * .24f * unfold;
            floor.Poly(SteamBack, .59f * alpha, Pixel(root), Pixel(shadowTip - across * shadowWidth),
                Pixel(shadowTip - inward * shadowWidth), Pixel(shadowTip + across * shadowWidth));

            air.Poly(SteamBack, .99f * alpha, At(0f, -.28f), At(.27f, -.55f), At(.58f, -1f),
                At(.82f, -.96f), At(.96f, -.55f), At(1f, .16f), At(.96f, .82f), At(.85f, 1.29f),
                At(.68f, .95f), At(.58f, .64f), At(.29f, .34f));
            air.Poly(SteamFace, .91f * alpha, At(.12f, -.18f), At(.56f, -.74f), At(.82f, -.69f),
                At(.96f, -.37f), At(1f, .16f), At(.96f, .65f), At(.86f, .99f), At(.70f, .69f), At(.58f, .16f));
            air.Poly(SteamFold, .93f * alpha, At(.61f, -.36f), At(.92f, -.36f), At(1f, .48f), At(.85f, .19f));
            if (time > .36f)
                air.Poly(SteamFace, .68f * alpha, At(.97f, 1.38f), At(.99f, 1.95f),
                    At(.89f, 2.20f), At(.86f, 1.58f));
        }
        Publish();
    }

    /// <summary>把两层都对准真实地图锚点，清掉上一拍的图形。</summary>
    /// <param name="point">脚点、热根前缘或实际触水的位置。</param>
    private void Begin(Vector2 point)
    {
        floor.Place(point, false);
        air.Place(point, false);
        floor.Clear();
        air.Clear();
    }

    /// <summary>把相对地图位置换成画布像素。</summary>
    /// <param name="offset">相对当前地图锚点的偏移。</param>
    private static Vector2 Pixel(Vector2 offset) => Vector2.one * (.5f * Size) +
        new Vector2(offset.x, -offset.y) * Density;

    /// <summary>把热根和水汽一起交给共用绘制。</summary>
    private void Publish()
    {
        floor.Publish();
        air.Publish();
    }

    /// <summary>收势时卸下巨相的两个图层。</summary>
    public void Dispose()
    {
        floor.Dispose();
        air.Dispose();
    }
}
