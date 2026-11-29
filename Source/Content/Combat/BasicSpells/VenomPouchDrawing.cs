using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用连续色块画出浓液的鼓腹、压扁和沿实际接触面的短余势。</summary>
internal sealed class VenomPouchDrawing : IDisposable
{
    /// <summary>每格像素数和小画层尺寸。</summary>
    private const int Density = 14, Size = 36, LobeCount = 5, LobeWords = LobeCount * 3;

    /// <summary>画层中点，逐像素画法从底行开始。</summary>
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);

    /// <summary>小液珠的暗缘、湿面和短反光。</summary>
    private const string BeadInk = "#283217", BeadOlive = "#5A7022", BeadLeaf = "#819A2C", BeadLime = "#C4D64E";

    /// <summary>墙面与离地液滴画在高层，贴地溅射画在人物脚边。</summary>
    private readonly PixelWorldCanvas ground, upper;

    /// <summary>直接借用原版球形投影，跟着滴心的实际地图坐标走。</summary>
    private readonly SpriteRenderer shadow;

    /// <summary>只在触地那一拍从玩法位置取样。画面沿这份地面范围展开。</summary>
    private readonly bool[] openPixels = new bool[Size * Size];
    private readonly Vector2[] splashData = new Vector2[LobeWords + (Size * Size + 47) / 48];

    /// <summary>收势时的实际触点、外侧法线和平面来向。</summary>
    private Vector3 contact, normal;
    private Vector2 direction;

    /// <summary>本次颜色和溅滴变化使用的固定种子，以及世界地面取样。</summary>
    private readonly int seed;
    private Func<Vector2, float> floor;
    private Func<Vector2, bool> allows;
    private bool wall, water;

    /// <summary>一块正在摊开的液片，长度和宽度沿自身方向取样。</summary>
    /// <param name="axis">沿地面的推开方向。</param>
    /// <param name="centre">相对触点的液片中心。</param>
    /// <param name="length">液片的半长。</param>
    /// <param name="width">液片的半宽。</param>
    private readonly struct Lobe(Vector2 axis, Vector2 centre, float length, float width)
    {
        /// <summary>液片朝向和相对触点的中心。</summary>
        internal readonly Vector2 Axis = axis, Centre = centre;
        /// <summary>液片的半长与半宽。</summary>
        internal readonly float Length = length, Width = width;
    }

    /// <summary>主体附近的几块相连厚液及其压扁后的位置。</summary>
    private readonly Lobe[] lobes = new Lobe[LobeCount];

    /// <summary>为一次施放建立独立画层，投影沿用原版图片。</summary>
    /// <param name="root">所属世界的画层根。</param>
    /// <param name="seed">本次施放的种子。</param>
    internal VenomPouchDrawing(Transform root, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "毒囊 · 厚液", RenderSortingLayerNames.Objects_4, -102, Size, Size, Density);
        upper = new PixelWorldCanvas(root, "毒囊 · 浓滴", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        var shadowObject = new GameObject("毒囊 · 原版投影");
        shadowObject.transform.SetParent(root, false);
        shadow = shadowObject.AddComponent<SpriteRenderer>();
        shadow.enabled = false;
        shadow.sprite = SpriteTextureLoader.getSprite("shadows/projectiles/shadow_ball");
        shadow.sortingLayerName = RenderSortingLayerNames.MapLayer_2;
    }

    /// <summary>照着真实轨迹转动滴身。沿来向的腹部较重，尾部仍与腹部连成一块。</summary>
    /// <param name="foot">当前滴心的地面投影。</param>
    /// <param name="height">滴心离地高度。</param>
    /// <param name="axis">轨迹在原版画面里的前进方向。</param>
    /// <param name="progress">飞行进度。</param>
    /// <param name="gather">手边浓滴形成的进度。</param>
    internal void Airborne(Vector2 foot, float height, Vector2 axis, float progress, float gather)
    {
        float formed = SmoothStep(0f, 1f, gather);
        float size = Lerp(.43f, 1f, formed);
        float high = InverseLerp(0f, 1.5f, height);
        shadow.enabled = formed > .04f && shadow.sprite != null;
        if (shadow.enabled)
        {
            float diameter = size * Lerp(.63f, .80f, high);
            Vector2 native = shadow.sprite.bounds.size;
            shadow.transform.position = foot;
            shadow.transform.localScale = new Vector3(diameter / native.x, diameter * .66f / native.y, 1f);
            shadow.color = new Color(1f, 1f, 1f, formed * Lerp(.86f, .49f, high));
        }

        upper.Place(foot + Vector2.up * height, false);
        upper.Clear();
        if (formed > 0f) PaintBody(axis, progress, size);
        upper.Publish();
    }

    /// <summary>同时采样两个相连的鼓面，用大块阴影和反光给浓滴重量。</summary>
    /// <param name="axis">滴身前端的画面方向。</param>
    /// <param name="progress">真实飞行进度。</param>
    /// <param name="size">滴身当前可见大小。</param>
    private void PaintBody(Vector2 axis, float progress, float size)
    {
        Vector2 side = new(-axis.y, axis.x);
        float pull = SmoothStep(0f, 1f, InverseLerp(.39f, .92f, progress));
        float radius = VenomPouchCast.DropRadius * Density * size;
        float tailBend = Sin(progress * 8f + PixelMotion.Noise(seed, 2) * PI) * .26f;
        upper.SpellInk(PixelSpellInk.VenomDrop, new Rect(9, 9, Size - 18, Size - 18),
                new Vector4(axis.x, axis.y, radius, pull), new Vector4(Size, tailBend));
    }

    /// <summary>停下空中投影，并把收势的原点固定在真正接触的位置。</summary>
    /// <param name="point">实际触到的世界表面。</param>
    /// <param name="outward">从触面朝向浓滴的法线。</param>
    /// <param name="from">浓滴飞来的平面方向。</param>
    /// <param name="blocked">是否撞到墙或世界边界。</param>
    /// <param name="submerged">是否落入水面。</param>
    /// <param name="floor">把世界高度换算成原版离地高度。</param>
    /// <param name="allows">实际地面作用的同一检查。</param>
    internal void BeginSpread(Vector3 point, Vector3 outward, Vector2 from, bool blocked, bool submerged,
        Func<Vector2, float> floor, Func<Vector2, bool> allows)
    {
        contact = point;
        normal = outward;
        direction = from;
        wall = blocked;
        water = submerged;
        this.floor = floor;
        this.allows = allows;
        shadow.enabled = false;
        ground.Place(point, false);
        upper.Place(ScreenPoint(point), false);
        if (wall || water) return;

        for (int row = 0; row < Size; row++)
        for (int column = 0; column < Size; column++)
        {
            Vector2 offset = (new Vector2(column + .5f, row + .5f) - Middle) / Density;
            openPixels[row * Size + column] = allows((Vector2)point + offset);
        }
        PixelWorldCanvas.PackMask(openPixels, splashData, LobeWords);
    }

    /// <summary>在实际作用面短促压亮，厚液先摊开，再收成暗色小滴。</summary>
    /// <param name="age">首次碰到表面后经过的世界秒数。</param>
    internal void Spread(float age)
    {
        ground.Clear();
        upper.Clear();
        if (wall) PaintWall(age);
        else if (water)
        {
            float fade = 1f - InverseLerp(.035f, .16f, age);
            if (fade > 0f) Bead(ground, Middle, 3.6f + 17f * age, .53f, fade, 1f - fade);
        }
        else PaintGround(age);
        ground.Publish();
        upper.Publish();
    }

    /// <summary>沾地的几块厚液从中心连着摊开。粘住之后亮面退去，边缘收破。</summary>
    /// <param name="age">距离触地的世界秒数。</param>
    private void PaintGround(float age)
    {
        float opening = PixelMotion.EaseOut(InverseLerp(0f, .10f, age));
        float cool = SmoothStep(0f, 1f, InverseLerp(.045f, .22f, age));
        float retreat = SmoothStep(0f, 1f, InverseLerp(.12f, .33f, age));
        float bearing = Atan2(direction.y, direction.x);
        for (int index = 0; index < lobes.Length; index++)
        {
            float jitter = PixelMotion.Noise(seed, index + 11);
            float turn = bearing + (index - 2) * 1.19f + .25f * (jitter - .5f);
            Vector2 axis = new(Cos(turn), Sin(turn));
            float reach = Lerp(.055f, .44f + .21f * jitter, opening);
            lobes[index] = new Lobe(axis, axis * reach,
                Lerp(.32f, .25f - .16f * retreat, opening),
                Lerp(.24f, .17f + .04f * jitter - .13f * retreat, opening));
        }

        for (int index = 0; index < lobes.Length; index++)
        {
            Lobe lobe = lobes[index];
            splashData[index * 3] = lobe.Axis;
            splashData[index * 3 + 1] = lobe.Centre;
            splashData[index * 3 + 2] = new Vector2(lobe.Length, lobe.Width);
        }
        ground.SpellInk(PixelSpellInk.VenomSplash, new Rect(0, 0, Size, Size),
            new Vector4(direction.x, direction.y, Size, Density), new Vector4(age, cool, retreat, lobes.Length),
            data: splashData);

        for (int index = 0; index < 6; index++)
        {
            float variation = PixelMotion.Noise(seed, index + 31);
            float lift = InverseLerp(.016f + .035f * variation, .18f + .04f * variation, age);
            if (lift <= 0f || lift >= 1f) continue;
            float turn = bearing + (index - 2.5f) * .93f + (variation - .5f) * .4f;
            Vector2 stride = new Vector2(Cos(turn), Sin(turn)) * Lerp(.21f, .75f + .05f * variation, PixelMotion.EaseOut(lift));
            Vector2 feet = (Vector2)contact + stride;
            if (!allows(feet)) continue;
            float height = (.14f + .21f * variation) * 4f * lift * (1f - lift);
            Vector3 point = new(feet.x, feet.y, floor(feet) + height);
            Vector2 at = Middle + (ScreenPoint(point) - ScreenPoint(contact)) * Density;
            Bead(upper, at, Lerp(1.7f, .75f, lift), Lerp(.72f, 1.25f, lift), 1f - .70f * lift, cool);
        }
    }

    /// <summary>湿块压在挡面上，余滴只往挡面外侧和下方落。</summary>
    /// <param name="age">实际撞墙后经过的世界秒数。</param>
    private void PaintWall(float age)
    {
        float flatten = PixelMotion.EaseOut(InverseLerp(0f, .075f, age));
        float cool = InverseLerp(.04f, .19f, age);
        float fade = 1f - InverseLerp(.055f, .28f, age);
        Vector3 edge = new Vector3(-normal.y, normal.x, 0f).normalized;
        if (edge == Vector3.zero) edge = Vector3.right;
        for (int index = 0; index < 5; index++)
        {
            float variation = PixelMotion.Noise(seed, index + 51);
            float progress = InverseLerp(.025f + .025f * variation, .18f + .10f * variation, age);
            float side = (index - 2) * (.09f + .14f * variation * flatten);
            Vector3 point = contact + edge * side * (.26f + flatten) + normal * (.027f + .18f * progress);
            point.z = Max(floor(point), point.z + (.06f + .14f * variation) * Sin(PI * progress) -
                (.24f + .19f * variation) * Square(progress));
            Vector2 pixel = Middle + (ScreenPoint(point) - ScreenPoint(contact)) * Density;
            float width = (index == 2 ? Lerp(3.55f, 2.5f, flatten) : 1.35f + 1.15f * variation) * (1f - .67f * progress);
            float stretch = Lerp(.82f, normal.y * normal.y > .45f ? .49f : 1.38f, flatten);
            if (fade > 0f) Bead(upper, pixel, width, stretch, fade, cool);
        }
    }

    /// <summary>用几层实色色块画一颗小液珠，亮度退去后还看得到暗边。</summary>
    /// <param name="canvas">液珠所在的画层。</param>
    /// <param name="at">画层上的像素中心。</param>
    /// <param name="size">液珠半宽。</param>
    /// <param name="stretch">纵向与横向的比例。</param>
    /// <param name="opacity">液珠的可见度。</param>
    /// <param name="cool">湿亮颜色退去的程度。</param>
    private static void Bead(PixelWorldCanvas canvas, Vector2 at, float size, float stretch, float opacity, float cool)
    {
        Vector2 down = new(at.x, Size - at.y);
        canvas.Disc(down, size, size * stretch, BeadInk, opacity);
        if (size < 1f) return;
        canvas.Disc(down + new Vector2(-.22f, -.22f), size * .68f, size * stretch * .70f,
            cool > .63f ? BeadOlive : BeadLeaf, opacity);
        if (cool < .56f)
            canvas.Disc(down + new Vector2(-.29f, -.38f) * size, Max(.52f, size * .32f),
                Max(.52f, size * stretch * .29f), BeadLime, opacity);
    }

    /// <summary>用原版的高度方向将一个真实三维点投到地图画面里。</summary>
    /// <param name="point">实际世界点。</param>
    private Vector2 ScreenPoint(Vector3 point) => (Vector2)point + Vector2.up * (point.z - floor(point));

    /// <summary>用于椭圆深浅和落势的平方。</summary>
    /// <param name="value">归一化位置或经过比例。</param>
    private static float Square(float value) => value * value;

    /// <summary>释放本次画层和投影对象，原版共用图片由游戏保管。</summary>
    public void Dispose()
    {
        shadow.enabled = false;
        UnityEngine.Object.Destroy(shadow.gameObject);
        ground.Dispose();
        upper.Dispose();
    }
}
