using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RollingStoneCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RollingStoneV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Ground;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new StoneShape())
    {
        SurfaceBound = true,
        Origin = FromFoot,
        Trajectory = Roll,
        Windup = ReleaseAt,
        Duration = ReachAt - ReleaseAt,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static Vector3 FromFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static Vector3 Roll(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (Speed * age));

    private static AbilityCapsule Stone(Vector3 position, float radius)
    {
        Vector3 centre = position + Vector3.forward * radius;
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    private sealed class StoneShape : SpellShape, IInkBody, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromFoot)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            var motion = cast.Motion<StoneMotion>(part.Step.Index) ??
                cast.StartMotion(part.Step.Index, new StoneMotion(cast));
            SpellFrame previous = part.Frame;
            Vector3 from = previous.Position, to = next.Position;
            float length = Vector3.Distance(from, to), start = motion.Distance, finish = start + length;
            float peak = Radius * next.Size.x;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CombatTargeting.CaptureBodies((from + to) * .5f, length * .5f + peak + 2f, enemies,
                noExclusions, motion.Bodies);
            var first = Stone(from, Mathf.Min(start, Radius * previous.Size.x));
            var last = Stone(to, Mathf.Min(finish, peak));
            if (start < peak && peak < finish)
            {
                float at = (peak - start) / length;
                AbilityCapsule formed = Stone(Vector3.Lerp(from, to, at), peak);
                motion.Sweep(first, formed, next.Forward, 0f, at, contacts);
                if (contacts.Count == 0) motion.Sweep(formed, last, next.Forward, at, 1f, contacts);
            }
            else motion.Sweep(first, last, next.Forward, 0f, 1f, contacts);
            motion.Distance = contacts.Count == 0 ? finish : start + length * contacts[0].Fraction;
            motion.Before.Clear();
            foreach (var body in motion.Bodies) motion.Before[body.Id] = body.Boundary;
            if (contacts.Count == 0 && next.Progress >= 1f && to.z <= .025f && motion.CanRoll(to))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, (Vector2)to,
                    direction: next.Forward)));
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius * frame.Size.x;
            return new SpellVolume(frame.Position + Vector3.forward * radius, Vector3.one * radius, frame.Forward, true);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float distance = world.Cast.Motion<StoneMotion>(frame.Seed)?.Distance ?? Speed * frame.Age;
            world.RollingRock(frame, distance, Measure(frame).Half.x, InkPatterns.Tumble);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            // 碰墙时碎石向来路折回，自然落地只在脚边崩散。
            Vector2 direction = result.Kind switch
            {
                SpellEventKind.Obstacle => Vector2.Reflect(frame.Forward, result.Direction),
                SpellEventKind.Actor => frame.Forward,
                _ => frame.Forward * .32f
            };
            float distance = world.Cast.Motion<StoneMotion>(frame.Seed)?.Distance ?? Speed * frame.Age;
            float radius = Mathf.Min(Measure(frame).Half.x, distance);
            var pose = new InkPose(result.Point, direction, Vector2.up * (result.Point.z * WorldSpellBrush.HeightProjection),
                0, 0, Mathf.Max(.24f, radius / Radius), world.Seed + frame.Seed);
            world.After(InkPatterns.Rubble, pose, Pigment.Rock, DebrisTime, radius + 2f);
        }
    }

    /// <summary>实际滚动距离和扫掠记录归阵位所有，画面关闭也照常推进。</summary>
    private sealed class StoneMotion(WorldSpellCast owner)
    {
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
        internal float Distance;

        internal bool CanRoll(Vector2 point) => owner.Local != null ? !owner.Local.Wall(Vector2Int.FloorToInt(point)) : owner.Allows(point) &&
            IsRollingGround(World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

        internal void Sweep(in AbilityCapsule first, in AbilityCapsule last, Vector2 direction,
            float start, float end, List<SpellContact> contacts)
        {
            bool blocked = FirstBlock(World.world, owner.Order.WorldScope, owner.WorldAbility, direction, first, last,
                out float blockAt, out Vector3 wall, out Vector2 normal);
            long target = 0;
            Vector3 point = default;
            float nearest = float.PositiveInfinity;
            foreach (var body in Bodies)
            {
                AbilityCapsule current = body.Boundary;
                if (!Before.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
                var before = prior.At(current, start);
                var after = prior.At(current, end);
                if (!AbilityPairSweep.Find(first, last, before, after, out float at, out Vector3 hit, out _) ||
                    blocked && at >= blockAt - .00001f || at > nearest || at == nearest && body.Id >= target ||
                    !owner.Allows(hit) || !owner.Allows(Vector3.Lerp(before.A, after.A, at))) continue;
                (nearest, point, target) = (at, hit, body.Id);
            }
            if (target != 0)
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, nearest),
                    new SpellEvent(SpellEventKind.Actor, point, target, direction: direction)));
            else if (blocked)
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, blockAt),
                    new SpellEvent(SpellEventKind.Obstacle, wall, direction: normal)));
        }
    }
}
