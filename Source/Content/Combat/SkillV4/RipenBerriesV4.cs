using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>催实的卷叶抵达果枝才交付命中，真正结出的果子沿用原来的珠光。</summary>
internal static class RipenBerriesV4
{
    private const float Gather = .035f;
    private const float Flight = RipenBerriesDrawing.ContactTime - Gather;
    private static readonly ConditionalWeakTable<SpellInstance, Branch> branches = new();

    internal static SpellRecipe Recipe { get; } = new(new BerriesShape())
    {
        Windup = Gather,
        Origin = AtHand,
        Trajectory = Fly,
        Duration = Flight,
        ContactEvents = [new(SpellEventKind.Expired, Contact, SpellRepeat.OncePerPart, emits: SpellEventKind.ObjectContact)],
        Effects = [new(SpellEventKind.ObjectContact, SetFruit, SpellRepeat.OncePerPart, emits: SpellEventKind.Grown)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .62f;

    private static Vector3 Fly(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / Flight);
        return Vector3.Lerp(step.Origin, step.Aim, progress * (.66f + .34f * progress)) +
               Vector3.forward * (Mathf.Sin(Mathf.PI * progress) * .28f);
    }

    private static void Contact(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.TouchObject(context);
            return;
        }
        var world = (WorldSpellCast)context.World;
        PlantContactV4.Target target = PlantContactV4.For(world, context.Part.Step.Index);
        if (target?.StillHere != true || !world.Allows(target.Center) ||
            !branches.TryGetValue(context.Part, out Branch branch) ||
            Vector3.Distance(context.Result.Point, branch.Touch) > .20f || !world.Allows(context.Result.Point)) return;
        context.Emit(new SpellEvent(SpellEventKind.ObjectContact, context.Result.Point, target.Id,
            direction: context.Part.Frame.Forward));
    }

    private static void SetFruit(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellOperations.ChangeObject(context, SpellEventKind.Grown, 1, () =>
        {
            var target = PlantContactV4.For(cast, context.Part.Step.Index);
            return target?.StillHere == true && target.Id == context.Result.Target && branches.TryGetValue(context.Part, out var branch) &&
                RipenBerriesCast.TryRipen(target.Plant, branch.StartDelay) ? 1 : 0;
        });
    }

    private sealed class Branch(float startDelay, float side)
    {
        internal float StartDelay { get; } = startDelay;
        internal float Side { get; } = side;
        internal Vector3 Touch;
    }

    private sealed class BerriesShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            PlantContactV4.Pick(world, step, static plant => plant.asset?.id == "fruit_bush" &&
                plant.component_fruit_growth != null && plant.isFullyGrown());

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            PlantContactV4.Target target = PlantContactV4.For(world, part.Step.Index);
            if (target?.StillHere != true) return;
            Vector2 source = world.Caster.current_position, foot = target.Center;
            float dist = source.x - foot.x;
            Branch branch = branches.GetValue(part, _ => new Branch(RipenBerriesCast.ReadDelay(target.Plant),
                Mathf.Abs(dist) > .05f ? Mathf.Sign(dist) : world.FacingRight ? -1f : 1f));
            Vector3 scale = target.Plant.getCurrentScale();
            branch.Touch = new Vector3(foot.x + branch.Side * scale.x * 2.8f, foot.y, scale.y * 2.5f);
            Vector3 origin = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand
                ? new Vector3(source.x - branch.Side * .23f, source.y, .62f) : part.Step.Origin;
            Vector2 heading = ((Vector2)(branch.Touch - origin)).normalized;
            part.MoveOrigin(origin, heading == Vector2.zero ? part.Step.Forward : heading, branch.Touch);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (.14f * WorldSpellEffects.GroundScale(frame.Size)), frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).DrawAt(Project(frame.Position), frame.Progress * Gather, -1f, false, null, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).DrawAt(Project(frame.Position), Gather + Flight * frame.Progress, -1f, false, null, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind is not (SpellEventKind.Expired or SpellEventKind.Grown) || brush is not WorldSpellBrush world)
                return;
            bool grew = result.Kind == SpellEventKind.Grown;
            RipenBerriesDrawing art = Art(world, frame);
            PlantContactV4.Target plant = PlantContactV4.For(world.Cast, frame.Seed);
            Vector2 point = Project(result.Point);
            Vector2 retreat = new(-frame.Forward.x, -frame.Forward.y);
            world.KeepArt(frame.Seed, grew ? RipenBerriesDrawing.SettleTime : RipenBerriesDrawing.FoldTime, age =>
            {
                Building fruit = grew && plant?.StillHere == true && plant.Plant.hasResourcesToCollect() ? plant.Plant : null;
                art.DrawAt(grew ? point : point + retreat * (.75f * age),
                    RipenBerriesDrawing.ContactTime + age, RipenBerriesDrawing.ContactTime,
                    grew, fruit, false);
            });
        }

        private static Vector2 Project(Vector3 point) => (Vector2)point + Vector2.up * point.z;

        private static RipenBerriesDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            PlantContactV4.Target plant = PlantContactV4.For(world.Cast, frame.Seed);
            float distance = plant == null ? -frame.Forward.x : world.Cast.Foot.x - plant.Center.x;
            float side = Mathf.Abs(distance) > .05f ? Mathf.Sign(distance) : (world.Cast.Caster?.flip ?? false) ? -1f : 1f;
            var art = world.UseArt(frame.Seed, root => new RipenBerriesDrawing(root, Vector2.zero, Vector2.zero, side));
            art.SetSize(frame.Size);
            return art;
        }
    }
}
