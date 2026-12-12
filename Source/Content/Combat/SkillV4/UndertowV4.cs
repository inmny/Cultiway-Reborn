using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UndertowCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class UndertowV4
{
    internal static SpellRecipe Recipe { get; } = new(new EbbShape())
    {
        Windup = PrepareTime,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground),
            new(SpellEventKind.Ground, SpellOperations.Bind(TouchFeet, SpellOperations.Touch), SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(PullInward, SpellOperations.Move(-1f)), SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Pulled | SpellEventKind.Blocked),
        ],
    };

    private static void TouchFeet(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        WorldSpellEffects.ContactGroundCircle(context, .01f, preferSelected: false,
            accepts: actor => CanPull(World.world, cast.Order.WorldScope, actor));
    }

    private static void PullInward(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (!cast.Allows(hit.Point) || !TryPull(World.world, cast.Order.WorldScope, cast.Caster, actor,
                context.Part.Frame.Position, out PullResult result)) return;
        if (result.Distance >= MinPull)
            context.Emit(new SpellEvent(SpellEventKind.Pulled, result.Stop, hit.Target, result.Distance, result.Direction));
        if (result.Blocked)
            context.Emit(new SpellEvent(SpellEventKind.Blocked, result.Stop, hit.Target, direction: result.Direction));
    }

    private sealed class EbbShape : SpellShape
    {
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, 1f);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Pulled || result.Kind == SpellEventKind.Blocked && result.Amount < MinPull)
            {
                EbbArt wave = Art(world, frame.Seed);
                wave.ReadFrame(frame);
                Vector2 to = result.Point;
                wave.Picture.RecordPull(to - result.Direction * result.Amount, to, result.Direction,
                    result.Kind == SpellEventKind.Blocked);
            }
            if (result.Kind != SpellEventKind.Expired) return;
            EbbArt drawing = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float duration = frame.Size.z > 1f ? UndertowBreakerDrawing.EbbTime : AfterTime;
            world.KeepArt(frame.Seed, duration, age => drawing.Draw(stopped, 1f, age));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float warning)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, warning, -1f);
        }

        private static EbbArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new EbbArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class EbbArt(Transform root, int seed) : IDisposable
    {
        internal UndertowDrawing Picture { get; private set; }
        private UndertowBreakerDrawing breaker;
        private float radius, lift;

        internal void ReadFrame(in SpellFrame frame)
        {
            float next = Radius * WorldSpellEffects.GroundScale(frame.ContactSize);
            if (Picture == null || Mathf.Abs(radius - next) > .025f || Mathf.Abs(lift - frame.Size.z) > .025f)
            {
                Dispose();
                radius = next;
                lift = frame.Size.z;
                Picture = new UndertowDrawing(root, frame.Position, seed, radius, lift <= 1f);
                if (lift > 1f)
                    breaker = new UndertowBreakerDrawing(root, frame.Position, seed, radius, new SpellAppearance(lift, 0f));
            }
            Picture.Place(frame.Position);
            breaker?.Place(frame.Position);
        }

        internal void Draw(in SpellFrame frame, float warning, float after)
        {
            ReadFrame(frame);
            Picture.Draw(warning, after);
            breaker?.Draw(warning * PrepareTime + Mathf.Max(0f, after), after, PrepareTime);
        }

        public void Dispose()
        {
            Picture?.Dispose();
            breaker?.Dispose();
            Picture = null;
            breaker = null;
        }
    }
}
