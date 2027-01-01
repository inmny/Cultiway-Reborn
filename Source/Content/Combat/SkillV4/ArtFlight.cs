using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using Kind = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>可独立出阵的波锋。画稿只接收当前位置和横截面，不自行推演飞行。</summary>
internal sealed class ArtFlight(SpellSkin skin, float radius, bool wake, Vector2 footprint, float train) :
    SpellShape, IInkBody, IShadowFootprint, IWorldSpellDirectionalFollow, ISpellPenetratingProjectile
{
    /// <inheritdoc />
    public Vector2 Footprint => footprint;

    /// <summary>每一拍交给执行器独立发出、止于挡面或抵达。可选首触即停。</summary>
    internal static SpellRecipe Launch(SpellGesture gesture, InkPattern ink, Pigment color, float radius,
        float windup, float flight, int count, float interval, TrajectoryRule route, float width,
        bool stop, bool wake, params EffectRule[] effects) =>
        Launch(gesture, new SpellSkin(color, ink, null), radius, windup, flight, count, interval, route, width,
            stop, wake, default, 0, effects);

    /// <summary>可选的材质碎散只跟随已确认的实触，不在预计终点补画命中。</summary>
    internal static SpellRecipe Launch(SpellGesture gesture, SpellSkin skin, float radius,
        float windup, float flight, int count, float interval, TrajectoryRule route, float width,
        bool stop, bool wake, Vector2 footprint, float train, params EffectRule[] effects)
    {
        const Kind limit = Kind.Obstacle | Kind.Blocked | Kind.Arrived;
        return new SpellRecipe(new ArtFlight(skin, radius, wake, footprint, train))
        {
            Gesture = gesture, Origin = SpellOrigins.AboveSource(.73f),
            Trajectory = route, Windup = windup, Count = count, Interval = interval,
            Duration = flight, Growth = new Vector3(width, 1, 1), GrowthSeconds = flight,
            Contact = new ContactRule(limit | Kind.Actor, stop ? limit | Kind.Actor : limit, force: 3f),
            Effects = effects
        };
    }

    /// <summary>先探身再加速，分流时由每组内序号决定左右，终点仍取实际瞄点。</summary>
    internal static TrajectoryRule Bend(float duration, float side, float height, bool branches = false) =>
        (in CastStep step, float age) =>
        {
            float t = Mathf.Clamp01(age / duration);
            float u = t * (.54f + .46f * t);
            float lane = branches ? (step.Member % 3) switch { 0 => 0, 1 => 1, _ => -1 } :
                (step.Index & 1) == 0 ? 1 : -1;
            float arc = Mathf.Sin(Mathf.PI * u);
            Vector3 normal = new(-step.Forward.y, step.Forward.x);
            return Vector3.Lerp(step.Origin, step.Aim, u) +
                arc * (normal * (side * lane) + Vector3.forward * height);
        };

    /// <summary>收取确实造成的伤损，每一支按自己的实收量增长并限量回生。</summary>
    internal static void Feed(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        if (!(effect.Result.Amount > 0)) return;
        effect.Part.Accumulate(.035f * effect.Result.Amount);
        if (cast.PresentAuthor is not { } owner || !owner.isAlive()) return;
        var account = cast.PulseFor(effect.Part);
        float amount = Mathf.Min(2 - account.Delivered, effect.Result.Amount * .16f);
        if (amount <= 0) return;
        float healed = SpellOperations.Heal(owner, amount, cast.LocalCaster, cast.Now);
        if (healed <= 0) return;
        account.Delivered += healed;
        effect.Emit(new SpellEvent(Kind.Healed, cast.Foot, cast.LocalCaster?.Id ?? owner.id, healed));
    }

    /// <summary>施加实际控制。每份对同一人只落一次。</summary>
    internal static EffectRule Bind(Func<StatusEffectAsset> status) => new(Kind.Actor, effect =>
    {
        var cast = (WorldSpellCast)effect.World;
        var apply = status();
        SpellOperations.Affect(effect, apply.id, .94f,
            actor => CombatStatusEffects.ApplyStatusResult(actor, apply, .94f, cast.PresentAuthor));
    }, SpellRepeat.OncePerTarget, emits: Kind.StatusApplied);

    /// <summary>负数朝出手处牵引，正数沿触点方向击退。</summary>
    internal static EffectRule Move(float amount) => new(Kind.Actor, effect =>
    {
        var cast = (WorldSpellCast)effect.World;
        Vector2 delta = effect.Part.Step.Origin - effect.Result.Point;
        bool pull = amount < 0;
        float distance = Mathf.Abs(amount) * effect.Part.Frame.DetailScale;
        SpellOperations.Slide(effect, new SpellOperations.Recipient(cast, effect.Result.Target),
            pull ? delta.normalized : effect.Result.DirectionOr(effect.Part.Frame.Forward),
            pull ? Mathf.Min(distance, delta.magnitude) : distance, .4f, .12f, .7f, pull:pull);
    }, SpellRepeat.OncePerTarget, emits:amount < 0 ? Kind.Pulled : Kind.Arrived);

    /// <inheritdoc />
    public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
        Vector3.Scale(new Vector3(radius, .29f, .53f), frame.Size), frame.Forward, false);

    /// <inheritdoc />
    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);
    /// <inheritdoc />
    public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

    /// <summary>蓄势和行进共用笔法。横轴沿实际速度，纵轴取碰撞宽。</summary>
    internal void Paint(in SpellFrame frame, ISpellBrush brush, bool preparing,
        InkPattern draw = null, Pigment? tint = null, float tail = 0, ArtRoot school=null)
    {
        if (brush is not WorldSpellBrush world) return;
        var half = Measure(frame).Half;
        float width = half.x;
        float length = Mathf.Max(tail, train);
        if (!preparing && wake) world.Wake(frame, tint ?? skin.Color, width);
        var pose = new InkPose(InkPose.Project(frame.Position), frame.Forward, frame.Side * width,
            frame.Age, preparing ? Brushwork.Wind(frame.Progress,frame.Tension):frame.Progress, width, frame.Seed, new Vector2(frame.Velocity.magnitude, 0), behind:frame.Behind, ground:frame.Position.y,
            actionAge:preparing ? -1 : frame.Age, working:preparing ? Mathf.SmoothStep(0, 1, frame.Progress * 2) : 1,
            tension:frame.Tension,night:world.Cast is { } scene && ImmortalArts.IsNight(scene.Now),
            section:new(half.y, half.z * WorldSpellBrush.HeightProjection),
            path:length > 0 && !preparing ? world.RecordPath(frame, width * length) : null,token:school?.Prop!=null?world.Cast.Prop(school):default);
        world.Figure(draw ?? skin.Texture, pose, tint ?? skin.Color, 3 + width * Mathf.Max(3, length + 1));
    }

    /// <inheritdoc />
    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (skin.Strike == null || brush is not WorldSpellBrush world || world.PenetrationContact ||
            result.Kind is not (Kind.Actor or Kind.Blocked or Kind.Obstacle)) return;
        float width = Measure(frame).Half.x;
        var pose = new InkPose(InkPose.Project(result.Point), frame.Forward, frame.Side * width,
            0, 0, width, frame.Seed, ground:result.Point.y);
        world.After(skin.Strike, pose, skin.Color, .48f, 3 + width * 2, world.FeedbackAge);
    }
}
