using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FishLeapCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>整身由原版画。水唇、甩下的水滴和干岸的湿脚点随实际起落出现。</summary>
internal sealed partial class FishLeapDrawing : IDisposable
{
    /// <summary>每格十六像素，同时容下水和近岸的两个脚点。</summary>
    private const int Size = 64;
    private const float Density = 16f;

    /// <summary>水的暗面、本色与反光，以及明暗地表上都能读到的湿脚印。</summary>
    private const string WaterEdge = "#234C69", Water = "#449BB9", Rim = "#AAE4DD", Glint = "#E0F7E8";
    private const string WetFoot = "#4C5146";

    /// <summary>贴地层和露在脚边的水滴层，固定在同一段路线中间。</summary>
    private PixelWorldCanvas ground, foreground;
    private Vector2 drawingCenter;
    private readonly Vector2 origin, destination, forward;
    private readonly bool returning;
    private readonly float flightTime;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private readonly MapBox map = World.world;
    private Vector2 foot;
    private float height, time, launchedAt, landedAt;

    /// <summary>上一张画布对应的实际施放时间。</summary>
    private float drawnAt = -1f;

    /// <summary>沿用原版人物前后的效果画层，由这次施放一起收回。</summary>
    internal FishLeapDrawing(Transform root, Vector2 origin, Vector2 destination, bool returning, float flightTime,
        int seed, SpellAppearance appearance)
    {
        this.origin = origin;
        this.destination = destination;
        this.returning = returning;
        this.flightTime = flightTime;
        this.seed = seed;
        this.appearance = appearance;
        forward = (destination - origin).normalized;
        drawingCenter = (origin + destination) * .5f;
        ground = new PixelWorldCanvas(root, "鱼跃 · 水面与湿脚点", RenderSortingLayerNames.Objects_4,
            -108, Size, Size, Density);
        foreground = new PixelWorldCanvas(root, "鱼跃 · 水唇与水滴", RenderSortingLayerNames.EffectsTop_5,
            1, Size, Size, Density);
        ground.Place(drawingCenter, false);
        foreground.Place(drawingCenter, false);
        if (appearance.Target > 1f) CreateGrandDrawing(root);
    }

    /// <summary>用原版泳姿收身，跃起后整张贴图送向干岸，脚碰岸才压实回正。</summary>
    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float time, float launchedAt,
        float landedAt, float flightTime, bool returning)
    {
        if (renderer.sprite == null) return false;
        float lean, tuck;
        if (landedAt >= 0f)
        {
            float press = 1f - Mathf.SmoothStep(0f, 1f, (time - landedAt) / (returning ? ReturnRecovery : Recovery));
            lean = .16f * press;
            tuck = .25f * press;
        }
        else if (launchedAt >= 0f)
        {
            float air = Mathf.Clamp01((time - launchedAt) / flightTime);
            lean = Mathf.Lerp(.29f, .10f, air);
            tuck = Mathf.Lerp(-.16f, .06f, air);
        }
        else
        {
            float load = Mathf.SmoothStep(0f, 1f, time / Windup);
            lean = -.08f * load;
            tuck = .16f * load;
        }

        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .63f;
        Vector2 shift = forward * (shoulder * lean);
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -shoulder * tuck),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    internal void Draw(Vector2 point, float rise, float age, float launch, float land)
    {
        foot = point;
        height = rise;
        time = age;
        launchedAt = launch;
        landedAt = land;
        DrawWater();
        if (wakeGround == null) return;
        if (returning) DrawGrandReturn(appearance);
        else DrawGrandWake(appearance);
    }

    public void Dispose()
    {
        ground.Dispose();
        foreground.Dispose();
        wakeGround?.Dispose();
        wakeCrest?.Dispose();
    }

    /// <summary>从实际出水与落岸时点取画面，空中只留少数离脚的水滴。</summary>
    private void DrawWater()
    {
        if (drawnAt == time) return;
        drawnAt = time;
        ground.Clear();
        foreground.Clear();

        if (height > 0f)
            ground.Disc(Pixel(foot), 3.4f, 1.35f, WetFoot, .24f + .11f * height / Peak);

        if (launchedAt >= 0f)
        {
            float age = time - launchedAt;
            if (returning) DrawReturnWake();
            else
            {
                DrawLip(age);
                DrawDrops(age);
            }
        }
        if (!returning && landedAt >= 0f) DrawBank(time - landedAt);

        ground.Publish();
        foreground.Publish();
    }

    /// <summary>只在实际入水的脚边画低涟漪，稳住泳姿后水纹散开。</summary>
    private void DrawReturnWake()
    {
        if (!IsShallow(TileAt(map, foot))) return;
        float settle = landedAt < 0f ? 0f : Mathf.Clamp01((time - landedAt) / ReturnRecovery);
        Vector2 centre = Pixel(foot - forward * .12f);
        Vector2 side = new(-forward.y, -forward.x);
        float span = 3f + 5f * settle;
        ground.Disc(centre, span, 2.4f + settle, WaterEdge, .75f * (1f - settle));
        foreground.Bar(centre + side * span, centre + side * 1.5f, .9f, Rim, 1f - settle);
        foreground.Bar(centre - side * span, centre - side * 1.5f, .9f, Rim, 1f - settle);
    }

    /// <summary>一小片有暗腹的水唇往后立起，先翻开亮边，再降回出水点。</summary>
    /// <param name="age">从实际出水算起的世界秒数。</param>
    private void DrawLip(float age)
    {
        const float life = .15f;
        if (age >= life) return;
        float progress = age / life;
        float rise = Mathf.Lerp(1.3f, 5.8f, PixelMotion.EaseOut(Mathf.Clamp01(progress * 3f))) *
            (1f - Mathf.SmoothStep(0f, 1f, (progress - .34f) / .66f));
        float span = 3.2f + 3.4f * progress;
        float opacity = 1f - Mathf.SmoothStep(0f, 1f, (progress - .44f) / .56f);
        Vector2 root = Pixel(origin - forward * (.07f + .12f * progress));
        float tip = Mathf.Abs(forward.x) > .1f ? -Mathf.Sign(forward.x) : 1f;
        Vector2 left = root + new Vector2(-span, 0f), right = root + new Vector2(span, .4f);
        Vector2 front = root + new Vector2(tip * span * .59f, -rise);
        Vector2 curl = root + new Vector2(-tip * span * .49f, -rise * .59f);
        Vector2 fold = root + new Vector2(tip * .55f, -rise * .41f);
        ground.Disc(root, span + .9f, 1.6f, WaterEdge, .70f * opacity);
        foreground.Poly(WaterEdge, opacity, left, tip < 0f ? front : curl, fold, tip < 0f ? curl : front,
            right, root + new Vector2(span * .32f, 1.5f), root + new Vector2(-span * .54f, 1.1f));
        foreground.Poly(Water, opacity, Vector2.Lerp(left, root, .2f), tip < 0f ? front : curl, fold,
            tip < 0f ? curl : front, Vector2.Lerp(right, root, .24f), root + Vector2.up * .35f);
        foreground.Bar(front, fold, .55f, Rim, opacity);
        if (progress < .48f) foreground.Box(front.x, front.y, 1f, 1f, Glint, opacity);
    }

    /// <summary>水珠逐粒脱离，慢于人物，垂落时收成深色单像素。</summary>
    /// <param name="age">从真的离开水面算起的世界秒数。</param>
    private void DrawDrops(float age)
    {
        Vector2 side = new(-forward.y, forward.x);
        for (int index = 0; index < 5; index++)
        {
            float delay = .018f + index * .017f;
            float progress = (age - delay) / (.128f + index * .010f);
            if (progress <= 0f || progress >= 1f) continue;
            float lane = (PixelMotion.Noise(seed, index) - .5f) * .74f;
            float drift = index < 3 ? -.26f : Vector2.Distance(origin, destination) * .28f;
            Vector2 drop = Pixel(origin + forward * (drift * progress + index * .045f) +
                side * (lane * (.25f + progress)));
            drop.y -= 4f * progress * (1f - progress) * (3.7f + index * .25f);
            foreground.Box(drop.x, drop.y, 1f, progress < .65f ? 2f : 1f, WaterEdge, 1f - progress * .66f);
            foreground.Box(drop.x, drop.y, 1f, 1f, progress < .58f ? Rim : Water, 1f - progress * .69f);
        }
    }

    /// <summary>脚跟碰到真正干岸才压出扁湿痕，两侧水点落定后很快退色。</summary>
    /// <param name="age">从确认落岸算起的世界秒数。</param>
    private void DrawBank(float age)
    {
        if (age >= Recovery) return;
        float progress = age / Recovery;
        float spread = PixelMotion.EaseOut(progress), shade = 1f - progress;
        Vector2 contact = Pixel(foot - forward * .05f);
        ground.Disc(contact, 3.5f + 1.2f * spread, 1.35f, WetFoot, .83f * shade);
        ground.Disc(contact + Vector2.up * .6f, 2.2f, .7f, WaterEdge, .69f * shade);
        foreground.Box(contact.x - 1f, contact.y + 1f, 2f, 1f, Water, .92f * shade);
        foreground.Box(contact.x - 3f - 2f * spread, contact.y + 1.45f, 1f, 1f, Rim, .84f * shade);
        foreground.Box(contact.x + 3f + 2f * spread, contact.y - .2f, 1f, 1f, Water, .85f * shade);
    }

    /// <summary>把实际地图点换到向下数行的同一张画布。</summary>
    /// <param name="point">脚点或水滴的地图坐标。</param>
    private Vector2 Pixel(Vector2 point) => new(
        Size * .5f + (point.x - drawingCenter.x) * Density,
        Size * .5f - (point.y - drawingCenter.y) * Density);
}
