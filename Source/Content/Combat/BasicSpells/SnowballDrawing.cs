using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用实色雪帽和厚暗腹画雪团，从实际触点压薄，再抖出两种粗细的粉雪。</summary>
internal sealed class SnowballDrawing : IDisposable
{
    /// <summary>贴近原版人物的像素粒度，画布同时容纳离体余粉。</summary>
    private const int Density = 16, Size = 72;

    /// <summary>压实的雪团松开之前，先短促沉下。</summary>
    private const float CollapseTime = .105f;

    /// <summary>碎屑的背面、雪面和粉末颜色。</summary>
    private const string CrumbShade = "#8199AF", CrumbSnow = "#CCDADD", Powder = "#F7F2DF";

    /// <summary>像素中心和独立的原版脚下影子。</summary>
    private static readonly Vector2 Middle = Vector2.one * (Size * .5f);
    private readonly PixelWorldCanvas air;
    private readonly SpriteRenderer shadow;

    /// <summary>本次施放的固定种子、地面取样和本帧画布落点。</summary>
    private readonly int seed;
    private readonly Func<Vector2, float> floor;
    private Vector2 screenOrigin;

    /// <summary>建立透明主体画布和原版球形投影。</summary>
    /// <param name="root">所属世界的施放画层。</param>
    /// <param name="seed">本次施放的种子。</param>
    /// <param name="floor">读取共用地表高度的入口。</param>
    internal SnowballDrawing(Transform root, int seed, Func<Vector2, float> floor)
    {
        this.seed = seed;
        this.floor = floor;
        air = new PixelWorldCanvas(root, "雪球 · 雪团与粉屑", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        var shadowObject = new GameObject("雪球 · 原版投影");
        shadowObject.transform.SetParent(root, false);
        shadow = shadowObject.AddComponent<SpriteRenderer>();
        shadow.enabled = false;
        shadow.sprite = SpriteTextureLoader.getSprite("shadows/projectiles/shadow_ball");
        shadow.sortingLayerName = RenderSortingLayerNames.MapLayer_2;
    }

    /// <summary>每帧跟着实际球心或触点移动画布，先清除上一帧。</summary>
    /// <param name="anchor">雪球当前的世界锚点。</param>
    internal void SetSize(Vector3 size) => air.SetWorldScale(size.x, size.y);

    internal void BeginFrame(Vector3 anchor)
    {
        screenOrigin = ScreenAt(anchor);
        air.Place(screenOrigin, false);
        air.Clear();
        shadow.enabled = false;
    }

    /// <summary>球身从挂点长成。亮帽随飞行稍稍翻转，球影留在地图坐标。</summary>
    /// <param name="centre">真实球心。</param>
    /// <param name="direction">本次投掷的方向。</param>
    /// <param name="progress">沿短弧飞行的进度。</param>
    /// <param name="form">从持物挂点长大的进度。</param>
    internal void Airborne(Vector3 centre, Vector2 direction, float progress, float form)
    {
        if (form <= 0f) return;
        float packed = SmoothStep(0f, 1f, form);
        float radius = SnowballCast.Radius * Lerp(.46f, 1f, packed);
        float release = Sin(progress * PI);
        PaintBall(PixelAt(centre), radius, Roll(direction, progress), Vector2.up,
            .16f * (1f - packed) - .06f * release, 0f);
        PaintShadow(centre, radius, packed);
    }

    /// <summary>把先前经过的轨迹点留成几撮断开的粉粒。</summary>
    /// <param name="born">一撮粉末离开球身时的实际球心。</param>
    /// <param name="direction">投掷方向。</param>
    /// <param name="age">离开球身后经过的世界秒数。</param>
    /// <param name="index">这撮粉在轨迹上的顺序。</param>
    internal void Trail(Vector3 born, Vector2 direction, float age, int index)
    {
        Vector2 across = new(-direction.y, direction.x);
        float fade = 1f - InverseLerp(.035f, .13f, age);
        int key = index * 7;
        Vector2 drift = -direction * (.30f + age * .8f) + across * ((Noise(key) - .5f) * .45f);
        born += (Vector3)drift;
        born.z -= .04f + age * 1.15f;
        if (born.z <= floor(born)) return;
        Vector2 at = RasterAt(born);
        air.Box(at.x, at.y, index % 3 == 0 ? 2f : 1f, 1f, Powder, fade * .68f);
        float side = Noise(key + 1) < .5f ? -1f : 1f;
        air.Box(at.x + side * (2f + age * 9f), at.y - 2f, 1f, 1f, CrumbSnow, fade * .54f);
    }

    /// <summary>压扁的雪团从来向沉到触面，再从贴上的薄边碎成颗粒。</summary>
    /// <param name="centre">停止飞行时的真实球心。</param>
    /// <param name="contact">实际碰到的触点。</param>
    /// <param name="normal">从接触表面指向球心的法线。</param>
    /// <param name="direction">原投掷方向。</param>
    /// <param name="progress">碰撞时的飞行进度。</param>
    /// <param name="age">已经过去的接触世界秒数。</param>
    /// <param name="landed">触面是否为实际地表。</param>
    internal void Breaking(Vector3 centre, Vector3 contact, Vector3 normal, Vector2 direction, float progress, float age,
        bool landed)
    {
        if (age < CollapseTime)
        {
            float press = .66f * PixelMotion.EaseOut(age / .074f);
            float crumble = InverseLerp(.035f, CollapseTime, age);
            Vector3 lowered = Vector3.Lerp(centre, contact, press * .90f);
            Vector2 against = (ScreenAt(centre) - ScreenAt(contact)).normalized;
            if (against == Vector2.zero) against = Vector2.up;
            PaintBall(PixelAt(lowered), SnowballCast.Radius, Roll(direction, progress), against, press, crumble);
            PaintShadow(lowered, SnowballCast.Radius, 1f - crumble);
        }
        Scatter(contact, normal, direction, age, landed);
    }

    /// <summary>在圆胖轮廓里先铺冷色厚暗面，再以偏移的暖白雪帽和细结粒塑造转动。</summary>
    /// <param name="at">球心在画布中的像素点。</param>
    /// <param name="radius">当前球半径。</param>
    /// <param name="roll">雪帽随球身轻翻的角度。</param>
    /// <param name="axis">受压方向在画面中的轴。</param>
    /// <param name="press">沿触面法线压缩的程度。</param>
    /// <param name="crumble">边缘松成粉雪的程度。</param>
    private void PaintBall(Vector2 at, float radius, float roll, Vector2 axis, float press, float crumble)
    {
        float rx = radius * Density;
        int reach = CeilToInt(rx * 1.45f);
        int bottom = Max(0, FloorToInt(at.y) - reach), top = Min(Size - 1, CeilToInt(at.y) + reach);
        int left = Max(0, FloorToInt(at.x) - reach), right = Min(Size - 1, CeilToInt(at.x) + reach);
        float capShift = Sin(roll) * .28f;
        float capSlope = Cos(roll) * .24f;
        air.SpellInk(PixelSpellInk.Snowball, Rect.MinMaxRect(left, Size - top - 1, right + 1, Size - bottom),
                new Vector4(at.x, at.y, rx, roll), new Vector4(axis.x, axis.y, press, crumble),
                new Vector4(capShift, capSlope, Size, seed));
    }

    /// <summary>粗雪先顺势挤出，细粉稍迟离开并散成断点。挡面上的碎雪往外退开。</summary>
    /// <param name="contact">真正的接触位置。</param>
    /// <param name="normal">接触面外侧的方向。</param>
    /// <param name="direction">原本的平面来向。</param>
    /// <param name="age">接触后经过的时间。</param>
    /// <param name="landed">是否在地面散开。</param>
    private void Scatter(Vector3 contact, Vector3 normal, Vector2 direction, float age, bool landed)
    {
        Vector2 outward = landed ? direction : ((Vector2)normal).normalized;
        if (outward == Vector2.zero) outward = -direction;
        Vector2 across = new(-outward.y, outward.x);
        for (int index = 0; index < 25; index++)
        {
            int key = 123 + index * 9;
            bool coarse = index < 7;
            float delay = Lerp(coarse ? .019f : .042f, coarse ? .061f : .108f, Noise(key));
            float life = Lerp(.115f, coarse ? .214f : .248f, Noise(key + 1));
            float local = age - delay;
            if (local < 0f || local >= life) continue;

            float progress = local / life;
            float slide = PixelMotion.EaseOut(progress);
            float side = Noise(key + 2) * 2f - 1f;
            float outwards = Noise(key + 3);
            Vector2 offset = outward * ((landed ? -.10f : .045f) + Lerp(.14f, .59f, outwards) * slide)
                + across * (side * (.09f + Lerp(.38f, .98f, Noise(key + 4)) * slide));
            Vector3 spot = contact + (Vector3)offset;
            float height = Lerp(.10f, coarse ? .31f : .48f, Noise(key + 5));
            spot.z = Max(floor(spot) + .015f, contact.z + .045f + height * Sin(progress * PI) -
                (landed ? .03f : .38f) * progress * progress);
            Vector2 at = RasterAt(spot);
            float opacity = 1f - InverseLerp(coarse ? .44f : .32f, 1f, progress);
            if (coarse)
            {
                float width = Lerp(2f, 4f, Noise(key + 6)) * (1f - progress * .48f);
                float thickness = Max(1f, width * (landed ? .50f : .70f));
                air.Disc(at, width * .65f, thickness, CrumbShade, opacity);
                air.Box(at.x - 1f, at.y - thickness + .5f, width, 1f, CrumbSnow, opacity);
                if (progress < .48f) air.Box(at.x - .5f, at.y - thickness, 1f, 1f, Powder, opacity);
            }
            else
                air.Box(at.x, at.y, Noise(key + 6) > .77f && progress < .46f ? 2f : 1f, 1f,
                    outwards > .49f ? Powder : CrumbSnow, opacity * .82f);
        }
    }

    /// <summary>绘制原版圆影，使用球心正下方的地图坐标与当前离地高度。</summary>
    /// <param name="centre">当前球心。</param>
    /// <param name="radius">当前球半径。</param>
    /// <param name="opacity">球从成形到碎开的可见程度。</param>
    private void PaintShadow(Vector3 centre, float radius, float opacity)
    {
        if (shadow.sprite == null || opacity <= 0f) return;
        float height = InverseLerp(0f, 1.8f, centre.z - floor(centre));
        float width = radius * Lerp(1.82f, 2.22f, height);
        Vector3 size = shadow.sprite.bounds.size;
        shadow.transform.position = new Vector3(centre.x, centre.y, 0f);
        shadow.transform.localScale = new Vector3(width / size.x, width * .66f / size.y, 1f);
        shadow.color = new Color(1f, 1f, 1f, opacity * Lerp(.85f, .46f, height));
        shadow.enabled = true;
    }

    /// <summary>同一次投掷的雪帽连续翻过一小段，左右投掷沿各自的方向翻转。</summary>
    /// <param name="direction">投掷方向。</param>
    /// <param name="progress">飞行进度。</param>
    private static float Roll(Vector2 direction, float progress) =>
        (direction.x < 0f ? -1f : 1f) * (Lerp(-.61f, 1.16f, progress));

    /// <summary>把地图点换成原版的离地显示位置。</summary>
    /// <param name="point">共同空间中的世界坐标。</param>
    private Vector2 ScreenAt(Vector3 point) => new(point.x, point.y + point.z - floor(point));

    /// <summary>把实际显示点换成纵轴从底行起算的画布坐标。</summary>
    /// <param name="point">共同空间中的世界坐标。</param>
    private Vector2 PixelAt(Vector3 point) => Middle + (ScreenAt(point) - screenOrigin) * Density;

    /// <summary>图形工具的行号从顶行起算，与直接写像素的行序相反。</summary>
    /// <param name="point">共同空间中的世界坐标。</param>
    private Vector2 RasterAt(Vector3 point)
    {
        Vector2 pixel = PixelAt(point);
        return new Vector2(pixel.x, Size - pixel.y);
    }

    /// <summary>同一个雪团的细纹与粉雪不会在帧间随机闪动。</summary>
    /// <param name="key">固定的细节编号。</param>
    private float Noise(int key) => PixelMotion.Noise(seed, key);

    /// <summary>把本帧的像素交给原版相机。</summary>
    internal void Publish() => air.Publish();

    /// <summary>施放退出时一起回收雪粒和投影。</summary>
    public void Dispose()
    {
        air.Dispose();
        shadow.enabled = false;
        UnityEngine.Object.Destroy(shadow.gameObject);
    }
}
