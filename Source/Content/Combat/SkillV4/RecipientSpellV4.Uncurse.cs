using System;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UncurseTouchCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private const float UncurseContact = .01f;
    private static readonly ConditionalWeakTable<SpellInstance, CurseAtLaunch> startingCurses = new();

    internal static SpellRecipe UncurseTouch { get; } = WithEffect(new UncurseShape(), ContactTime - UncurseContact,
        UncurseContact, SpellTrajectories.Still,
        new EffectRule(SpellEventKind.Actor, UndoCurse, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared),
        SpellOrigins.AtSlot);

    internal static bool CanUncurseAnyFriend(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static void UndoCurse(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point) ||
            !startingCurses.TryGetValue(context.Part, out CurseAtLaunch starting) ||
            starting.Data == null || FindCurse(actor) is not { } curse || curse.data != starting.Data ||
            !ClearCurse(actor, curse)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, 1f, hit.Direction));
    }

    private sealed class UncurseShape()
        : RecipientShape<UncurseArt>(0f, SpellTrajectories.Still, true, SpellOrigins.AtSlot, chooseAtSlot: true)
    {
        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            if (World.world.units.get(part.Step.TargetId) is { data: not null } actor)
                startingCurses.GetValue(part, _ => new CurseAtLaunch(FindCurse(actor)?.data));
        }

        protected override float Tail => PeelTime;
        protected override float TailLength(in SpellFrame frame) =>
            UncurseArt.Size(frame) > 1f ? UncurseTouchDrawing.GrandPeelTime : Tail;
        protected override float Fade => EmptyTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ChestAt(receiver, out _, out _);
        protected override UncurseArt Create(Transform root, int seed) => new(new UncurseTouchDrawing(root));

        protected override void FitArt(UncurseArt art, Actor receiver, SpellInstance part)
        {
            ChestAt(receiver, out art.Scale, out art.Facing);
            art.Origin = part?.Step.Origin ?? SpatialActorPose.Foot(receiver);
        }

        protected override void Flight(UncurseArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) =>
            art.Draw(frame, gather < 1f ? gather : travel, fade > 0f ? fade * Fade : -1f, false);

        protected override void Settle(UncurseArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, 1f, age, true);
    }

    private sealed class UncurseArt(UncurseTouchDrawing drawing) : IDisposable
    {
        internal float Facing = 1f, Scale = 1f;
        internal Vector2 Origin;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float closing, float age, bool cleared)
        {
            float size = Size(frame);
            drawing.Draw(frame.Position, Origin, Facing, Scale, closing, age, cleared, false, size, size, live: true);
        }

        public void Dispose() => drawing.Dispose();
    }

    private sealed class CurseAtLaunch(StatusData data)
    {
        internal readonly StatusData Data = data;
    }
}
