using System;
using System.Collections;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TailwindCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class TailwindV4
{
    private const float TouchRadius = .48f;

    internal static SpellRecipe Recipe { get; } = new(new WindShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = GatherTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, context => WorldSpellEffects.TouchClosestFriend(context, TransferReach, CanHasten),
                SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, Hasten, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.StatusApplied | SpellEventKind.Arrived) { Meaning = new("Aid","haste",HasteTime) },
        ],
    };

    private static bool CanHasten(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.HasteBlessing);

    private static void Hasten(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        var target = new SpellOperations.Recipient(cast, touch.Target);
        if (!SpellOperations.Affect(context, "haste", HasteTime, actor => CanHasten(actor) ?
            GiveHaste(cast.PresentAuthor, actor, MoveBonus * cast.EffectScale) : default)) return;
        Vector2 origin = target.Foot, last = origin;
        double expires = cast.Now + FollowupWindow;
        context.AwaitResult(confirm =>
        {
            bool done = false;
            cast.Batch.Enroll(Step, () => done || cast.Ended);
            return true;

            void Step()
            {
                if (cast.Ended) return;
                if (!target.Alive || cast.Now > expires || !(target.Person == null ? target.Body.Has("haste", cast.Now) :
                    CombatStatusEffects.HasStatus(target.Person, StatusEffects.HasteBlessing)))
                {
                    done = true;
                    confirm(default);
                    return;
                }
                Vector3 foot = target.Foot;
                Vector2 step = (Vector2)foot - last;
                if (target.Body != null ? foot.z > .01f : target.Person.under_forces || target.Person.isInAir()) origin = foot;
                else if (step.sqrMagnitude > .000001f && Vector2.Distance(foot, origin) >= FollowupStep && cast.Allows(foot))
                {
                    done = true;
                    confirm(new SpellEvent(SpellEventKind.Arrived, foot, target.Id, Vector2.Distance(foot, origin), step.normalized));
                }
                last = foot;
            }
        });
    }

    private sealed class WindShape : SpellShape, ISceneLaunch
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * TouchRadius, frame.Forward, true);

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
            Vector3 point = result.Point;
            SpellFrame stopped = frame;
            WindArt art = Art(world, frame.Seed);
            if (identity != null) art.Start(receiver, point);
            float duration = !applied ? EmptyTime : frame.Size.z > 1f ? TailwindDrawing.GrandWakeTime : ReleaseTime;
            world.KeepArt(frame.Seed, duration, age =>
            {
                Actor body = identity != null && receiver.data == identity && receiver.isAlive() ? receiver : null;
                art.Draw(stopped, body, local is { Alive: true } ? local.Foot : point, GatherTime + age, age, applied);
            });
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is not WorldSpellBrush world) return;
            Actor caster = world.Cast.Local == null ? world.Cast.Caster : null;
            Actor body = (world.Cast.Foot - frame.Position).sqrMagnitude < .04f ? caster : null;
            Art(world, frame.Seed).Draw(frame, body, frame.Position, time, 0f, false);
        }

        private static WindArt Art(WorldSpellBrush world, int index) => world.UseArt(index, root => new WindArt(root));
    }

    private sealed class WindArt(Transform root) : IDisposable
    {
        private TailwindDrawing drawing;
        private float size, bodyHeight, stepAt = -1f, stepDistance;
        private bool right;
        private Vector2 previous, stepDirection;

        internal void Start(Actor actor, Vector2 foot)
        {
            previous = foot;
            right = actor.flip;
        }

        internal void Draw(in SpellFrame frame, Actor model, Vector3 point, float time, float age, bool applied)
        {
            float height = model == null ? 1f : SpatialActorPose.Height(model);
            if (drawing == null || Mathf.Abs(size - frame.Size.z) > .025f || Mathf.Abs(height - bodyHeight) > .025f)
            {
                drawing?.Dispose();
                size = frame.Size.z;
                bodyHeight = height;
                right = model?.flip ?? right;
                drawing = new TailwindDrawing(root, new SpellAppearance(size, 0f), height, right);
            }
            Vector3 foot = model == null ? point : SpatialActorPose.Foot(model);
            if (model != null && applied) ReadStep(model, time, ref previous, ref stepDirection, ref stepAt, ref stepDistance);
            drawing.DrawWind(foot, time, age, applied, stepDirection, time - stepAt, stepDistance);
            if (applied && drawing.HasGrandWake)
                drawing.DrawGrandWake(point, frame.Forward, age);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
