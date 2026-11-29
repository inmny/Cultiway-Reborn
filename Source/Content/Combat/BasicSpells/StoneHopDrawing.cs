using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>原版整身负责起落，另画贴地暗影和两种分量不同的短尘。</summary>
internal sealed partial class StoneHopCast
{
    /// <summary>同时覆盖起点、落点和落尘裙边的画布尺寸与每格像素数。</summary>
    private const int CanvasSize = 80;
    private const float Density = 16f;

    /// <summary>投影的暗色和灰褐尘的暗缘、本色、受光面。</summary>
    private const string Shadow = "#24231D", DustEdge = "#514A41", DustBody = "#8F8171", DustTop = "#BCAD97";

    /// <summary>细小蹬痕的可见时长，消失后留一段清楚的空中动作。</summary>
    private const float ScuffTime = .11f;

    /// <summary>贴地画层、露在脚尖前的尘屑层及两层共享的地图中心。</summary>
    private PixelWorldCanvas ground, foreground;
    private Vector2 drawingCenter;

    /// <summary>上次已同步到原版画面的施放时间。</summary>
    private float drawnAt = -1f;

    /// <summary>将两张透明画布固定在同一段路线下方。</summary>
    private void CreateDrawing()
    {
        drawingCenter = (origin + destination) * .5f;
        ground = Own(new PixelWorldCanvas(Root, "跃岩 · 脚下暗影与尘", RenderSortingLayerNames.Objects_4,
            -108, CanvasSize, CanvasSize, Density));
        foreground = Own(new PixelWorldCanvas(Root, "跃岩 · 近侧尘", RenderSortingLayerNames.EffectsTop_5,
            1, CanvasSize, CanvasSize, Density));
        ground.Place(drawingCenter, false);
        foreground.Place(drawingCenter, false);
        if (appearance.Target > 1f) CreateGrandDrawing();
    }

    /// <summary>只弯动原版整身。收身短促，空中微向前，真正落地再压低回正。</summary>
    /// <param name="actor">原版正在绘制的人物。</param>
    /// <param name="renderer">该人物的整身原版画面。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !TracksPose || renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = scale * renderer.sprite.bounds.size.y * .64f;
        float lean = -.11f * load, squash = .22f * load;
        if (launchedAt >= 0f)
        {
            float progress = Mathf.Clamp01((time - launchedAt) / flightTime);
            lean = Mathf.Lerp(.24f, .09f, progress);
            squash = -.07f * (1f - progress);
        }
        if (landedAt >= 0f)
        {
            float recoil = 1f - Mathf.SmoothStep(0f, 1f, (time - landedAt) / .16f);
            lean = .16f * recoil;
            squash = .27f * recoil;
        }

        Vector2 shift = forward * (shoulder * lean);
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -shoulder * squash),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    /// <summary>使用原版这一帧已画出的脚点和高度。尘起后始终停在自己的接触坐标。</summary>
    private void DrawGround()
    {
        if (drawnAt == time) return;
        drawnAt = time;
        ground.Clear();
        if (height > 0f)
        {
            float lift = Mathf.Clamp01(height / peak);
            Vector2 shadow = Pixel(position);
            float width = Mathf.Clamp(Source.actor_scale * Density * 2f, 2.5f, 7f);
            ground.Disc(shadow, width * (1f + .20f * lift), width * .38f, Shadow, .17f * lift);
            ground.Disc(shadow, width * (.85f - .12f * lift), width * .25f, Shadow, .28f * lift);
        }
        if (launchedAt >= 0f && time - launchedAt < ScuffTime) DrawScuff(time - launchedAt);
        if (landedAt >= 0f)
        {
            foreground.Clear();
            DrawLanding(time - landedAt);
            foreground.Publish();
        }
        ground.Publish();
        if (grandCanvas != null) DrawGrand();
    }

    /// <summary>蹬地的少量暗色像素往行进反方向散，离脚后很快收掉。</summary>
    /// <param name="age">从实际起脚算起的世界秒数。</param>
    private void DrawScuff(float age)
    {
        float progress = age / ScuffTime;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 centre = origin - forward * (.12f + .24f * PixelMotion.EaseOut(progress));
        Vector2 near = Pixel(centre + side * .075f);
        Vector2 far = Pixel(centre - side * .10f - forward * .12f);
        ground.Box(near.x - 2f, near.y, 4f - 2f * progress, 1f, DustEdge, .75f * (1f - progress));
        ground.Box(near.x - 1f, near.y - 1f, 2f, 1f, DustBody, .78f * (1f - progress));
        ground.Box(far.x, far.y, 1f, 1f, DustBody, .65f * (1f - progress));
    }

    /// <summary>落地先挤出低矮尘团，一侧先滚开，最后剩几粒贴地碎尘。</summary>
    /// <param name="age">从真实落地算起的世界秒数。</param>
    private void DrawLanding(float age)
    {
        DrawPuff(age, new Vector2(-.95f, .28f), 1.04f);
        DrawPuff(age - .017f, new Vector2(.94f, -.35f), .90f);
        DrawPuff(age - .035f, new Vector2(.42f, .42f), .66f);

        int seed = unchecked((int)Id);
        for (int index = 0; index < 5; index++)
        {
            float progress = (age - .024f - .009f * index) / (.12f + .017f * index);
            if (progress <= 0f || progress >= 1f) continue;
            float lane = PixelMotion.Noise(seed, index) - .5f;
            float side = index % 2 == 0 ? 1f : -1f;
            Vector2 offset = new Vector2(side * (.15f + .47f * PixelMotion.EaseOut(progress)), lane * .56f) +
                forward * .14f;
            Vector2 grain = Pixel(position + offset);
            grain.y -= 5f * progress * (1f - progress);
            PixelWorldCanvas layer = offset.y >= 0f ? ground : foreground;
            layer.Box(grain.x, grain.y, 1f, 1f, index % 2 == 0 ? DustTop : DustBody, 1f - progress);
        }
    }

    /// <summary>用先低后散的折线轮廓画出一团灰褐短尘。</summary>
    /// <param name="age">这一小团离开脚边后的世界秒数。</param>
    /// <param name="direction">在俯视地图上向外滚动的方向。</param>
    /// <param name="weight">这一小团相对于主尘团的大小。</param>
    private void DrawPuff(float age, Vector2 direction, float weight)
    {
        const float duration = .175f;
        if (age < 0f || age >= duration) return;
        float progress = age / duration;
        float spread = PixelMotion.EaseOut(progress);
        float fade = 1f - Mathf.SmoothStep(0f, 1f, progress);
        Vector2 offset = direction * (.085f + .53f * spread) + forward * (.10f * spread);
        PixelWorldCanvas layer = offset.y >= 0f ? ground : foreground;
        Vector2 foot = Pixel(position + offset);
        float width = (4.7f + 1.9f * spread) * weight;
        float rise = (1.4f + 3.5f * Mathf.Sin(Mathf.PI * progress)) * weight;
        float side = direction.x > 0f ? 1f : -1f;
        Vector2 outer = foot + new Vector2(width * side, -.5f);
        Vector2 inner = foot + new Vector2(-width * side * .78f, 1f);
        Vector2 crown = foot + new Vector2(width * side * .26f, -rise);
        layer.Poly(DustEdge, .94f * fade, inner,
            foot + new Vector2(-width * side * .45f, -rise * .72f), crown,
            Vector2.Lerp(crown, outer, .55f) + Vector2.up, outer,
            foot + new Vector2(width * side * .55f, 1.45f));
        layer.Poly(DustBody, fade, Vector2.Lerp(inner, foot, .35f),
            Vector2.Lerp(crown, inner, .32f), crown + Vector2.up,
            Vector2.Lerp(outer, foot, .28f), foot + Vector2.up * .5f);
        layer.Box(crown.x - width * .32f, crown.y + .65f, width * .48f, 1f, DustTop,
            .94f * fade * (1f - progress));
    }

    /// <summary>把地图点换成向下数行的画布像素，两个图层共用同一个脚点。</summary>
    /// <param name="point">地图上的实际位置。</param>
    private Vector2 Pixel(Vector2 point) => new(
        CanvasSize * .5f + (point.x - drawingCenter.x) * Density,
        CanvasSize * .5f - (point.y - drawingCenter.y) * Density);
}
