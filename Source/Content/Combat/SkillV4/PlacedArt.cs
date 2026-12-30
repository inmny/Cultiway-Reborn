using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using Kind = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>独立落区。每一手可增加一道边界，或改变热区半径。实体召唤交还世界管理。</summary>
internal sealed class PlacedArt(InkPattern ink, Pigment color, float radius, int steps, float interval,
    float finalWidth, int sides, Func<ActorAsset> creature = null) : SpellShape, IInkBody
{
    /// <summary>逐拍落下的阵眼占同一个阵位，外围可再换阵或编入后招。</summary>
    internal static SpellRecipe Course(SpellGesture gesture, InkPattern ink, Pigment color, float radius,
        float windup, float interval, int steps, float finalWidth, int sides, params EffectRule[] effects)
    {
        var shape = new PlacedArt(ink, color, radius, steps, interval, finalWidth, sides);
        return new SpellRecipe(shape)
        {
            Gesture = gesture, Origin = SpellOrigins.AtSlot, Windup = windup, Duration = interval * (steps - .21f),
            PulseInterval = interval, ContactEvents = [new(Kind.Released | Kind.Pulse, shape.Place, emits:Kind.Actor)],
            Effects = effects
        };
    }

    /// <summary>同一人只维持一只临时友军。</summary>
    internal static SpellRecipe Summon(InkPattern ink, Pigment color, Func<ActorAsset> species)
    {
        var shape = new PlacedArt(ink, color, 1.22f, 1, .47f, 1, 0, species);
        return new SpellRecipe(shape)
        {
            SingleActivation = true, Gesture = SpellGesture.Summon, Origin = SpellOrigins.AtSlot,
            Windup = .79f, Duration = .47f, Effects = [new(Kind.Released, shape.Place, SpellRepeat.OncePerCast, emits:Kind.Arrived)]
        };
    }

    /// <summary>现场复查落脚点与遮挡，不能隔山落笔。有外部出口时由投送器检查通路。</summary>
    internal bool Accessible(WorldSpellCast cast, SpellInstance part, bool release)
    {
        Vector2 centre = part.Step.Origin;
        if (creature != null && !SummonAndPortalV4.Vacant(cast, centre)) return false;
        if (part.Recipe.Source != null || part.IsFollowUp) return true;
        if (!GroundCoverageV4.Clear(cast, cast.Foot, centre, direct:true)) return false;
        Vector3 lift = Vector3.forward * .48f;
        if (!release || !cast.FindScreen(cast.Foot + lift, (Vector3)centre + lift, .06f, out var block)) return true;
        block.Confirm(part.ContactForce);
        return false;
    }

    /// <summary>一手封一向，已落子才封路。无边界的热区随火候逐拍收拢。</summary>
    internal static bool Inside(float x, float y, float width, float fraction, int sides, int placed)
    {
        if (sides == 0) return x * x + y * y <= width * width * fraction * fraction;
        if (x * x + y * y > width * width) return false;
        for (int i = 0; i < placed; i++)
        {
            float a = Mathf.PI * 2 * (i + .5f) / sides;
            if (x * Mathf.Cos(a) + y * Mathf.Sin(a) > width * fraction) return false;
        }
        return true;
    }

    /// <summary>每拍重新读取在场单位。离开落区、走出合围或退到墙后均可避开下一手。</summary>
    private void Place(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        var pulse = cast.PulseFor(part);
        if (pulse.Count >= steps) return;
        int placed = ++pulse.Count;
        Vector2 centre = part.Frame.Position;
        if (creature != null)
        {
            SummonAndPortalV4.Call(effect, creature(), centre, 4 + 1.75f * part.Frame.DetailScale);
            return;
        }
        float width = part.Volume.Half.x;
        float fraction = sides > 0 ? finalWidth : Mathf.Lerp(1, finalWidth, (placed - 1f) / Mathf.Max(1, steps - 1));
        foreach (var enemy in cast.Opponents(centre, width, part.Step.TargetId))
        {
            Vector2 delta = (Vector2)enemy.Foot - centre;
            if (!Inside(delta.x, delta.y, width, fraction, sides, placed) ||
                !cast.Allows(enemy.Foot, part.Step.FollowPermission) ||
                !GroundCoverageV4.Clear(cast, centre, enemy.Foot, direct:true)) continue;
            effect.Emit(new SpellEvent(Kind.Actor, enemy.Foot, enemy.Id, direction:delta.normalized,
                subject:SpellSubject.Actor, recipientFoot:enemy.Foot));
        }
    }

    /// <inheritdoc />
    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(radius, radius, .38f) * frame.DetailScale, frame.Forward, true);

    /// <inheritdoc />
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);
    /// <inheritdoc />
    public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

    /// <summary>已落子数取自落区，下一枚可提前悬起。</summary>
    private void Paint(in SpellFrame frame, ISpellBrush brush, bool preparing)
    {
        if (brush is not WorldSpellBrush world) return;
        var pulse = world.Cast?.ReadPulse(frame.Seed);
        int count = preparing ? 0 : pulse?.Count ?? 0;
        float active = preparing ? frame.Progress : Mathf.Clamp01(frame.Age / interval - count + 1);
        float width = radius * frame.DetailScale;
        float strength = preparing ? frame.Progress : Mathf.Clamp01((interval * steps - frame.Age) * 5);
        var pose = new InkPose(InkPose.Project(frame.Position), frame.Forward, frame.Side * width,
            frame.Age, active, width, frame.Seed, new Vector2(count, finalWidth),
            actionAge:preparing ? -1 : frame.Age, working:strength);
        world.Paint(ink, pose, color, width * 2.6f + 2);
    }
}
