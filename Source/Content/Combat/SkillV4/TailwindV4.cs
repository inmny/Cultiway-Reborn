using System;
using System.Collections;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV4;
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
                emits: SpellEventKind.StatusApplied | SpellEventKind.Arrived),
        ],
    };

    private static bool CanHasten(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.HasteBlessing);

    private static void Hasten(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        MapBox map = World.world;
        Actor receiver = map.units.get(touch.Target);
        if (!WorldSpellEffects.FriendlyWithin(cast, receiver, TransferReach) || !CanHasten(receiver)) return;
        Entity status = GiveHaste(cast.Caster, receiver, MoveBonus * cast.EffectScale);
        if (status.IsNull) return;
        Vector3 foot = SpatialActorPose.Foot(receiver);
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, foot, receiver.id,
            status.GetComponent<AliveTimeLimit>().value, touch.Direction));
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WaitForStep(map, cast, receiver, foot, confirm));
            return true;
        });
    }

    private static IEnumerator WaitForStep(MapBox map, WorldSpellCast cast, Actor receiver, Vector2 origin,
        Action<SpellEvent> confirm)
    {
        ActorData identity = receiver.data;
        Vector2 last = origin;
        double expires = map.getCurWorldTime() + FollowupWindow;
        while (map == World.world && !cast.Ended && receiver.data == identity && receiver.isAlive() &&
            map.getCurWorldTime() <= expires && CombatStatusEffects.HasStatus(receiver, StatusEffects.HasteBlessing))
        {
            Vector3 foot = SpatialActorPose.Foot(receiver);
            Vector2 step = (Vector2)foot - last;
            if (receiver.under_forces || receiver.isInAir()) origin = foot;
            else if (step.sqrMagnitude > .000001f && Vector2.Distance(foot, origin) >= FollowupStep && cast.Allows(foot))
            {
                confirm(new SpellEvent(SpellEventKind.Arrived, foot, receiver.id, Vector2.Distance(foot, origin),
                    step.normalized));
                yield break;
            }
            last = foot;
            yield return null;
        }
        confirm(default);
    }

    private sealed class WindShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(cast.Caster), part.Step.Forward);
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
            Actor receiver = result.Kind == SpellEventKind.StatusApplied ? World.world.units.get(result.Target) : null;
            ActorData identity = receiver?.data;
            Vector3 point = result.Point;
            SpellFrame stopped = frame;
            WindArt art = Art(world, frame.Seed);
            if (identity != null) art.Start(receiver, point);
            float duration = identity == null ? EmptyTime : frame.Size.z > 1f ? TailwindDrawing.GrandWakeTime : ReleaseTime;
            world.KeepArt(frame.Seed, duration, age =>
            {
                Actor body = identity != null && receiver.data == identity && receiver.isAlive() ? receiver : null;
                art.Draw(stopped, body, point, GatherTime + age, age, identity != null);
            });
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float time)
        {
            if (brush is not WorldSpellBrush world) return;
            Actor caster = world.Cast.Caster;
            Actor body = (SpatialActorPose.Foot(caster) - frame.Position).sqrMagnitude < .04f ? caster : null;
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
