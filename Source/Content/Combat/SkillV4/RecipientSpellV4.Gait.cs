using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private const float HeelContact = .01f;

    internal static SpellRecipe RestoreGait { get; } = WithEffect(new GaitShape(),
        RestoreGaitCast.ContactTime - HeelContact, HeelContact, FollowHeel,
        new EffectRule(SpellEventKind.Actor, RestoreStep, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared),
        AtHeel);

    internal static bool CanSendGait(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && RestoreGaitCast.CanReach(caster, actor, target);

    private static Vector3 AtHeel(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 FollowHeel(in CastStep step, float age) =>
        World.world.units.get(step.TargetId) is { data: not null } actor
            ? RestoreGaitCast.ReadHeel(actor, out _, out _) : step.Origin;

    private static void RestoreStep(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor target = World.world.units.get(hit.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(hit.Point) ||
            !RestoreGaitCast.RemoveInjury(target, AssetManager.traits.get("crippled"))) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, target.id, 1f, hit.Direction));
    }

    private sealed class GaitShape() : RecipientShape<GaitArt>(0f, FollowHeel, true, AtHeel, chooseAtSlot: true)
    {
        protected override float Tail => RestoreGaitCast.FoldTime;
        protected override float Fade => RestoreGaitCast.EmptyTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            RestoreGaitCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 heel = RestoreGaitCast.ReadHeel(actor, out _, out _);
            return new AbilityCapsule(0, heel, heel, .10f, null);
        }
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            RestoreGaitCast.ReadHeel(receiver, out _, out _);
        protected override GaitArt Create(Transform root, int seed) => new(new RestoreGaitDrawing(root));
        protected override void FitArt(GaitArt art, Actor receiver, SpellInstance part) =>
            RestoreGaitCast.ReadHeel(receiver, out art.Height, out art.Facing);

        protected override void Flight(GaitArt art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade)
        {
            float closing = gather * Mathf.Lerp(.80f, 1f, travel);
            art.Drawing.Draw(frame.Position, art.Height, art.Facing, gather * RestoreGaitCast.ContactTime + frame.Age,
                closing, fade > 0f ? fade * Fade : -1f, false, false, frame.Size);
        }

        protected override void Settle(GaitArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Drawing.Draw(frame.Position, art.Height, art.Facing, RestoreGaitCast.ContactTime + age,
                1f, age, true, false, frame.Size);
    }

    private sealed class GaitArt(RestoreGaitDrawing drawing) : IDisposable
    {
        internal readonly RestoreGaitDrawing Drawing = drawing;
        internal float Height = 1f, Facing = 1f;
        public void Dispose() => Drawing.Dispose();
    }
}
