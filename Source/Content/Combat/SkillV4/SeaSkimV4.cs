using System;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SeaSkimCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SeaSkimV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.WaterReached |
        SpellEventKind.Arrived | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<SpellInstance, MovingSkimmer> parts = new();

    internal static SpellRecipe Recipe { get; } = new(new SkimShape())
    {
        Origin = SpellOrigins.AtSource,
        Duration = .01f,
        AfterTravel = SeaSkimCast.Range / Speed,
        Contact = new ContactRule(Stops, Stops),
        Effects =
        [
            WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Water),
            new(SpellEventKind.Damage, SplashBank, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
        ],
    };

    private static void SplashBank(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.AtGround(context);
            return;
        }
        if (!parts.TryGetValue(context.Part, out MovingSkimmer skimmer) ||
            !skimmer.Path.TryHitBank(context.Result.Point, out Vector2 bank) ||
            !((WorldSpellCast)context.World).Allows(bank)) return;
        skimmer.SplashFrom = context.Result.Point;
        context.Emit(new SpellEvent(SpellEventKind.Ground, bank, context.Result.Target, context.Result.Amount,
            (bank - skimmer.SplashFrom).normalized));
    }

    private sealed class MovingSkimmer
    {
        internal SeaSkimPath Path;
        internal Dictionary<long, AbilityCapsule> Before = new(), After = new();
        internal Vector2 Rebound, SplashFrom;
        internal Vector3 Contact;
        internal float Distance;
        internal bool Broke;

        internal void Advance(WorldSpellCast cast, float goal, float from, float to, float first, float last,
            List<SpellContact> contacts)
        {
            AbilityCapsule start = Path.Body(Distance), end = Path.Body(goal);
            SeaSkimPath.Stop stop = Path.FirstStop(start, end, cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id);
            long actor = FirstSwimmer(Path, start, end, Before, After, from, to, stop.At, out float at,
                out Vector3 point);
            if (actor != 0 && cast.Allows(point))
            {
                Distance = Mathf.Lerp(Distance, goal, at);
                Finish(point, -Path.Forward, true);
                contacts.Add(new SpellContact(Mathf.Lerp(first, last, at),
                    new SpellEvent(SpellEventKind.Actor, point, actor, direction: Path.Forward)));
                return;
            }
            if (stop.At <= 1f)
            {
                Distance = Mathf.Lerp(Distance, goal, stop.At);
                Finish(stop.Point, stop.Away, true);
                Vector2 water = default;
                bool bank = stop.Phase == "割沫破岸" && Path.TryBankWater(stop, out water);
                Vector3 impact = bank ? (Vector3)water : stop.Point;
                contacts.Add(new SpellContact(Mathf.Lerp(first, last, stop.At),
                    new SpellEvent(bank ? SpellEventKind.WaterReached : SpellEventKind.Obstacle, impact,
                        amount: Distance, direction: -Rebound)));
                return;
            }
            Distance = goal;
        }

        internal void Finish(Vector3 point, Vector2 away, bool broke)
        {
            Contact = point;
            Rebound = away;
            Broke = broke;
        }
    }

    private sealed class SkimShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWaterRoute, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Skimmer = new MovingSkimmer
            {
                Path = new SeaSkimPath(null, null, part.Step.Origin, part.Step.Aim, part.Recipe.Size.x, cast.Local)
            };
        }

        public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
            scene.Channel(start, aim, false);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin((Vector2)cast.Foot, part.Step.Forward);
            Art(cast.Visuals, part.Step.Index).Skimmer = parts.GetValue(part, static _ => new());
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            MovingSkimmer skimmer = parts.GetValue(part, static _ => new());
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            if (skimmer.Path == null)
            {
                bool native = part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource &&
                    part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still;
                Vector2 aim = native ? part.Step.Aim : next.Position + (Vector3)next.Forward * SeaSkimCast.Range;
                skimmer.Path = new SeaSkimPath(World.world, cast.Order.WorldScope, next.Position, aim, next.Size.x);
                if (next.Position.z > .06f || !skimmer.Path.IsWater(next.Position))
                {
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                    return SpellEventKind.None;
                }
                Capture(skimmer.Path, enemies, skimmer.Before);
            }
            SeaSkimPath path = skimmer.Path;
            float elapsed = next.LandedAge;
            float previous = Mathf.Max(0f, part.Frame.LandedAge);
            float end = Mathf.Min(path.Reach, elapsed * path.Speed);
            Capture(path, enemies, skimmer.After);
            float limit = Mathf.InverseLerp(previous, elapsed, end / path.Speed);
            float start = 0f;
            if (skimmer.Distance < SeaSkimPath.FullyFormedAt && end > SeaSkimPath.FullyFormedAt)
            {
                start = Mathf.InverseLerp(previous, elapsed, SeaSkimPath.FullyFormedAt / path.Speed);
                skimmer.Advance(cast, SeaSkimPath.FullyFormedAt, 0f, start, 0f, start, contacts);
            }
            if (contacts.Count == 0) skimmer.Advance(cast, end, start, limit, start, limit, contacts);
            if (contacts.Count == 0 && skimmer.Distance >= path.Reach)
            {
                Vector2 finish = path.Front(path.Reach);
                skimmer.Finish(finish, -path.Forward, false);
                contacts.Add(new SpellContact(limit, new SpellEvent(SpellEventKind.Arrived, finish,
                    amount: path.Reach, direction: path.Forward)));
            }
            (skimmer.Before, skimmer.After) = (skimmer.After, skimmer.Before);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + (Vector3)(frame.Forward * (Mathf.Max(0f, frame.LandedAge) * Speed)),
                Vector3.Scale(new Vector3(SeaSkimPath.HalfWidth, SeaSkimPath.Length * .5f, SeaSkimPath.HalfHeight),
                    frame.Size), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(world.Cast, frame, -1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                (result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.Ground)) == 0) return;
            SkimArt art = Art(world, frame.Seed);
            if (art.Skimmer?.Path == null) return;
            if (result.Kind == SpellEventKind.Ground)
            {
                art.Splash(result.Point, frame.Size.z);
                return;
            }
            if (result.Kind == SpellEventKind.Interrupted) return;
            SpellFrame ended = frame;
            world.KeepArt(frame.Seed, Fade, age => art.Draw(world.Cast, ended, age));
        }

        private static SkimArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new SkimArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class SkimArt(Transform root, int seed) : IInkPieces
    {
        /// <summary>从本场实际行程取当前位置和转向，画笔不接触水路和受击者。</summary>
        public void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink)
        {
            if(Skimmer?.Path is not { } path || !Skimmer.Path.IsWater(path.Front(Skimmer.Distance)))return;
            var at=path.Front(Skimmer.Distance);
            var pose=new InkPose(at,path.Forward,path.Side,frame.Age,Mathf.Clamp01(Skimmer.Distance/Mathf.Max(.01f,path.Reach)),
                frame.DetailScale,frame.Seed,new(Skimmer.Distance,path.Reach),actionAge:frame.LandedAge,
                working:1,section:path.Origin-at,contents:Skimmer.Broke?1:0);
            brush.Paint(pattern,pose,ink,3);
        }

        internal MovingSkimmer Skimmer;
        private float height;
        private SeaSkimDrawing drawing;

        private SeaSkimDrawing Use(SeaSkimPath path, float size)
        {
            if (drawing == null || Mathf.Abs(size - height) > .025f)
            {
                drawing?.Dispose();
                height = size;
                drawing = new SeaSkimDrawing(root, path, seed, new SpellAppearance(height, 0f));
            }
            drawing.SetPath(path);
            return drawing;
        }

        internal void Splash(Vector3 bank, float size)
        {
            if (size > 1f) Use(Skimmer.Path, size).ConfirmBankSplash(Skimmer.SplashFrom, bank,
                Skimmer.Distance / Skimmer.Path.Speed);
        }

        internal void Draw(WorldSpellCast cast, in SpellFrame frame, float age)
        {
            SeaSkimPath path = Skimmer?.Path ?? new SeaSkimPath(World.world, cast.Order.WorldScope, frame.Position,
                frame.Position + (Vector3)frame.Forward * SeaSkimCast.Range, frame.ContactSize.x);
            if (cast.Local != null && Skimmer != null) Skimmer.Distance = Mathf.Max(0f, frame.LandedAge) * Skimmer.Path.Speed;
            float distance = Skimmer?.Distance ?? 0f;
            float lift = Skimmer?.Path == null ? frame.Position.z : 0f;
            Use(path, frame.Size.z).Draw(distance, distance / path.Speed + Mathf.Max(0f, age), age,
                Skimmer?.Contact ?? default, Skimmer?.Rebound ?? default, Skimmer?.Broke == true, lift);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
