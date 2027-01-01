using System;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FoamTideCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FoamTideV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Arrived |
        SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<SpellInstance, Wave> waves = new();

    internal static SpellRecipe Recipe { get; } = new(new TideShape())
    {
        Origin = SpellOrigins.AtSource,
        Duration = .01f,
        AfterTravel = Gather + FoamTideCast.Range / LandSpeed,
        Contact = new ContactRule(Stops | SpellEventKind.Ground, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Water)],
    };

    private sealed class Wave
    {
        internal FoamTidePath Path;
        internal Dictionary<long, Vector3> Before = new(), After = new();
        internal float Distance, BankAt = -1f, BankDistance, StoppedAt = -1f, Time;
        internal Vector2 Stop, Rebound;

        internal void Move(WorldSpellCast cast, float from, float to, float before, bool shore,
            List<SpellContact> contacts)
        {
            if (from >= to) return;
            float speed = shore ? LandSpeed : WaterSpeed;
            float reach = shore ? Mathf.Min(Path.Reach, BankDistance + FoamTidePath.ShoreReach) : Path.Reach;
            float end = Mathf.Min(reach, Distance + (to - from) * speed);
            float exit = from + (end - Distance) / speed;
            var block = Path.FirstBlock(Distance, end, shore, cast.AttackKingdom ?? cast.Caster?.kingdom, cast.Caster?.id ?? 0);
            float change = Path.FirstChange(Distance, end, shore);
            float limit = Mathf.Min(1f, block.At, change);
            float begin = Mathf.InverseLerp(before, to, from), finish = Mathf.InverseLerp(before, to, exit);

            if (shore)
            {
                long actor = FindFirstFoot(Path, Before, After, Distance, end, begin, finish, limit,
                    out float at, out Vector3 foot);
                if (actor != 0 && at < Mathf.Min(block.At, change))
                {
                    Distance = Mathf.Lerp(Distance, end, at);
                    StoppedAt = Mathf.Lerp(from, exit, at);
                    Stop = foot;
                    contacts.Add(new SpellContact(Mathf.Lerp(begin, finish, at),
                        new SpellEvent(SpellEventKind.Actor, foot, actor, direction: Path.Forward)));
                    return;
                }
            }

            Distance = Mathf.Lerp(Distance, end, limit);
            float when = Mathf.Lerp(from, exit, limit);
            float fraction = Mathf.Lerp(begin, finish, limit);
            if (block.At <= limit)
            {
                StoppedAt = when;
                Stop = block.Point;
                Rebound = block.Away;
                contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Obstacle, Stop,
                    direction: Rebound)));
            }
            else if (!shore && change <= limit)
            {
                BankAt = when;
                BankDistance = Distance;
                contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Ground, Path.At(Distance),
                    direction: Path.Forward)));
            }
            else if (shore && change <= limit || Distance >= reach)
            {
                StoppedAt = when;
                Stop = Path.At(Distance);
                contacts.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Arrived, Stop,
                    direction: Path.Forward)));
            }
        }
    }

    private sealed class TideShape : SpellShape, IWorldSpellLaunch, ISceneContacts, IWaterRoute, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            var wave = waves.GetValue(part, static _ => new());
            wave.Path = new FoamTidePath(null, null, part.Step.Origin, part.Step.Aim, cast.Local);
            Art(cast.Visuals, part.Step.Index).Wave = wave;
        }

        public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
            scene.Channel(start, aim, true);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            FoamTidePath route = null;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource &&
                part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still)
            {
                route = FoamTidePath.Find(World.world, cast.Caster.current_position, part.Step.Aim,
                    cast.Order.WorldScope);
                if (route != null) part.MoveOrigin(route.Origin, route.Forward);
            }
            Art(cast.Visuals, part.Step.Index).Wave = waves.GetValue(part, _ => new Wave { Path = route });
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            Wave wave = waves.GetValue(part, static _ => new());
            bool newRoute = wave.Path == null;
            wave.Path ??= FoamTidePath.Find(World.world, next.Position, part.Step.Aim, cast.Order.WorldScope);
            if (next.Position.z > .045f || wave.Path == null ||
                next.LandedAge < Gather && !wave.Path.CanDraw(wave.Path.Origin, true))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return SpellEventKind.None;
            }

            if (cast.Local != null)
            {
                wave.After.Clear();
                foreach (var actor in cast.LocalTargets(wave.Path.Origin, wave.Path.Reach + 1f))
                {
                    if (wave.Time == 0f) wave.Before[actor.Id] = actor.Foot;
                    wave.After[actor.Id] = actor.Foot;
                }
            }
            else
            {
                var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
                if (newRoute || wave.Time == 0f) CaptureFeet(wave.Path, enemies, wave.Before);
                CaptureFeet(wave.Path, enemies, wave.After);
            }
            float from = Mathf.Max(wave.Time, Gather);
            if (wave.BankAt < 0f) wave.Move(cast, from, next.LandedAge, wave.Time, false, contacts);
            if (wave.StoppedAt < 0f && wave.BankAt >= 0f)
                wave.Move(cast, Mathf.Max(wave.BankAt, from), next.LandedAge, wave.Time, true, contacts);
            wave.Time = next.LandedAge;
            (wave.Before, wave.After) = (wave.After, wave.Before);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.55f, .23f, .39f), frame.Size), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(world.Cast, frame, -1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0 ||
                result.Kind == SpellEventKind.Interrupted) return;
            TideArt art = Art(world, frame.Seed);
            if (art.Wave?.Path == null) return;
            SpellFrame stopped = frame;
            float fade = frame.Size.z > 1f ? FoamTideGrandDrawing.Fade : Fade;
            world.KeepArt(frame.Seed, fade, age => art.Draw(world.Cast, stopped, age));
        }

        private static TideArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new TideArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class TideArt(Transform root, int seed) : IInkPieces
    {
        /// <summary>从本场实际行程取当前位置和转向，画笔不接触水路和受击者。</summary>
        public void Sample(WorldSpellBrush brush,in SpellFrame frame,InkPattern pattern,in Pigment ink)
        {
            if(Wave?.Path is not { } path)return;
            var tip=path.At(Wave.Distance);
            float u=Mathf.Clamp01(Wave.Distance/Mathf.Max(.01f,path.Reach));
            var pose=new InkPose(tip,path.Forward,path.Side,Wave.Time,u,frame.DetailScale,frame.Seed,
                new(Wave.Distance,Wave.BankDistance),actionAge:Wave.Time,working:1,
                section:path.Origin-tip,contents:Wave.BankAt>=0?1:0);
            brush.Paint(pattern,pose,ink,3);
        }

        internal Wave Wave;
        private FoamTideDrawing drawing;
        private FoamTideGrandDrawing grand;

        internal void Draw(WorldSpellCast cast, in SpellFrame frame, float after)
        {
            FoamTidePath path = Wave?.Path;
            bool air = path == null;
            path ??= new FoamTidePath(World.world, cast.Order.WorldScope, frame.Position,
                frame.Position + (Vector3)frame.Forward);
            drawing ??= new FoamTideDrawing(root, path, seed);
            float distance = Wave?.Distance ?? 0f;
            float time = air ? frame.Age + Gather : Mathf.Max(0f, frame.LandedAge);
            float stopped = Wave?.StoppedAt ?? -1f;
            Vector2 point = Wave?.Stop ?? default;
            if (after >= 0f)
            {
                if (stopped < 0f)
                {
                    stopped = time;
                    point = path.At(distance);
                }
                time = stopped + after;
            }
            float bank = Wave?.BankAt ?? -1f;
            Vector2 rebound = Wave?.Rebound ?? default;
            drawing.Draw(time, distance, bank, stopped, point, rebound, path, air ? frame.Position.z : 0f);
            if (!air && frame.Size.z > 1f)
            {
                grand ??= new FoamTideGrandDrawing(root, path);
                grand.Draw(time, distance, bank, stopped, point, rebound, frame.Size.z);
            }
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
