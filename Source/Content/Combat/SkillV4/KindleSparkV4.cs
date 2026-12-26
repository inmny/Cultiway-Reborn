using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>引火沿真实路径拖出火星，地火仍由正式地块入口点着。</summary>
internal static class KindleSparkV4
{
    internal static SpellRecipe Recipe { get; } = Build();

    private static SpellRecipe Build()
    {
        SpellRecipe ground = TileWorkV4.Build(0f, TileOperationV4.Ignite,
            new SparkShape(), Origin, Fly, .20f + .024f * KindleSparkCast.Range);
        ground.DurationByStep = Travel;
        return ground;
    }

    private static Vector3 Origin(in CastAim aim, Vector3 slot)
    {
        Vector2 forward = ((Vector2)(slot - aim.Source)).normalized;
        return aim.Source + (Vector3)(forward * .26f) + Vector3.forward * .52f;
    }

    private static float Travel(CastStep step) =>
        .20f + .024f * Mathf.Min(KindleSparkCast.Range, Vector2.Distance(step.Origin, step.Aim) + .26f);

    private static Vector3 Centre(Vector3 aim) => new(Mathf.Floor(aim.x) + .5f, Mathf.Floor(aim.y) + .5f, 0f);

    private static Vector3 Fly(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / Travel(step));
        float travel = progress * (.62f + .38f * progress);
        Vector3 point = Vector3.LerpUnclamped(step.Origin, Centre(step.Aim), travel);
        point.z = step.Origin.z * (1f - progress) + 2.5f * progress * (1f - progress);
        return point;
    }

    private sealed class SparkShape : SpellShape, IWorldSpellLaunch, IInkBody
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)Origin) return;
            Vector3 foot = SpatialActorPose.Foot(world.Caster);
            Vector2 forward = ((Vector2)(Centre(part.Step.Aim) - foot)).normalized;
            if (forward == Vector2.zero) forward = part.Step.Forward;
            Vector3 start = foot + (Vector3)(forward * .26f);
            start.z += Mathf.Clamp(SpatialActorPose.Height(world.Caster) * .56f, .25f, .85f);
            part.MoveOrigin(start, forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.07f, .07f, .07f), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (frame.MovingPreparation && brush is WorldSpellBrush world)
                world.Paint(InkPatterns.Gather, new(InkPose.Project(frame.Position), frame.Forward, frame.Side,
                    frame.Age, frame.Progress, frame.DetailScale * .4f, world.Seed + frame.Seed), Pigment.Flame);
        }

        /// <summary>用速度的投影限定尾长，短行程不把尾巴拖到起点后方。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            Vector2 head = InkPose.Project(frame.Position);
            Vector2 tail = Vector2.ClampMagnitude(InkPose.Project(frame.Velocity) * Mathf.Min(.054f, frame.Age),
                .72f * Mathf.Sqrt(frame.DetailScale));
            world.Paint(InkPatterns.Plume, new(head, -tail, frame.Side * (.12f * frame.DetailScale),
                frame.Age, 0, frame.DetailScale, world.Seed + frame.Seed), Pigment.Flame);
        }

        /// <summary>落到地格不等于点着。只有点燃回执可以在实际格心留下余烬。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ignited || brush is not WorldSpellBrush world) return;
            var at = InkPose.Project(result.Point);
            float scale = Mathf.Sqrt(frame.DetailScale);
            var pose = new InkPose(at, Vector2.up * scale, Vector2.right * (.32f * scale),
                0, 0, scale, world.Seed + frame.Seed);
            world.After(InkPatterns.Plume, pose, Pigment.Flame, KindleSparkCast.IgnitionDuration);
            world.After(InkPatterns.Sparks, pose, Pigment.Flame, KindleSparkCast.IgnitionDuration);
        }
    }
}
