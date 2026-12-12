using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>催穗保留原叶风和穗线，从麦株的实际触点决定要不要推进一阶。</summary>
internal static class GrainBreathV4
{
    private const float Flight = GrainBreathCast.ContactAt - GrainBreathCast.ReleaseAt;

    internal static SpellRecipe Recipe { get; } = new(new WindShape())
    {
        Windup = GrainBreathCast.ReleaseAt,
        Origin = AtHand,
        Trajectory = Fly,
        Duration = Flight,
        ContactEvents =
        [
            new(SpellEventKind.Expired, SpellOperations.Bind(PlantContactV4.Contact, SpellOperations.TouchObject), SpellRepeat.OncePerPart, emits: SpellEventKind.ObjectContact),
        ],
        Effects = [new(SpellEventKind.ObjectContact, SpellOperations.Bind(Grow, SpellOperations.Structure(SpellEventKind.Grown, 1)), SpellRepeat.OncePerPart, emits: SpellEventKind.Grown)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .48f;

    private static Vector3 Fly(in CastStep step, float age)
    {
        float travel = Mathf.Clamp01(age / Flight);
        Vector3 lean = new(Mathf.Floor(step.Aim.x) + .5f, Mathf.Floor(step.Aim.y) + .5f, GrainBreathDrawing.ContactHeight);
        return Vector3.Lerp(step.Origin, lean, travel) + Vector3.forward * (.16f * Mathf.Sin(Mathf.PI * travel));
    }

    private static void Grow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        PlantContactV4.Target crop = PlantContactV4.For(world, context.Part.Step.Index);
        if (crop?.StillHere != true || !GrainBreathCast.CanGrow(crop.Tile, crop.Plant, world.Order.WorldScope)) return;
        if (GrainBreathCast.AdvanceOneStep(crop.Plant) != 1) return;
        context.Emit(new SpellEvent(SpellEventKind.Grown, context.Result.Point, crop.Id, 1f, context.Result.Direction));
    }

    private sealed class WindShape : SpellShape, IWorldSpellLaunch, IWorldSpellPlacement
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            PlantContactV4.Pick(world, step, static plant => plant.asset?.id == "wheat" && plant.component_wheat != null);

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
            Vector2 delta = (Vector2)part.Step.Aim - world.Caster.current_position;
            Vector2 forward = delta.sqrMagnitude > 1e-6f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(SpatialActorPose.Hand(world.Caster, forward, .18f), forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * .16f * WorldSpellEffects.GroundScale(frame.Size), frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Wind(Project(frame.Position), 0f, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Wind(Project(frame.Position), frame.Progress, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind is not (SpellEventKind.Expired or SpellEventKind.Grown) || brush is not WorldSpellBrush world)
                return;
            GrainBreathDrawing art = Art(world, frame);
            bool grew = result.Kind == SpellEventKind.Grown;
            Vector2 point = result.Point;
            if (grew && PlantContactV4.For(world.Cast, frame.Seed) is { } crop)
                point = crop.Center;
            float time = grew ? GrainBreathCast.SettleFor : GrainBreathCast.EmptyFor;
            world.KeepArt(frame.Seed, time, age => art.Settle(point, age / time, grew));
        }

        private static Vector2 Project(Vector3 point) => (Vector2)point + Vector2.up * point.z;

        private static GrainBreathDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            Vector2 heading = frame.Forward;
            var art = world.UseArt(frame.Seed, root => new GrainBreathDrawing(root, heading));
            art.Face(heading, frame.Size);
            return art;
        }
    }
}
