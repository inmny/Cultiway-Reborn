using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VenomDartCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用短促的实体矢头、贴地影子和分开的接触画面交代毒矢的实际结果。</summary>
internal sealed partial class VenomDartDrawing : IDisposable
{
    /// <summary>每格的整数像素数、飞行画布与人物提示画布的边长。</summary>
    private const int Density = 14, CanvasSize = 48, CueSize = 32;

    /// <summary>暗紫边、紫色实面、浅紫棱面，以及受光的毒绿。</summary>
    private const string Ink = "#2B193F", Plum = "#674285", Lilac = "#C393DC", Glint = "#F3DCF7",
        Moss = "#4D693F", Leaf = "#97C755", Lime = "#E2F69D";

    /// <summary>地面窄影、出手时的人物后层、前层，以及成功施毒后才建立的贴身提示。</summary>
    private readonly PixelWorldCanvas shadow, behind, front;
    private PixelWorldCanvas cue;
    private readonly Transform root;
    private readonly SpellAppearance appearance;
    private Vector3 launch, endNormal;
    private Vector2 forward;
    private float endAt;
    private FlightEnd ending;
    private bool released;

    /// <summary>建立本次施放用的透明画层，由共用生命周期回收。</summary>
    internal VenomDartDrawing(Transform root, SpellAppearance appearance)
    {
        this.root = root;
        this.appearance = appearance;
        shadow = new PixelWorldCanvas(root, "毒矢 · 窄影", RenderSortingLayerNames.Objects_4, -108,
            CanvasSize, CanvasSize, Density);
        behind = new PixelWorldCanvas(root, "毒矢 · 后层", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "毒矢 · 前层", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>原版整身贴图短收、快送，再回到原姿态。</summary>
    /// <param name="actor">当前绘制的人物。</param><param name="renderer">原版整身贴图。</param>
    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (time >= RecoverAt || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .07f, time) * (1f - Mathf.InverseLerp(.07f, ReleaseAt, time));
        float push = Mathf.InverseLerp(.09f, ReleaseAt, time) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, RecoverAt, time)));
        Vector3 shift = (Vector3)forward * (.17f * push - .10f * pull);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .56f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>先画地面影子与空中矢身，再按实际结局画触点或跟随角色的提示。</summary>
    /// <param name="at">从受理至当前帧的世界秒数。</param>
    internal void Draw(float at, Vector3 centre, Vector3 origin, Vector2 direction, FlightEnd end, float stop,
        Vector3 normal, bool launched, float physical)
    {
        launch = origin;
        forward = direction;
        ending = end;
        endAt = stop;
        endNormal = normal;
        released = launched;
        bool flying = ending == FlightEnd.Flying;
        Vector2 middle = Vector2.one * (CanvasSize * .5f);
        Vector2 axis = new Vector2(forward.x, -forward.y) * (Density * physical);
        Vector2 side = new(-axis.y, axis.x);
        if (side.y > 0f || side.y == 0f && side.x > 0f) side = -side;

        shadow.Place(centre, false);
        Vector2 air = (Vector2)centre + Vector2.up * centre.z;
        behind.Place(air, false);
        front.Place(air, false);
        shadow.Clear();
        behind.Clear();
        front.Clear();

        if (flying || ending == FlightEnd.Missed)
        {
            float fade = 1f - Mathf.InverseLerp(endAt, endAt + MissTime, at);
            float form = flying ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.022f, ReleaseAt, at)) : fade;
            float strength = flying ? Mathf.InverseLerp(.018f, .070f, at) : fade;
            Vector2 tip = flying ? middle + axis * HeadRadius * Mathf.Lerp(.3f, 1f, form) : middle;
            PixelWorldCanvas layer = flying && forward.y > .25f && at < ReleaseAt + .065f ? behind : front;
            DrawDart(layer, tip, axis, side, form, strength, at);
            if (released && flying)
                shadow.Bar(tip - axis * .87f, tip - axis * .05f, 1.35f, Ink,
                    .32f / (1f + centre.z * .55f));
        }
        else
            DrawImpact(middle, axis, side, at - endAt);

        shadow.Publish();
        behind.Publish();
        front.Publish();
        if (appearance.Target > 1f) DrawGrandDart(at, centre, flying);
    }

    /// <summary>矢头用暗缘撑轮廓，切出紫色暗面、绿亮面与短矢杆，尾迹退得比主体快。</summary>
    /// <param name="layer">本帧矢身所在画层。</param><param name="tip">画布上的矢尖。</param>
    /// <param name="axis">每格像素数换算后的射向。</param><param name="side">朝向光源的横向。</param>
    /// <param name="form">成形或收拢程度。</param><param name="strength">本帧的可见程度。</param>
    /// <param name="at">用来推进矢尾和棱面反光的时间。</param>
    private void DrawDart(PixelWorldCanvas layer, Vector2 tip, Vector2 axis, Vector2 side,
        float form, float strength, float at)
    {
        if (strength <= 0f) return;
        Vector2 length = axis * Mathf.Lerp(.28f, 1f, form);
        Vector2 width = side * Mathf.Lerp(.58f, 1f, form);
        Vector2 heel = tip - length * DartLength;
        Vector2 neck = tip - length * .48f;
        if (released && at > ReleaseAt && form > .25f)
        {
            float flight = Mathf.Min(.62f, (at - ReleaseAt) * Speed);
            float flicker = .72f + .28f * Mathf.Sin(at * 44f);
            layer.Bar(heel - axis * flight * .92f + side * .065f, heel - axis * flight * .55f + side * .065f,
                .66f, Plum, .47f * strength);
            layer.Bar(heel - axis * flight * .38f, heel + axis * .05f, .74f, Lilac, .55f * strength * flicker);
        }

        float fin = form * (.075f + .025f * Mathf.Sin(at * 36f));
        layer.Poly(Ink, strength, heel + width * fin, heel + length * .23f + width * .056f,
            neck + width * .09f, neck - width * .085f, heel + length * .15f - width * .055f,
            heel - width * fin, heel + length * .08f);
        layer.Bar(heel + length * .13f, neck, .73f, Plum, strength);
        layer.Poly(Ink, strength, tip, tip - length * .27f + width * HeadRadius,
            neck + width * .15f, neck - width * .155f, tip - length * .23f - width * .17f);
        layer.Poly(Plum, strength, tip - length * .08f, tip - length * .23f - width * .112f,
            neck - width * .098f, neck + width * .075f);
        layer.Poly(Moss, strength, tip - length * .035f, tip - length * .275f + width * .166f,
            neck + width * .10f, tip - length * .24f - width * .026f);
        layer.Poly(Leaf, strength, tip - length * .080f, tip - length * .275f + width * .133f,
            tip - length * .417f + width * .081f, tip - length * .237f + width * .037f);
        Vector2 glint = tip - length * (.14f + .045f * Mathf.Sin(at * 27f)) + width * .046f;
        layer.Bar(glint, glint - length * .13f + width * .068f, .69f, Lime, strength * .96f);
    }

    /// <summary>触敌时矢头压扁并裂开，撞墙时碎片沿墙面及来路甩回。</summary>
    /// <param name="point">实际触点在画布上的位置。</param><param name="axis">每格像素数换算后的射向。</param>
    /// <param name="side">射向侧面。</param><param name="age">从触点起算的世界秒数。</param>
    private void DrawImpact(Vector2 point, Vector2 axis, Vector2 side, float age)
    {
        if (age >= ImpactTime) return;
        bool blocked = ending == FlightEnd.Blocked;
        Vector2 surface = new(endNormal.x, -endNormal.y);
        Vector2 across = blocked && surface.sqrMagnitude > .0001f
            ? new Vector2(-surface.y, surface.x).normalized * Density : side;
        float opening = PixelMotion.EaseOut(Mathf.InverseLerp(.015f, ImpactTime, age));
        float flash = 1f - Mathf.InverseLerp(.020f, .078f, age);
        if (flash > 0f)
        {
            Vector2 spine = axis * Mathf.Lerp(.33f, .13f, opening);
            Vector2 spread = across * Mathf.Lerp(.17f, blocked ? .45f : .31f, opening);
            front.Poly(Plum, flash, point - spine, point + spread, point + spine * (blocked ? .05f : .35f),
                point - spread * .70f);
            front.Bar(point - spread * .40f, point + spread * .66f, 1.1f, Lilac, flash);
            front.Disc(point, 1.25f, 1.25f, Glint, flash);
        }

        for (int index = 0; index < 3; index++)
        {
            float scatter = Mathf.InverseLerp(index * .014f, ImpactTime - index * .018f, age);
            if (scatter <= 0f || scatter >= 1f) continue;
            float offset = index == 1 ? -.37f : .24f + index * .10f;
            Vector2 travel = across * offset + axis * (blocked ? -.65f + index * .11f : -.20f + index * .19f);
            Vector2 chip = point + travel * PixelMotion.EaseOut(scatter);
            front.Bar(chip - travel.normalized * Mathf.Lerp(3.4f, 1.3f, scatter), chip,
                Mathf.Lerp(1f, .55f, scatter), scatter < .42f ? Lilac : Plum, 1f - scatter);
        }
    }

    /// <summary>短暂的绿毒块贴着目标上移，确有这次状态且仍有效时才显示。</summary>
    /// <param name="age">从确认施毒起算的世界秒数。</param>
    internal void DrawPoisonCue(float age, Actor victim, Entity poison, Vector2 direction)
    {
        cue?.Clear();
        if (age < CueTime && victim?.data != null && victim.isAlive() &&
            CombatStatusEffects.TryGetActiveStatus(victim, StatusEffects.Poison, out Entity active) && active == poison)
        {
            cue ??= new PixelWorldCanvas(root, "毒矢 · 中毒提示", RenderSortingLayerNames.EffectsTop_5, 2,
                CueSize, CueSize, Density);
            Vector3 foot = SpatialActorPose.Foot(victim);
            float chest = SpatialActorPose.Height(victim) * .62f;
            cue.Place((Vector2)foot + Vector2.up * (foot.z + chest), false);
            float outward = direction.x < 0f ? -1f : 1f;
            for (int index = 0; index < 2; index++)
            {
                float delay = index * .057f;
                float progress = Mathf.InverseLerp(delay, CueTime - delay * .23f, age);
                float opacity = 1f - Mathf.InverseLerp(.49f, 1f, progress);
                if (age < delay || opacity <= 0f) continue;
                Vector2 spot = Vector2.one * (CueSize * .5f) + new Vector2(
                    outward * (2f + index * 4f + progress * (2f + index)), 2f - progress * (7f + index * 2f));
                float width = Mathf.Lerp(index == 0 ? 2.8f : 2.1f, .8f, progress);
                cue.Disc(spot, width, width * .80f, Ink, opacity);
                cue.Disc(spot + new Vector2(-.35f, -.45f), width * .65f, width * .54f,
                    progress < .48f ? Leaf : Moss, opacity);
                if (progress < .32f) cue.Box(spot.x - 1f, spot.y - 1.5f, 1, 1, Lime, opacity);
            }
        }
        cue?.Publish();
    }

    public void Dispose()
    {
        shadow.Dispose();
        behind.Dispose();
        front.Dispose();
        cue?.Dispose();
        grandGround?.Dispose();
        grandBody?.Dispose();
    }
}
