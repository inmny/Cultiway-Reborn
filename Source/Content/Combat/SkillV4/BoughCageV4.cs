using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BoughCageCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BoughCageV4
{
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, CageTarget>> targets = new();

    internal static SpellRecipe Recipe { get; } = new(new CageShape())
    {
        Windup = SlideAt,
        Duration = CloseAt - SlideAt,
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchFoot, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, BindFoot, SpellRepeat.OncePerPart,
                emits: SpellEventKind.StatusApplied | SpellEventKind.Ground) { Meaning = new("Hinder","bind") },
        ],
    };

    private static void TouchFoot(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        if (frame.Position.z > .03f || !cast.Allows(frame.Position)) return;
        var target = new SpellOperations.Recipient(cast, context.Part.Step.TargetId);
        if (!target.Alive) return;
        if (cast.Local == null && (!targets.GetValue(cast, static _ => new()).TryGetValue(frame.Seed, out CageTarget aim) ||
            !aim.Present(cast) || aim.Actor != target.Person)) return;
        Vector3 foot = target.Foot;
        Vector2 offset = foot - frame.Position;
        if (Mathf.Abs(offset.x) > HalfWidth * frame.Size.x || Mathf.Abs(offset.y) > HalfDepth * frame.Size.y) return;
        Vector2 source = cast.Foot;
        bool Blocked(Vector2 point) => cast.Local != null ? !cast.Local.ClearPath(source, point) :
            IsBlocked(World.world, cast.Caster, cast.Order, source, point);
        if (!cast.Allows(foot) || Blocked(frame.Position) || offset.sqrMagnitude > 0f && Blocked(foot)) return;
        context.Emit(new SpellEvent(SpellEventKind.Actor, foot, target.Id, direction: frame.Forward));
    }

    private static void BindFoot(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        targets.GetValue(cast, static _ => new()).TryGetValue(context.Part.Step.Index, out var aim);
        if (cast.Local == null && (aim?.Present(cast) != true || aim.Actor.id != context.Result.Target)) return;
        float duration = HoldFor;
        if (!SpellOperations.Affect(context, "bound", duration, actor =>
        {
            var applied = CombatStatusEffects.ApplyConfirmedResult(actor, StatusEffects.Bound, HoldFor, cast.PresentAuthor, cast.CasterPower);
            if (aim != null) aim.Binding = applied.Instance;
            duration = applied.Remaining;
            return applied;
        })) return;
        var hit = context.Result;
        context.Emit(new SpellEvent(SpellEventKind.Ground, hit.Point, hit.Target, duration, hit.Direction));
    }

    private static bool Eligible(WorldSpellCast cast, Actor actor) => CanTarget(cast.Caster,
        new ActiveAbilityTarget(actor, actor.current_position, attackKingdom: cast.AttackKingdom,
            worldScope: cast.Order.WorldScope));

    private sealed class CageTarget(Actor actor)
    {
        private readonly ActorData identity = actor.data;
        internal Actor Actor { get; } = actor;
        internal Vector3 Foot { get; } = SpatialActorPose.Foot(actor);
        internal Entity Binding;

        internal bool Present(WorldSpellCast cast) => Actor.data == identity && Eligible(cast, Actor);
        internal bool Holding() => Actor.data == identity && BoughCageCast.Holding(Actor, Binding);
    }

    private sealed class CageShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var held = targets.GetValue(cast, static _ => new());
            if (held.ContainsKey(step.Index)) return true;
            Actor actor = WorldSpellEffects.ActorAtSlot(step, candidate => Eligible(cast, candidate));
            if (actor?.data != null) held.Add(step.Index, new CageTarget(actor));
            return true;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!targets.GetValue(cast, static _ => new()).TryGetValue(part.Step.Index, out CageTarget aim)) return;
            Vector3 origin = part.Recipe.Origin == (OriginRule)SpellOrigins.AtSlot ? aim.Foot : part.Step.Origin;
            part.MoveOrigin(origin, part.Step.Forward, aim.Foot, aim.Actor.id);
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
            Vector3.Scale(new Vector3(HalfWidth, HalfDepth, .04f), frame.Size), Vector2.up, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress, 0f, -1f, -1f, null);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, 1f, frame.Progress, -1f, -1f, null);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Expired or SpellEventKind.StatusApplied)) return;
            bool applied = result.Kind == SpellEventKind.StatusApplied;
            targets.GetValue(world.Cast, static _ => new()).TryGetValue(frame.Seed, out CageTarget aim);
            CageArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            Vector2? contact = applied ? (Vector2)result.Point : null;
            float openAt = applied ? -1f : 0f;
            float openFor = frame.Size.z > 1f ? .40f : OpenFor;
            world.KeepArt(frame.Seed, (applied ? result.Amount : 0f) + openFor, age =>
            {
                if (openAt < 0f && aim?.Holding() != true) openAt = age;
                float open = openAt < 0f ? -1f : Mathf.Clamp01((age - openAt) / openFor);
                art.Draw(stopped, 1f, 1f, age, open, contact);
            });
        }

        private static CageArt Art(WorldSpellBrush world, int index) => world.UseArt(index, root => new CageArt(root));
    }

    private sealed class CageArt(Transform root) : IDisposable
    {
        private BoughCageDrawing small;
        private BoughCageGrandDrawing large;
        private Vector2 size;

        internal void Draw(in SpellFrame frame, float warning, float slide, float age, float opening, Vector2? hit)
        {
            Vector2 targetSize = frame.ContactSize;
            Vector2 point = (Vector2)frame.Position + Vector2.up * frame.Position.z;
            if (small == null || (targetSize - size).sqrMagnitude > .000625f)
            {
                Dispose();
                size = targetSize;
                small = new BoughCageDrawing(root, point, size);
            }
            small.Place(point);
            small.Draw(warning, slide, age, opening);
            if (frame.Size.z <= 1f) return;
            large ??= new BoughCageGrandDrawing(root, point, size, false);
            large.Place(point);
            large.Draw(Mathf.Min(7f, frame.Size.z), slide, age, opening, hit.HasValue, hit.GetValueOrDefault() - point);
        }

        public void Dispose()
        {
            small?.Dispose();
            large?.Dispose();
            small = null;
            large = null;
        }
    }
}
