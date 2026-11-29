using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用厚薄相间的暗紫影块和土色碎边，表现整身入影及落地收色。</summary>
internal sealed class VeilSelfDrawing : IDisposable
{
    /// <summary>画布约按原版人物的像素大小绘制。</summary>
    private const int Width = 80, Height = 64, Density = 12;

    /// <summary>从深影、暗紫到土边的实色色板。</summary>
    private const string Dark = "#24192B", Plum = "#55304F", Mauve = "#795063",
        Earth = "#735748", Clay = "#9A775B";

    /// <summary>画布中点和实际出脚位置。</summary>
    private static readonly Vector2 Centre = new(Width / 2f, Height / 2f);

    /// <summary>地图脚点、遮在人物前的碎影，以及本次的碎块纹路和身体尺度。</summary>
    private readonly PixelWorldCanvas ground, body;
    private readonly int seed;
    private readonly float stature;

    /// <summary>准备地图暗面和压在原版身体前的碎影。</summary>
    /// <param name="root">本次世界下的特效根。</param>
    /// <param name="actorId">人物编号，供碎块取稳定纹路。</param>
    /// <param name="height">原版人物的实际身体高度。</param>
    internal VeilSelfDrawing(Transform root, long actorId, float height)
    {
        ground = new PixelWorldCanvas(root, "藏影 · 地面余色", RenderSortingLayerNames.Objects_4, -108,
            Width, Height, Density);
        body = new PixelWorldCanvas(root, "藏影 · 碎影", RenderSortingLayerNames.EffectsTop_5, 1,
            Width, Height, Density);
        stature = height * Density;
        seed = unchecked((int)actorId);
    }

    /// <summary>先把低矮的土紫色落在地面，再让身体前的厚影下落碎开。</summary>
    /// <param name="entry">脚下余色最初粘住的地面。</param>
    /// <param name="foot">原版人物的脚点和离地高度。</param>
    /// <param name="offset">原版步跳及受击时的显示偏移。</param>
    /// <param name="age">从施放开始经过的世界秒数。</param>
    internal void Sink(Vector3 entry, Vector3 foot, Vector2 offset, float age)
    {
        float fall = Mathf.Clamp01(age / VeilSelfPresentation.AshTime);
        float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.015f, .22f, age));
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.24f, VeilSelfPresentation.AshTime, age));
        ground.Clear();
        ground.Place(entry, false);
        DrawSilt(stature * Mathf.Lerp(.39f, .79f, spread), stature * Mathf.Lerp(.11f, .25f, spread),
            spread * fade * .83f, fall);
        ground.Publish();

        body.Clear();
        body.Place((Vector2)foot + new Vector2(offset.x, foot.z + offset.y), false);
        float mass = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, .14f, age)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.19f, .35f, age)));
        for (int ridge = 0; ridge < 3; ridge++)
        {
            float side = ridge - 1f;
            float sweep = Mathf.InverseLerp(.04f + ridge * .033f, .24f + ridge * .027f, age);
            float rise = Mathf.Lerp(.19f, .63f - Mathf.Abs(side) * .16f, Mathf.Sin(sweep * Mathf.PI));
            Vector2 at = Centre + new Vector2(side * (.19f + .21f * sweep) * stature, -rise * stature);
            float width = stature * (.33f - Mathf.Abs(side) * .07f) * (.42f + .58f * mass);
            float depth = stature * (.43f - .21f * sweep) * (.42f + .58f * mass);
            Chip(body, at, width, depth, side == 0f ? -1f : side, Dark, mass * .96f);
            Chip(body, at + new Vector2(side - 1f, -2f), width * .77f, depth * .64f,
                side == 0f ? -1f : side, ridge == 2 ? Earth : Plum, mass);
            Chip(body, at + new Vector2(-1f, -depth * .36f), width * .39f, depth * .29f,
                1f, ridge == 1 ? Mauve : Earth, mass * .9f);
        }

        for (int index = 0; index < 20; index++)
        {
            int key = index * 5;
            float launch = Mathf.Lerp(.075f, .21f, PixelMotion.Noise(seed, key));
            float flight = Mathf.InverseLerp(launch, .33f + .10f * PixelMotion.Noise(seed, key + 1), age);
            if (flight <= 0f || flight >= 1f) continue;
            float side = PixelMotion.Noise(seed, key + 2) * 2f - 1f;
            float lift = Mathf.Lerp(.21f, .83f, PixelMotion.Noise(seed, key + 3));
            float fallDown = flight * flight;
            Vector2 at = Centre + new Vector2(side * stature * (.22f + .69f * flight),
                stature * (-lift * (1f - fallDown) + .08f * fallDown));
            float size = Mathf.Max(1f, stature * Mathf.Lerp(.11f, .26f, PixelMotion.Noise(seed, key + 4)) * (1f - .62f * flight));
            float opacity = Mathf.Clamp01(flight * 7f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, flight)));
            Chip(body, at, size, size * .7f, side < 0f ? -1f : 1f, Dark, opacity);
            body.Box(at.x - size * .18f, at.y - size * .25f, Mathf.Max(1f, size * .54f), 1f,
                index % 3 == 0 ? Clay : Mauve, opacity * .92f);
        }
        body.Publish();
    }

    /// <summary>回现只在当前脚下收拢一线薄余色。</summary>
    /// <param name="foot">实际解除隐匿时的脚点。</param>
    /// <param name="progress">回现进度。</param>
    internal void Reveal(Vector3 foot, float progress)
    {
        ground.Clear();
        ground.Place(foot, false);
        DrawSilt(stature * Mathf.Lerp(.54f, .20f, progress), stature * Mathf.Lerp(.17f, .035f, progress),
            (.64f - .54f * progress) * (1f - progress), 1f - progress);
        ground.Publish();
        body.Clear();
        body.Publish();
    }

    /// <summary>以侧边错开的泥色短层贴地铺开，深底托住零散的紫面。</summary>
    /// <param name="width">脚下暗面的横向半宽。</param>
    /// <param name="depth">俯视时暗面的纵向半深。</param>
    /// <param name="opacity">地面余色的浓淡。</param>
    /// <param name="spread">边缘碎片的散开程度。</param>
    private void DrawSilt(float width, float depth, float opacity, float spread)
    {
        Chip(ground, Centre + Vector2.down, width, depth, -1f, Dark, opacity);
        Chip(ground, Centre + new Vector2(width * .08f, 0f), width * .75f, depth * .63f, 1f, Earth, opacity * .86f);
        Chip(ground, Centre + new Vector2(-width * .21f, -depth * .28f), width * .57f, depth * .52f, -1f, Plum, opacity);
        for (int index = 0; index < 8; index++)
        {
            float side = index % 2 == 0 ? -1f : 1f;
            float reach = PixelMotion.Noise(seed, 104 + index);
            Vector2 at = Centre + new Vector2(side * width * (.45f + reach * (.75f + .48f * spread)),
                depth * (PixelMotion.Noise(seed, 116 + index) * 1.9f - .73f));
            ground.Box(at.x, at.y, 1f + 2f * reach, 1f + reach, index % 3 == 0 ? Mauve : Clay, opacity * .8f);
        }
    }

    /// <summary>沿斜口切出一块有两个台阶的像素碎影。</summary>
    /// <param name="layer">当前要画的图层。</param>
    /// <param name="centre">碎块中心。</param>
    /// <param name="width">横向半宽。</param>
    /// <param name="height">纵向半高。</param>
    /// <param name="side">斜口偏向。</param>
    /// <param name="color">材质本色。</param>
    /// <param name="opacity">当前浓淡。</param>
    private static void Chip(PixelWorldCanvas layer, Vector2 centre, float width, float height,
        float side, string color, float opacity)
    {
        Vector2 across = new(width * side, 0f);
        Vector2 down = new(0f, height);
        layer.Poly(color, opacity, centre - across - down * .18f,
            centre - across * .63f - down * .70f, centre + across * .05f - down,
            centre + across * .68f - down * .72f, centre + across * .54f - down * .24f,
            centre + across + down * .26f, centre + across * .51f + down * .69f,
            centre - across * .39f + down, centre - across * .72f + down * .60f);
    }

    /// <summary>隐没后马上清空两层，等待实际回现。</summary>
    internal void Clear()
    {
        ground.Clear();
        body.Clear();
        ground.Publish();
        body.Publish();
    }

    /// <summary>归还两张世界画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        body.Dispose();
    }
}
