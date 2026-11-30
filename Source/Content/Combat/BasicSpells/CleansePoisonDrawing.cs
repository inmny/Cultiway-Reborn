using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CleansePoisonCast;
using static Cultiway.Content.Combat.BasicSpells.CleansePoisonDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class CleansePoisonCast
{
    private CleansePoisonDrawing drawing;

    /// <summary>建立独立画层，方便让人物挡住身后的那半道水纹。</summary>
    private void CreateDrawing()
    {
        drawing = Own(new CleansePoisonDrawing(Root, unchecked((int)Id)));
        if (IsGrand) CreateGrandDrawing();
    }

    /// <summary>短蓄时预收重心，送息向前一挪，随后回正。</summary>
    private Vector3 BodyShift()
    {
        float turnAt = releasedAt >= 0f ? releasedAt : resolvedAt;
        return ShiftAt(Source, forward, time, turnAt, releasedAt >= 0f);
    }

    private static Vector3 ShiftAt(Actor actor, Vector2 forward, float time, float turnAt, bool released)
    {
        float weight = turnAt < 0f
            ? Mathf.SmoothStep(0f, -.11f, time / GatherTime)
            : (released ? .13f : -.11f) * (1f - PixelMotion.EaseOut((time - turnAt) / EmptyAfter));
        return (Vector3)forward * (SpatialActorPose.Height(actor) * weight);
    }

    /// <summary>用原版整身贴图表现施术者的方向和重心。</summary>
    /// <param name="actor">原版当前绘制的人物。</param>
    /// <param name="renderer">该人物的贴图绘制器。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive) return false;
        float turnAt = releasedAt >= 0f ? releasedAt : resolvedAt;
        return PaintSend(actor, renderer, forward, time, turnAt, releasedAt >= 0f);
    }

    internal static bool PaintSend(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, float turnAt,
        bool released)
    {
        if (renderer.sprite == null) return false;
        if (turnAt >= 0f && time - turnAt >= EmptyAfter) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, ShiftAt(actor, forward, time, turnAt, released),
            shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>依次提交施术者净息、受术提示或已经确认的接触画面。</summary>
    /// <param name="reachable">仍可显示受术提示时为真。</param>
    private void Draw(bool reachable)
    {
        if (resolvedAt < 0f)
        {
            bool inFlight = releasedAt >= 0f;
            float travel = inFlight ? Mathf.Clamp01((time - releasedAt) / FlightTime) : 0f;
            Vector2 direction = inFlight ? (Project(touch) - Project(hand)).normalized : forward;
            drawing.Travel(Vector3.Lerp(hand, touch, travel), direction, reachable ? (Vector2?)recipient.current_position : null,
                recipientHeight, Mathf.Clamp01(time / GatherTime), travel, inFlight, Vector3.one);
        }
        else if (removed > 0)
            drawing.Finish(touch, forward, recipientHeight, time - resolvedAt, true, recovered > 0, Vector3.one);
        else drawing.Finish(hand, forward, recipientHeight, time - resolvedAt, false, false, Vector3.one);
        if (IsGrand) DrawGrand(reachable);
    }
}

internal sealed class CleansePoisonDrawing : IDisposable
{
    private const int Density = 12, Size = 72;
    internal const string Deep = "#1C3A4B", Teal = "#48878E", Glass = "#8EDDD6", Glint = "#E8FFF2",
        StainEdge = "#374124", Stain = "#82983C";
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);
    private readonly PixelWorldCanvas pulse, back, front;
    private readonly int seed;
    private Vector2 forward;

    internal CleansePoisonDrawing(Transform root, int seed)
    {
        this.seed = seed;
        pulse = new PixelWorldCanvas(root, "涤毒 · 聚息", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        back = new PixelWorldCanvas(root, "涤毒 · 身后", RenderSortingLayerNames.Objects_4, -62, Size, Size, Density);
        front = new PixelWorldCanvas(root, "涤毒 · 触面", RenderSortingLayerNames.EffectsTop_5, 2, Size, Size, Density);
    }

    internal void Travel(Vector3 point, Vector2 direction, Vector2? foot, float height, float gather, float progress,
        bool released, Vector3 size)
    {
        Begin(size);
        DrawPulse(Centre, point, direction, Mathf.SmoothStep(0f, 1f, gather), progress, released);
        if (foot.HasValue) DrawRecipient(Centre, foot.Value, height, gather);
        Publish();
    }

    internal void Finish(Vector3 point, Vector2 direction, float height, float age, bool cleared, bool recovered, Vector3 size)
    {
        Begin(size);
        forward = direction;
        if (cleared)
        {
            float scale = Mathf.Clamp(height * Density, 12f, 32f);
            back.Place(Project(point), false);
            front.Place(Project(point), false);
            DrawWash(Centre, scale, age);
            DrawPeel(Centre, scale, age);
            if (recovered) DrawBreath(Centre, scale, age);
        }
        else
        {
            float fade = 1f - Mathf.Clamp01(age / EmptyAfter);
            pulse.Place(Project(point), false);
            pulse.Disc(Centre, 3f * fade, 1.6f * fade, Teal, fade);
        }
        Publish();
    }

    private void Begin(Vector3 size)
    {
        float plane = Mathf.Sqrt(size.x * size.y);
        pulse.SetWorldScale(plane, size.z);
        back.SetWorldScale(plane, size.z);
        front.SetWorldScale(plane, size.z);
        pulse.Clear();
        back.Clear();
        front.Clear();
    }

    private void Publish()
    {
        pulse.Publish();
        back.Publish();
        front.Publish();
    }

    public void Dispose()
    {
        pulse.Dispose();
        back.Dispose();
        front.Dispose();
    }

    /// <summary>实际补回体力后，两片净息从身侧错时提起，再向内折收。</summary>
    /// <param name="contact">触点在画布上的像素坐标。</param>
    /// <param name="scale">受术人物的像素高度。</param>
    /// <param name="age">确认清毒后经过的世界秒数。</param>
    private void DrawBreath(Vector2 contact, float scale, float age)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float phase = (age - (side < 0 ? .105f : .145f)) / .29f;
            if (phase <= 0f || phase >= 1f) continue;
            float lift = PixelMotion.EaseOut(phase);
            float fade = Mathf.InverseLerp(1f, .65f, phase);
            float width = scale * Mathf.Lerp(.17f, .06f, lift);
            Vector2 fold = contact + new Vector2(side * scale * Mathf.Lerp(.67f, .47f, lift),
                scale * Mathf.Lerp(.26f, -.39f, lift));
            Vector2 crest = fold + new Vector2(-side * width, -width);
            Vector2 heel = fold + new Vector2(-side * width * .6f, width * 1.25f);
            front.Poly(Deep, fade, crest, fold + Vector2.right * (side * width * .42f), heel, fold);
            front.Bar(crest, fold, 1.1f, Glass, fade);
            if (phase < .45f) front.Box(crest.x, crest.y, 1.6f, 1f, Glint, fade);
        }
    }

    /// <summary>两条暗青折边向掌前夹拢，离手后压成窄片，沿实际触点方向滑出。</summary>
    /// <param name="centre">净息在画布上的中心。</param>
    private void DrawPulse(Vector2 centre, Vector3 point, Vector2 direction, float gather, float travel, bool inFlight)
    {
        pulse.Place(Project(point), false);
        Vector2 axis = new(direction.x, -direction.y);
        Vector2 side = new(-axis.y, axis.x);
        float spread = inFlight ? Mathf.Lerp(2.6f, 1.25f, travel) : Mathf.Lerp(6.5f, 2.25f, gather);
        float length = Mathf.Lerp(3.5f, 6f, gather) + travel * 2f;
        for (int edge = -1; edge <= 1; edge += 2)
        {
            Vector2 fold = centre + side * (edge * spread);
            pulse.Poly(Deep, .9f, fold - axis * length, fold + side * (edge * 1.6f),
                centre + axis * 3f, fold - axis * 1.5f - side * (edge * 1.2f));
            pulse.Bar(fold - axis * (length * .66f), fold, .7f, Teal);
        }
        if (gather > .65f) pulse.Bar(centre - axis * 2f, centre + axis * 2f, .7f, Teal, gather);
    }

    /// <summary>以两小段暗边在脚边标出指定人物，随聚息向内收紧。</summary>
    /// <param name="centre">受术者脚下在画布上的像素位置。</param>
    private void DrawRecipient(Vector2 centre, Vector2 foot, float height, float gather)
    {
        back.Place(foot, false);
        float span = Mathf.Clamp(height * Density * .53f, 5f, 16f);
        span += 2f * (1f - gather);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 corner = centre + new Vector2(side * span, 1.5f);
            back.Bar(corner, corner + new Vector2(side * -3f, 3f), 1.25f, Deep);
            back.Bar(corner, corner + new Vector2(side * -3f, 3f), .55f, Teal);
        }
    }

    /// <summary>暗缘先从接触面打开，薄亮沿掠过身前，随后断成短纹。</summary>
    /// <param name="contact">触点在画布上的像素位置。</param>
    /// <param name="scale">受术人物的像素高度。</param>
    /// <param name="age">确认移除后经过的秒数。</param>
    private void DrawWash(Vector2 contact, float scale, float age)
    {
        float spread = PixelMotion.EaseOut(age / .24f);
        float opacity = 1f - Mathf.InverseLerp(.14f, .33f, age);
        if (opacity <= 0f) return;
        Vector2 centre = contact + new Vector2(forward.x, -forward.y) * (scale * .23f * spread) -
            Vector2.up * (scale * .14f * spread);
        float width = scale * Mathf.Lerp(.08f, .65f, spread);
        float depth = scale * Mathf.Lerp(.08f, .23f, spread);
        float turn = forward.x < 0f ? 0f : Mathf.PI;
        for (int segment = 0; segment < 20; segment++)
        {
            float along = segment / 19f;
            float opensAt = .10f * Mathf.Abs(along - .5f) * 2f;
            float fill = opacity * Mathf.InverseLerp(opensAt - .018f, opensAt + .022f, age);
            if (fill <= 0f || segment % (age > .16f ? 3 : 7) == 0) continue;
            float angle = turn + (along - .5f) * Mathf.Lerp(1.65f, 5.35f, spread);
            Vector2 radial = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 point = centre + new Vector2(radial.x * width, radial.y * depth);
            Vector2 alongRim = new Vector2(-radial.y * width, radial.x * depth).normalized;
            float stroke = Mathf.Lerp(.85f, scale * .10f, fill);
            PixelWorldCanvas layer = radial.y < 0f ? back : front;
            layer.Bar(point - alongRim * stroke, point + alongRim * stroke, 1.35f, Deep, fill);
            layer.Bar(point - alongRim * stroke, point + alongRim * stroke, .78f, Glass, fill);
            if (radial.y > .18f && age < .15f && segment % 3 == 1)
                layer.Box(point.x, point.y, 2f, 1f, Glint, fill);
        }
    }

    /// <summary>让污片从原触面依次翘起，分成短屑向外滑落。</summary>
    /// <param name="contact">实际接触位置在画布上的像素坐标。</param>
    /// <param name="scale">受术人物的像素高度。</param>
    /// <param name="age">确认移除后经过的秒数。</param>
    private void DrawPeel(Vector2 contact, float scale, float age)
    {
        float away = forward.x < 0f ? 1f : -1f;
        for (int flake = 0; flake < 5; flake++)
        {
            float phase = (age - .019f * flake) / (.33f + .018f * flake);
            if (phase < 0f || phase >= 1f) continue;
            float shape = PixelMotion.Noise(seed, flake);
            float lift = PixelMotion.EaseOut(phase);
            float opacity = 1f - Mathf.InverseLerp(.62f, 1f, phase);
            Vector2 basePoint = contact + new Vector2(away * (.4f + shape * 1.4f), (flake - 2f) * scale * .105f);
            Vector2 hinge = basePoint + new Vector2(away * lift * scale * (.38f + shape * .28f),
                scale * (phase * phase * .19f - lift * .23f));
            float width = scale * (.18f + shape * .10f) * (1f - phase * .8f);
            float curl = scale * Mathf.Sin(phase * Mathf.PI) * .14f;
            Vector2 tip = hinge + new Vector2(away * width, -1f - curl);
            front.Poly(StainEdge, opacity, hinge + new Vector2(-away * 1.2f, -1.6f),
                Vector2.Lerp(hinge, tip, .45f) + new Vector2(0f, -1.4f), tip,
                tip + new Vector2(-away * (.45f * width), 2f), hinge + new Vector2(0f, 2f));
            front.Bar(Vector2.Lerp(hinge, tip, .28f), Vector2.Lerp(hinge, tip, .85f), .68f, Stain, opacity);
            if (phase > .28f)
            {
                Vector2 fleck = tip + new Vector2(away * (phase * scale * .28f), phase * scale * .22f);
                front.Box(fleck.x, fleck.y, phase > .65f ? 1f : 2f, 1f, Stain, opacity * .75f);
            }
        }
    }

    /// <summary>把高出地面的触点投到原版屏幕纵向。</summary>
    /// <param name="point">地面位置和离地高度。</param>
    internal static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);
}
