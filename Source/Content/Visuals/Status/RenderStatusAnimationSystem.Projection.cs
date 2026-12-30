using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Libraries;
using Cultiway.Core.PixelFx;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Status;

public sealed partial class RenderStatusAnimationSystem
{
    private static readonly string[] phases = ["formation:metal", "formation:wood", "formation:water", "formation:fire", "formation:earth"];
    /// <summary>状态本身提供起止时点、减伤脉冲和当前相位。只取当前持有者的原版整身帧。</summary>
    private bool Project(in Cue cue, Vector3 foot, float age, float release, float pulse)
    {
        var form = cue.Settings.Form;
        if (form is not (StatusSpatialForm.BodyProjection or StatusSpatialForm.SoulProjection or
            StatusSpatialForm.PhaseProjection or StatusSpatialForm.BladeProjection)) return false;
        float fade = SmoothStep(1, 0, Max(0, release) / StatusMotion.ReleaseTime);
        float rise = SmoothStep(0, 1, age / .24f);
        float t = age + Max(0, release);
        pulse += Max(0, release);
        float power = rise * fade;
        float size = Clamp(SpatialActorPose.Height(cue.Actor) * 2.75f + .28f * BattleSpellScale.Resolve(cue.Actor.GetExtend()), 2.5f, 4.6f);
        float span = size * (.68f + .32f * rise);
        float lift = size * (.18f + .14f * rise + .18f * (1 - fade) + .022f * Sin(t * 3));
        Vector3 center = foot + new Vector3(0, .32f, lift + span * .5f);
        string id;
        switch (form)
        {
            case StatusSpatialForm.BodyProjection:
                id = "formation:body";
                float impact = 1 - Clamp01(pulse / .32f);
                center -= (Vector3)cue.Direction * (.24f * impact);
                ActorProjection.Paint(drawing, ActorProjection.Read(cue.Actor), center, span,
                    new Color(1, .83f + .17f * impact, .52f + .48f * impact, power * (.85f + .15f * impact)));
                Sparks(center, span, power, t, new Color(1, .77f, .25f));
                if (impact > 0) Contact(center, cue.Direction, span, impact * fade);
                break;
            case StatusSpatialForm.SoulProjection:
                id = "formation:soul";
                center.z += .22f;
                ActorProjection.Paint(drawing, ActorProjection.Read(cue.Actor), center, span * .51f,
                    new Color(.62f, .94f, 1, power));
                for (int i = 0; i < 7; i++)
                {
                    float theta = t * 1.1f + i * 2 * PI / 7;
                    Vector3 seat = center + new Vector3(Cos(theta) * .19f, Sin(theta) * .13f, -.23f) * span;
                    Stamp(CultivationInk.Stream, seat, .26f * span, .095f * span, 32f * Cos(theta),
                        new Color(.48f, .84f, 1, power * .8f));
                }
                Sparks(center, span * .66f, power, t, new Color(.5f, .9f, 1));
                break;
            case StatusSpatialForm.BladeProjection:
                id = "formation:blade";
                float side = cue.Actor.flip ? -1f : 1f;
                center.x += side * .32f * span;
                float angle = side * (-13f + 4f * Sin(t * 2));
                Stamp(FormationInk.Blade, center, .34f * span, span, angle, new Color(1, 1, 1, power));
                Vector3 ray = Quaternion.AngleAxis(angle, Vector3.down) * Vector3.forward;
                Stamp(CultivationInk.Star, center + ray * ((Repeat(t * .88f, 1) * .62f - .16f) * span),
                    .41f, .41f, angle, new Color(.83f, 1, 1, power));
                Sparks(center, span * .68f, power, t, new Color(.5f, .83f, 1));
                break;
            default:
                id = phases[cue.Phase];
                for (int i = 0; i < 5; i++)
                {
                    float theta = t * 1.6f + i * 2 * PI / 5;
                    Vector3 point = foot + new Vector3(Cos(theta) * .52f, Sin(theta) * .41f, .42f + .19f * Sin(theta)) * span;
                    Color color = CultivationInk.ElementColor(i);
                    bool active = cue.Phase == i;
                    float diameter = span * (active ? .31f : .15f);
                    color.a = power * (active ? 1 : .68f);
                    Stamp(FormationInk.Orb, point, diameter, diameter, 0, color);
                    Stamp(CultivationInk.Element(i), point - Vector3.up * .02f, diameter * .57f, diameter * .57f, 0,
                        new Color(1, 1, 1, color.a));
                    if (active) Sparks(point, diameter, power, t, color);
                }
                break;
        }
        PixelFxExport.Pixels(cue.ActorId, 0, cue.StatusId, id, id, drawing);
        PixelFxMeshView.Append(drawing, null, Meshes, foot, cue.GroundActor, id, depthOwner: cue.ActorId);
        return true;
    }

    private void Sparks(Vector3 center, float span, float opacity, float t, Color color)
    {
        for (int i = 0; i < 10; i++)
        {
            float life = Repeat(t * .76f + i * .618f, 1);
            float angle = i * 2.4f + life * 1.32f;
            Vector3 point = center + new Vector3(.44f * Cos(angle), .17f * Sin(angle), life - .51f) * span;
            color.a = Sin(PI * life) * opacity;
            float length = span * (.06f + .10f * life);
            Stamp(CultivationInk.Stream, point, length, .075f, 90 + 33 * Sin(angle), color);
        }
    }

    private void Contact(Vector3 center, Vector2 direction, float size, float strength)
    {
        Vector3 point = center + (Vector3)direction * (size * .33f);
        Color flash = new(1, .91f, .58f, strength);
        Stamp(CultivationInk.Star, point, 2 * strength, 2 * strength, 0, flash);
        for (int i = -4; i <= 4; i++)
        {
            float angle = i * 34f + 10;
            Vector3 ray = Quaternion.AngleAxis(angle, Vector3.down) * Vector3.right;
            Stamp(CultivationInk.Stream, point + ray * (1.4f - strength), .7f * strength, .12f, angle, flash);
        }
    }

    private void Stamp(PixelImage image, Vector3 point, float width, float height, float angle, Color tint)
    {
        Quaternion turn = Quaternion.AngleAxis(angle, Vector3.down);
        Color32 c = tint;
        drawing.Add(new PixelDraw(image, PixelFxMeshView.Shared(point), PixelFxMeshView.Shared(turn * Vector3.right * width),
            PixelFxMeshView.Shared(turn * Vector3.forward * height), PixelPlacement.Oriented,
            new Rgba32(c.r, c.g, c.b, c.a), relativeHeight: true));
    }
}
