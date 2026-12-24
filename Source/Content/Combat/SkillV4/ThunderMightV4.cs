using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ThunderMightCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ThunderMightV4
{
    private const float TouchRadius = .48f;
    private static readonly ConditionalWeakTable<SpellInstance, GatheredStep> stances = new();

    internal static SpellRecipe Recipe { get; } = new(new MightShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = GatherTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, context => WorldSpellEffects.TouchClosestFriend(context, TransferRange, CanStart),
                SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, Apply, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.StatusApplied | SpellEventKind.Ground | SpellEventKind.Arrived) { Meaning = new("Aid","might",Duration) },
        ],
    };

    private static void Apply(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        if (!SpellOperations.Affect(context, "might", Duration, actor => CanStart(actor) ?
                GiveMight(cast.PresentAuthor, actor, DamageBonus * cast.EffectScale) : default)) return;
        if (hit.Target != (cast.LocalCaster?.Id ?? cast.Caster.id) || !stances.TryGetValue(context.Part, out var stance) ||
            !stance.Grounded || !Grounded(cast)) return;
        Vector2 movement = (Vector2)hit.Point - stance.Start;
        if (movement.sqrMagnitude >= AdvanceDistance * AdvanceDistance)
            context.Emit(new SpellEvent(SpellEventKind.Arrived, hit.Point, hit.Target, movement.magnitude, movement.normalized));
        else if (stance.Farthest <= BraceDistance)
            context.Emit(new SpellEvent(SpellEventKind.Ground, hit.Point, hit.Target,
                direction: cast.FacingRight ? Vector2.right : Vector2.left));
    }

    private static bool Grounded(WorldSpellCast cast) => cast.Local == null ? HasFooting(cast.Caster) :
        cast.Foot.z <= .01f && cast.DryFoot(cast.Foot, false);

    private sealed class GatheredStep(Vector2 initial)
    {
        internal Vector2 Start { get; } = initial;
        internal bool Grounded = true;
        internal float Farthest;
    }

    private sealed class MightShape : SpellShape, ISceneLaunch
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)SpellOrigins.AtSource) return;
            Vector3 foot = cast.Foot;
            GatheredStep hold = stances.GetValue(part, _ => new GatheredStep(foot));
            hold.Grounded &= Grounded(cast);
            hold.Farthest = Mathf.Max(hold.Farthest, Vector2.Distance(hold.Start, foot));
            part.MoveOrigin(foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float reach = TouchRadius * WorldSpellEffects.GroundScale(frame.Size);
            return new SpellVolume(frame.Position, new Vector3(reach, reach, TouchRadius * frame.Size.z),
                frame.Forward, true);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress * GatherTime);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, GatherTime);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Expired or SpellEventKind.StatusApplied)) return;
            bool applied = result.Kind == SpellEventKind.StatusApplied;
            var local = applied ? world.Cast.Local?.Find(result.Target) : null;
            Actor receiver = applied && local == null ? world.Cast.ContactPerson(result.Target) : null;
            ActorData identity = receiver?.data;
            bool flip = local?.FacingRight ?? receiver?.flip ?? world.Cast.FacingRight;
            Vector3 point = result.Point;
            SpellFrame ended = frame;
            MightArt art = Art(world, frame.Seed);
            float duration = !applied ? EmptyTime :
                frame.Size.z > 1f ? ThunderMightDrawing.CrownReleaseTime : ReleaseTime;
            world.KeepArt(frame.Seed, duration, age =>
            {
                Actor model = identity != null && receiver.data == identity && receiver.isAlive() ? receiver : null;
                art.Draw(ended, model, local is { Alive: true } ? local.Foot : point, flip, GatherTime + age, age, applied);
            });
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is not WorldSpellBrush world) return;
            Actor caster = world.Cast.Local == null ? world.Cast.Caster : null;
            Actor model = (world.Cast.Foot - frame.Position).sqrMagnitude < .04f ? caster : null;
            Art(world, frame.Seed).Draw(frame, model, frame.Position, world.Cast.FacingRight, time, -1f, false);
        }

        private static MightArt Art(WorldSpellBrush world, int index) => world.UseArt(index, root => new MightArt(root));
    }

    private sealed class MightArt(Transform root) : IDisposable
    {
        private float size;
        private ThunderMightDrawing drawing;

        internal void Draw(in SpellFrame frame, Actor model, Vector3 point, bool flip, float time, float age, bool applied)
        {
            if (drawing == null || Mathf.Abs(size - frame.Size.z) > .025f)
            {
                drawing?.Dispose();
                size = frame.Size.z;
                drawing = new ThunderMightDrawing(root, new SpellAppearance(size, 0f));
            }
            Vector3 foot = model == null ? point : SpatialActorPose.Foot(model);
            Vector2 offset = model == null ? Vector2.zero : model.move_jump_offset + model.shake_offset;
            float height = model == null ? 1f : SpatialActorPose.Height(model);
            drawing.Draw(foot, offset, model?.flip ?? flip, height, point, flip, time, age, applied);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
