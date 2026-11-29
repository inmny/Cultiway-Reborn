using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原版整身贴图和脚后的一层风痕表现引风步。</summary>
internal sealed partial class WindStepCast
{
    /// <summary>风痕画布的边长和每格像素数。</summary>
    private const int CanvasSize = 72;
    private const float Density = 12f;

    /// <summary>贴地风痕的暗边、青绿本色和仅靠近蹬地处的亮芯。</summary>
    private const string Rim = "#234C50", Wind = "#78BCAC", Crest = "#CCEDC7";

    /// <summary>放在人物身后的单层贴地像素画布及其固定地图中心。</summary>
    private PixelWorldCanvas ground;
    private Vector2 drawingCenter;

    /// <summary>画布已经画到的时点，世界暂停时沿用这一帧。</summary>
    private float drawnAt;

    /// <summary>用一张同时覆盖起点、落点和侧向余势的透明画布。</summary>
    private void CreateDrawing()
    {
        drawingCenter = (origin + destination) * .5f;
        ground = Own(new PixelWorldCanvas(Root, "引风步 · 脚后风痕", RenderSortingLayerNames.Objects_4,
            -108, CanvasSize, CanvasSize, Density));
        ground.Place(drawingCenter, false);
        CreateGrandWake();
    }

    /// <summary>原版贴图的脚底留在原版位置，上身依次后收、前倾、回正。</summary>
    /// <param name="actor">原版当前要画的人物。</param>
    /// <param name="renderer">该人物本帧的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true || !CanStand(actor) ||
            !actor.current_position.Equals(position) || renderer.sprite == null)
            return false;

        float load = Mathf.InverseLerp(0f, Windup, time) *
            (1f - Mathf.InverseLerp(Windup, Windup + .045f, time));
        float drive = settledAt < 0f ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(Windup, Windup + Travel, time)) : 0f;
        float brake = settledAt < 0f ? 0f : 1f - Mathf.InverseLerp(settledAt, settledAt + .095f, time);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (shoulder * (.28f * drive + .12f * brake - .14f * load));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * (.19f * load + .09f * drive + .13f * brake)),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    /// <summary>用原版已画过的人物位置画两缕风，收步后风痕从脚后向两侧散开。</summary>
    private void DrawWake()
    {
        if (drawnAt == time) return;
        drawnAt = time;
        ground.Clear();
        float distance = Vector2.Dot(position - origin, forward);
        if (distance > 0f)
        {
            float spread = settledAt < 0f ? 0f : Mathf.InverseLerp(settledAt, settledAt + Settle, time);
            float speed = settledAt < 0f
                ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(Windup, Windup + Travel, time))
                : 1f - spread;
            float length = Mathf.Min(distance, .40f + (settledAt < 0f ? .95f : .49f) * speed);
            DrawRibbon(length, .15f + .21f * spread, .10f + .06f * speed, spread, 1f - spread);
            DrawRibbon(length * .66f, -.19f - .23f * spread, .075f, spread, .72f * (1f - spread));
        }
        ground.Publish();
    }

    /// <summary>画一缕脚后窄风，用暗边和短亮块让它在草地上也能读出方向。</summary>
    /// <param name="length">从真实脚点量起的尾部距离。</param>
    /// <param name="offset">风痕往路径侧面移开的距离。</param>
    /// <param name="width">风痕最宽处的一半。</param>
    /// <param name="spread">收步后逐渐散开的比例。</param>
    /// <param name="opacity">这缕风现在的整体透明度。</param>
    private void DrawRibbon(float length, float offset, float width, float spread, float opacity)
    {
        Vector2 side = new(-forward.y, forward.x);
        float inset = Mathf.Min(length * .35f, .16f + .27f * spread);
        Vector2 tip = position - forward * inset + side * (offset * .65f);
        Vector2 tail = position - forward * length + side * offset;
        Vector2 shoulder = Vector2.Lerp(tail, tip, .72f);
        Vector2 edge = side * (width * (1f - .55f * spread));
        ground.Poly(Rim, opacity * .86f, Pixel(tail), Pixel(shoulder + edge), Pixel(tip), Pixel(shoulder - edge));
        ground.Poly(Wind, opacity * .9f, Pixel(Vector2.Lerp(tail, shoulder, .30f)),
            Pixel(shoulder + edge * .50f), Pixel(tip), Pixel(shoulder - edge * .36f));
        ground.Bar(Pixel(shoulder), Pixel(Vector2.Lerp(shoulder, tip, .76f)), .66f,
            Crest, opacity * (1f - spread));
    }

    /// <summary>把地面坐标换成画布中向下增长的像素坐标。</summary>
    /// <param name="point">地图上的真实位置。</param>
    private Vector2 Pixel(Vector2 point) => new(
        CanvasSize * .5f + (point.x - drawingCenter.x) * Density,
        CanvasSize * .5f - (point.y - drawingCenter.y) * Density);
}
