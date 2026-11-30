using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.InwardCrystalCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class InwardCrystalV4
{
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;
    internal static SpellRecipe Recipe { get; } = new(new CrystalShape())
    {
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = GrandCrushAt - GrandReleaseAt + .035f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(Damage, new ElementComposition(entropy: 1f))],
    };

    private static ActiveAbilityTarget Remap(WorldSpellCast cast)
    {
        ConstructionWorldScope original = cast.Order.WorldScope;
        var scope = original == null ? null :
            new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile));
        return new ActiveAbilityTarget(null, cast.Order.Position, worldScope: scope);
    }

    private sealed class CrystalShape : SpellShape, IWorldSpellPlacement, IWorldSpellContacts, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CanForm(World.world, step.Aim, Remap(cast));

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part) =>
            Art(cast.Visuals, part.Step.Index).Axis = part.Step.Forward;

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, Outer + .42f);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            CrystalArt art = Art(cast.Visuals, part.Step.Index);
            if (next.Position.z > .035f || !CanForm(World.world, next.Position, art.Order))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Advance(next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind != SpellEventKind.Expired) return;
            CrystalArt art = Art(world, frame.Seed);
            world.KeepArt(frame.Seed, art.Fade, art.FadeOut);
        }

        private static CrystalArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new CrystalArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class CrystalArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal readonly ActiveAbilityTarget Order = Remap(cast);
        internal Vector2 Axis;
        private readonly Shard[] shards = CreateShards();
        private Dictionary<long, Vector3> previous = new(), current = new();
        private readonly HashSet<long> touched = new();
        private readonly Dictionary<long, (Shard Piece, float At, Vector3 Point, Vector2 Offset)> meetings = new();
        private InwardCrystalDrawing drawing;
        private Vector2 centre;
        private float progressTime = -1f;
        private float visualScale = 1f;
        private float Release => visualScale > 1f ? GrandReleaseAt : ReleaseAt;
        private float Crush => visualScale > 1f ? GrandCrushAt : CrushAt;
        internal float Fade => visualScale > 1f ? GrandFadeFor : FadeFor;

        private void SetShards(in SpellFrame frame, Vector2 point)
        {
            if (drawing == null)
            {
                visualScale = frame.Size.z / frame.ContactSize.z;
                float width = WorldSpellEffects.GroundScale(frame.ContactSize);
                foreach (Shard shard in shards)
                    for (int corner = 0; corner < shard.Outline.Length; corner++)
                        shard.Outline[corner].y *= width;
                drawing = new InwardCrystalDrawing(root, point, shards, seed, new SpellAppearance(visualScale, .31f));
            }
            centre = point;
            drawing.Place(point);
            Vector2 axis = Axis;
            foreach (Shard shard in shards)
            {
                shard.Outward = axis;
                shard.Position = point + axis * Outer;
                axis = shard.Side;
            }
        }

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (progressTime < 0f) SetShards(frame, frame.Position);
            float age = Mathf.Min(frame.LandedAge, Crush - Release);
            float lastAge = Mathf.Max(0f, progressTime);
            float reach = Mathf.Lerp(Outer, Inner, age / (Crush - Release));
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            MapBox map = World.world;
            current.Clear();
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, Outer + 2f, enemies))
                if (!touched.Contains(actor.id)) current.TryAdd(actor.id, SpatialActorPose.Foot(actor));

            meetings.Clear();
            foreach (Shard shard in shards)
            {
                if (shard.BrokenAt >= 0f) continue;
                Vector2 end = centre + shard.Outward * reach;
                var from = shard.At(shard.Position);
                var to = shard.At(end);
                float stop = FirstBlock(from, to, map, Order, kingdom, cast.Caster.id, out Vector3 wall,
                    out Vector2 away, out string block);
                float until = Mathf.Min(1f, stop);
                Bounds bounds = AbilityContactIndex.Swept(from, to);
                foreach (var pair in current)
                {
                    Vector3 old = previous.TryGetValue(pair.Key, out Vector3 before) ? before : pair.Value;
                    AbilityCapsule first = PointAt(old), last = PointAt(pair.Value);
                    if (!bounds.Intersects(AbilityContactIndex.Swept(first, last)) ||
                        !AbilityPairSweep.FindWithin(from, to, first, last, 0f, until, stop,
                            out float fraction, out Vector3 point, out _) ||
                        meetings.TryGetValue(pair.Key, out var earlier) && earlier.At <= fraction ||
                        !CanForm(map, point, Order)) continue;
                    meetings[pair.Key] = (shard, fraction, point, (Vector2)point - Vector2.Lerp(shard.Position, end, fraction));
                }
                shard.Position = Vector2.Lerp(shard.Position, end, until);
                if (block == null) continue;
                shard.BreakPoint = wall;
                shard.BrokenAt = Release + Mathf.Lerp(lastAge, age, until);
                shard.AwayFromBlock = away == Vector2.zero ? shard.Outward : away;
                contacts.Add(new SpellContact(until, new SpellEvent(SpellEventKind.Obstacle, wall, direction: -shard.Outward)));
            }
            foreach (var meeting in meetings)
            {
                var hit = meeting.Value;
                touched.Add(meeting.Key);
                drawing.AddCrack(hit.Piece, hit.Point, hit.Offset, Release + Mathf.Lerp(lastAge, age, hit.At));
                contacts.Add(new SpellContact(hit.At, new SpellEvent(SpellEventKind.Actor, hit.Point, meeting.Key,
                    direction: -hit.Piece.Outward)));
            }
            (previous, current) = (current, previous);
            progressTime = age;
            if (age < Crush - Release) return;
            foreach (Shard shard in shards)
                if (shard.BrokenAt < 0f)
                {
                    shard.BreakPoint = centre;
                    shard.BrokenAt = Crush;
                }
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, centre, direction: Axis)));
        }

        internal void Draw(in SpellFrame frame, float load)
        {
            if (progressTime < 0f)
                SetShards(frame, (Vector2)frame.Position + Vector2.up * frame.Position.z);
            drawing.Draw(progressTime < 0f ? Release * load : Release + progressTime);
        }

        internal void FadeOut(float age) => drawing?.Draw(Crush + age);
        public void Dispose() => drawing?.Dispose();
    }
}
