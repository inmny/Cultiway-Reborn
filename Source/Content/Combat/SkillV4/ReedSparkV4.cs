using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>芦火的火籽沿实际路线找墙，只有触及原先选定的植被才交付点火。</summary>
internal static class ReedSparkV4
{
    internal static SpellRecipe Recipe { get; } = new(new SparkShape())
    {
        Origin = AtHand,
        Trajectory = Fly,
        Duration = .36f,
        DurationByStep = Travel,
        Contact = new ContactRule(SpellEventKind.Obstacle, SpellEventKind.Obstacle),
        ContactEvents =
        [
            new(SpellEventKind.Released, StartDrawing, SpellRepeat.OncePerPart),
            new(SpellEventKind.Expired, SpellOperations.Bind(PlantContactV4.Contact, SpellOperations.TouchObject), SpellRepeat.OncePerPart,
                emits: SpellEventKind.ObjectContact),
        ],
        Effects = [new(SpellEventKind.ObjectContact, SpellOperations.Bind(Ignite, SpellOperations.Structure(SpellEventKind.StatusApplied, 1)), SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .47f;

    private static float Travel(CastStep step) =>
        .18f + .036f * Mathf.Min(ReedSparkCast.Range, Vector2.Distance(step.Origin, step.Aim) + .26f);

    private static Vector3 Fly(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / Travel(step));
        Vector3 point = Vector3.Lerp(step.Origin, step.Aim, progress);
        point.z += .48f * progress * (1f - progress);
        return point;
    }

    private static void StartDrawing(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        CastStep step = part.Step;
        TrajectoryRule trajectory = part.Recipe.Trajectory;
        world.Visuals.UseArt(step.Index,
            root => new SparkArt(new ReedSparkDrawing(root), progress => trajectory(step, progress * part.Duration)));
    }

    private static void Ignite(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        PlantContactV4.Target plant = PlantContactV4.For(world, context.Part.Step.Index);
        if (plant?.StillHere != true || ReedSparkCast.IgnitablePlant(plant.Tile, world.Order.WorldScope) != plant.Plant)
            return;
        ActionLibrary.addBurningEffectOnTarget(world.Caster.isAlive() ? world.Caster : null, plant.Plant);
        if (plant.Plant.hasStatus(ReedSparkCast.Burning))
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, context.Result.Point, plant.Id, 1f,
                context.Result.Direction));
    }

    private sealed class SparkShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            PlantContactV4.Pick(world, step, static plant => plant.asset is { is_vegetation: true, city_building: false } &&
                plant.isBurnable());

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
            PlantContactV4.Target target = PlantContactV4.For(world, part.Step.Index);
            if (target == null) return;
            Vector3 start = ReedSparkCast.HandAt(world.Caster, target.Center);
            Vector2 forward = target.Center - (Vector2)start;
            part.MoveOrigin(start, forward.sqrMagnitude > 1e-6f ? forward.normalized : part.Step.Forward, target.Center);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (ReedSparkCast.FirstWall(World.world, part.Frame.Position, next.Position, out float at) is { } wall)
            {
                Vector3 point = Vector3.Lerp(part.Frame.Position, next.Position, at);
                if (point.z <= 1.35f)
                    contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, wall.tile_id)));
            }
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (.13f * WorldSpellEffects.GroundScale(frame.Size)), frame.Forward, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.ContinueArt<SparkArt>(frame.Seed) is not { } art) return;
            float progress = frame.Progress;
            Vector3 direction = art.Path(Mathf.Min(1f, progress + .045f)) - art.Path(Mathf.Max(0f, progress - .045f));
            art.Picture.SetSize(frame.Size);
            art.Picture.Fly(frame.Position, direction, art.Path(Mathf.Max(0f, progress - .11f)), progress, frame.Forward);
        }
    }

    private sealed class SparkArt(ReedSparkDrawing picture, Func<float, Vector3> path) : IDisposable
    {
        internal ReedSparkDrawing Picture { get; } = picture;
        internal Func<float, Vector3> Path { get; } = path;
        public void Dispose() => Picture.Dispose();
    }
}
