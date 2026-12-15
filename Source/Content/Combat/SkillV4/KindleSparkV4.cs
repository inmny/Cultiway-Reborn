using System;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>引火的飞星与地面火苗复用原画法，地火仍由正式地块入口点着。</summary>
internal static class KindleSparkV4
{
    internal static SpellRecipe Recipe { get; } = Build();

    private static SpellRecipe Build()
    {
        SpellRecipe ground = TileWorkV4.Build(0f, TileOperationV4.Ignite,
            new SparkShape(), Origin, Fly, .20f + .024f * KindleSparkCast.Range);
        ground.DurationByStep = Travel;
        ground.ContactEvents = [.. ground.ContactEvents, new(SpellEventKind.Released, StartDrawing, SpellRepeat.OncePerPart)];
        return ground;
    }

    private static void StartDrawing(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        CastStep step = part.Step;
        int seed = unchecked((int)world.Id - step.Index);
        world.Visuals.UseArt(step.Index, root => new SparkArt(root, seed, part.Duration, part.PlannedAt));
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

    private sealed class SparkShape : SpellShape, IWorldSpellLaunch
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

        /// <summary>候发点直接画在阵位上，点燃地块仍只在真实落地回执后显示。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (!frame.MovingPreparation) return;
            Vector2 size = new Vector2(.14f, .18f) * frame.Size.x * frame.Progress;
            brush.Disc(frame.Position, size, "#74291d");
            brush.Disc(frame.Position, size * .74f, "#ff8b35");
            brush.Disc(frame.Position, size * .43f, "#fff3b0");
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.ContinueArt<SparkArt>(frame.Seed) is not { } art) return;
            art.Size(frame.Size);
            art.Draw(frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Ignited || brush is not WorldSpellBrush world ||
                world.FindArt<SparkArt>(frame.Seed) is not { } art) return;
            Vector3 point = result.Point;
            Vector2 direction = result.DirectionOr(frame.Forward);
            art.Size(frame.Size);
            world.KeepArt(frame.Seed, KindleSparkCast.IgnitionDuration, age => art.Ignite(point, direction, age));
        }
    }

    private sealed class SparkArt(Transform root, int seed, float duration, Func<float, Vector3> trajectory) : IDisposable
    {
        private readonly PixelWorldCanvas air = new(root, "引火 · 火星", RenderSortingLayerNames.EffectsTop_5, 1,
            KindleSparkCast.AirSize, KindleSparkCast.AirSize, KindleSparkCast.Density);
        private PixelWorldCanvas ground;
        private Vector3 size = Vector3.one;

        internal void Size(Vector3 value)
        {
            size = value;
            air.SetWorldScale(value.x, value.y);
        }

        internal void Draw(float age)
        {
            KindleSparkCast.PaintFlight(air, seed, age / duration, progress => trajectory(progress * duration));
        }

        internal void Ignite(Vector3 point, Vector2 direction, float age)
        {
            ground ??= new PixelWorldCanvas(root, "引火 · 贴地亮斑", RenderSortingLayerNames.Objects_4, -95,
                KindleSparkCast.GroundSize, KindleSparkCast.GroundSize, KindleSparkCast.Density);
            ground.SetWorldScale(size.x, size.y);
            ground.Place(point, false);
            air.Place(point, false);
            KindleSparkCast.PaintIgnition(ground, air, seed, direction, age);
        }

        public void Dispose()
        {
            ground?.Dispose();
            air.Dispose();
        }
    }
}
