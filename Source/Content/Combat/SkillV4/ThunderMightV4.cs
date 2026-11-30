using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV4;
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
                emits: SpellEventKind.StatusApplied | SpellEventKind.Ground | SpellEventKind.Arrived),
        ],
    };

    private static void Apply(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (!WorldSpellEffects.FriendlyWithin(cast, actor, TransferRange) || !CanStart(actor) ||
            !GiveMight(cast.Caster, actor, DamageBonus * cast.EffectScale)) return;
        float duration = CombatStatusEffects.GetStatusRemaining(actor, StatusEffects.BattleBlessing);
        if (duration <= 0f) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, actor.id, duration, hit.Direction));
        if (actor != cast.Caster || !stances.TryGetValue(context.Part, out GatheredStep stance) ||
            !stance.Grounded || !HasFooting(actor)) return;
        Vector2 movement = (Vector2)hit.Point - stance.Start;
        if (movement.sqrMagnitude >= AdvanceDistance * AdvanceDistance)
            context.Emit(new SpellEvent(SpellEventKind.Arrived, hit.Point, actor.id, movement.magnitude, movement.normalized));
        else if (stance.Farthest <= BraceDistance)
            context.Emit(new SpellEvent(SpellEventKind.Ground, hit.Point, actor.id,
                direction: actor.flip ? Vector2.right : Vector2.left));
    }

    private sealed class GatheredStep(Vector2 initial)
    {
        internal Vector2 Start { get; } = initial;
        internal bool Grounded = true;
        internal float Farthest;
    }

    private sealed class MightShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)SpellOrigins.AtSource) return;
            Vector3 foot = SpatialActorPose.Foot(cast.Caster);
            GatheredStep hold = stances.GetValue(part, _ => new GatheredStep(foot));
            hold.Grounded &= HasFooting(cast.Caster);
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
            Actor receiver = result.Kind == SpellEventKind.StatusApplied ? World.world.units.get(result.Target) : null;
            ActorData identity = receiver?.data;
            bool flip = receiver?.flip ?? world.Cast.Caster.flip;
            Vector3 point = result.Point;
            SpellFrame ended = frame;
            MightArt art = Art(world, frame.Seed);
            float duration = identity == null ? EmptyTime :
                frame.Size.z > 1f ? ThunderMightDrawing.CrownReleaseTime : ReleaseTime;
            world.KeepArt(frame.Seed, duration, age =>
            {
                Actor model = identity != null && receiver.data == identity && receiver.isAlive() ? receiver : null;
                art.Draw(ended, model, point, flip, GatherTime + age, age, identity != null);
            });
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is not WorldSpellBrush world) return;
            Actor caster = world.Cast.Caster;
            Actor model = (SpatialActorPose.Foot(caster) - frame.Position).sqrMagnitude < .04f ? caster : null;
            Art(world, frame.Seed).Draw(frame, model, frame.Position, caster.flip, time, -1f, false);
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
