using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WashCircleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class WashCircleV4
{
    private static readonly ConditionalWeakTable<SpellInstance, WashPass> passes = new();

    internal static SpellRecipe Recipe { get; } = new(new WashShape())
    {
        Relation = Core.Skills.Usage.SkillUseTargetRelation.Friendly,
        Duration = .01f,
        AfterTravel = .89f + .52f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground, SpellEventKind.None),
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(Wash, SpellOperations.Clear("poison")), SpellRepeat.OncePerTarget, emits: SpellEventKind.StatusCleared),
        ],
    };

    private static void Wash(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point)) return;
        context.EmitStatus(CombatStatusEffects.RemoveStatusResult(actor, StatusEffects.Poison));
    }

    private static float Spread(float scale) => Mathf.Lerp(SpreadTime, .89f, scale - 1f);
    private static float Face(float scale) => Mathf.Lerp(FaceTime, .14f, scale - 1f);
    private static float Drain(float scale) => Mathf.Lerp(DrainTime, .52f, scale - 1f);
    private static float FlowAngle(Vector2 forward, int seed) =>
        Mathf.Atan2(forward.y, forward.x) + .6f * PixelMotion.Noise(seed, 0);

    private sealed class WashShape : SpellShape, IWorldSpellPlacement, ISceneContacts
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            cast.Allows(step.Aim) && CanSpreadAt(cast.Caster, step.Aim, cast.Order);

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f || next.Position.z > .01f ||
                (cast.Local == null ? !CanSpreadAt(cast.Caster, next.Position, cast.Order) : !cast.Allows(next.Position))) return SpellEventKind.None;
            float scale = WorldSpellEffects.GroundScale(next.Size);
            float previous = part.Frame.Age - part.Duration;
            if (previous >= Spread(scale) + Face(scale)) return SpellEventKind.None;
            int seed = unchecked((int)cast.Id - part.Step.Index);
            WashPass pass = passes.GetValue(part, static _ => new());
            pass.Sweep(cast, next.Position, next.Forward, seed, scale, previous, next.LandedAge, contacts);
            return SpellEventKind.None;
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            if (frame.LandedAge >= Spread(scale) + Drain(scale)) return;
            if (frame.LandedAge >= 0f && (frame.Position.z > .01f ||
                world.Cast.Local == null && !CanSpreadAt(world.Cast.Caster, frame.Position, world.Cast.Order))) return;
            Art(world, frame.Seed).Draw(world.Cast, frame, scale);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && result.Kind == SpellEventKind.StatusCleared)
                Art(world, frame.Seed).Splits.Add((result.Point, result.Direction, Mathf.Max(0f, frame.LandedAge)));
        }

        private static WashArt Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new WashArt(root, seed));
        }
    }

    private sealed class WashPass
    {
        private readonly HashSet<long> touched = new();
        private readonly List<Vector2Int> blocks = new();

        internal void Sweep(WorldSpellCast cast, Vector2 centre, Vector2 forward, int seed, float scale,
            float previous, float elapsed, List<SpellContact> contacts)
        {
            float reach = Radius * scale;
            float spread = Spread(scale);
            float angle = FlowAngle(forward, seed);
            if (cast.Local == null)
            {
                var kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
                ReadClosedGround(World.world, centre, reach, cast.Order, blocks);
                CombatTargeting.ForEachActor(cast.Caster, centre, reach, CombatTargeting.TargetDisposition.Any, actor =>
                {
                    if (!SkillTargetRelationResolver.IsFriendly(cast.Caster, actor, kingdom)) return;
                    var foot = SpatialActorPose.Foot(actor);
                    if (FootReachesWater(actor, foot)) Visit(actor.id, foot);
                });
            }
            else
            {
                foreach (var body in cast.LocalTargets(centre, reach, friendly: true))
                    if (body.Foot.z <= .12f && body.Person?.asset.is_boat != true) Visit(body.Id, body.Foot);
            }

            bool Reaches(Vector2 foot) => cast.Local != null ? GroundCoverageV4.Clear(cast, centre, foot) :
                CanFlow(centre, foot, blocks, cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id);

            void Visit(long id, Vector3 foot)
            {
                if (touched.Contains(id)) return;
                Vector2 offset = (Vector2)foot - centre;
                float at = Arrival(offset.magnitude / reach, Mathf.Atan2(offset.y, offset.x) - angle, spread);
                if (offset.sqrMagnitude > reach * reach || at > elapsed || at + Face(scale) <= previous ||
                    !cast.Allows(foot) || !Reaches(foot)) return;
                touched.Add(id);
                Vector2 flow = offset.sqrMagnitude > .000001f ? offset.normalized : forward;
                contacts.Add(new SpellContact(Mathf.InverseLerp(previous, elapsed, at),
                    new SpellEvent(SpellEventKind.Actor, foot, id, direction: flow)));
            }
            float front = Arrival(.9f, Mathf.Atan2(forward.y, forward.x) - angle, spread);
            Vector2 lip = centre + forward * (reach * .9f);
            if (front > previous && front <= elapsed && cast.Allows(lip) && Reaches(lip))
                contacts.Add(new SpellContact(Mathf.InverseLerp(previous, elapsed, front),
                    new SpellEvent(SpellEventKind.Ground, lip, direction: forward)));
        }
    }

    private sealed class WashArt(Transform root, int seed) : IDisposable
    {
        private readonly List<Vector2Int> blocks = new();
        private WashCircleDrawing drawing;
        private WashCircleGrandDrawing grand;
        private float lastScale, lastHeight;
        private WorldSpellCast cast;
        private Vector2 centre;
        internal List<(Vector2 Foot, Vector2 Direction, float Time)> Splits { get; } = new();

        internal void Draw(WorldSpellCast world, in SpellFrame frame, float scale)
        {
            cast = world;
            float reach = Radius * scale;
            float angle = FlowAngle(frame.Forward, seed);
            float height = frame.Size.z;
            bool landed = frame.LandedAge >= 0f;
            Vector2 point = (Vector2)frame.Position + Vector2.up * frame.Position.z;
            blocks.Clear();
            if (landed && cast.Local == null) ReadClosedGround(World.world, point, reach, cast.Order, blocks);
            else if (landed)
            {
                for (int y = Mathf.FloorToInt(point.y - reach); y <= Mathf.FloorToInt(point.y + reach); y++)
                for (int x = Mathf.FloorToInt(point.x - reach); x <= Mathf.FloorToInt(point.x + reach); x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (cast.Local.Wall(cell)) blocks.Add(cell);
                }
            }
            if (drawing == null || Mathf.Abs(lastScale - scale) > .025f)
            {
                drawing?.Dispose();
                drawing = new WashCircleDrawing(root, point, angle, reach, Spread(scale), Drain(scale));
            }
            float time = landed ? frame.LandedAge : Spread(scale) * Mathf.Lerp(.12f, .35f, frame.Progress);
            drawing.Place(point);
            drawing.Draw(time, Splits, blocks);
            if (landed && height > 1f)
            {
                if (grand == null || centre != point || Mathf.Abs(lastScale - scale) > .025f ||
                    Mathf.Abs(lastHeight - height) > .025f)
                {
                    grand?.Dispose();
                    centre = point;
                    grand = new WashCircleGrandDrawing(root, point, angle, reach, Spread(scale), Drain(scale),
                        new SpellAppearance(height, 0f), CanFlowTo);
                }
                grand.Draw(time, Splits);
            }
            lastScale = scale;
            lastHeight = height;
        }

        private bool CanFlowTo(Vector2 point) =>
            cast.Local != null ? GroundCoverageV4.Clear(cast, centre, point) :
                CanFlow(centre, point, blocks, cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id);

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
