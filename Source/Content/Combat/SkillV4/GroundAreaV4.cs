using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GroundAreaV4
{
    private enum Shape { Circle, Ring, Strip }

    /// <summary>霜滩出手时只覆盖最后范围的一部分，预警会画出完整范围。</summary>
    private const float FrostStartingScale = .38f;

    internal static readonly SpellRecipe LightningLane = Build(Shape.Strip, 1.5f, 5.5f, 2.55f, .65f,
        GroundSurfaceStyle.Lightning, SpellEventKind.Actor, Conduct, SpellEventKind.Damage | SpellEventKind.Blocked, sections: 4);
    internal static readonly SpellRecipe FrostBank = Build(Shape.Circle, 3.1f, 3.1f, 3.2f, .15f,
        GroundSurfaceStyle.Frost, SpellEventKind.AreaEntered, Slow, SpellEventKind.StatusApplied, grow: .9f);
    internal static readonly SpellRecipe SpringWell = Build(Shape.Circle, 3.1f, 3.1f, 3.5f, .75f,
        GroundSurfaceStyle.Spring, SpellEventKind.Actor, Restore, SpellEventKind.Healed, friendly: true);
    internal static readonly SpellRecipe SpringRing = Build(Shape.Ring, 3.1f, 3.1f, 3.5f, .75f,
        GroundSurfaceStyle.Spring, SpellEventKind.Actor, Restore, SpellEventKind.Healed, friendly: true);
    internal static readonly SpellRecipe EmberTrail = Build(Shape.Circle, 1.25f, 1.25f, 1.45f, .45f,
        GroundSurfaceStyle.Ember, SpellEventKind.Actor, effect => WorldSpellEffects.ApplyDamage(effect, 5f,
            ElementComposition.Static.Fire), SpellEventKind.Damage | SpellEventKind.Blocked);
    internal static readonly SpellRecipe MudPool = Build(Shape.Circle, 2.8f, 2.8f, 3.1f, .15f,
        GroundSurfaceStyle.Mud, SpellEventKind.AreaEntered, Slow, SpellEventKind.StatusApplied);

    private static SpellRecipe Build(Shape kind, float width, float depth, float duration, float interval,
        GroundSurfaceStyle style, SpellEventKind on, Action<SpellEffectContext> apply, SpellEventKind emits,
        bool friendly = false, float grow = 0f, int sections = 1)
    {
        var shape = new AreaShape(kind, width, depth, style, interval, duration, sections, friendly);
        return new SpellRecipe(shape)
        {
            Origin = GroundSlot,
            Windup = .24f,
            Duration = duration,
            PulseInterval = interval,
            GrowthSeconds = grow,
            Size = grow > 0f ? new Vector3(FrostStartingScale, FrostStartingScale, 1f) : Vector3.one,
            Growth = grow > 0f ? new Vector3(1f / FrostStartingScale, 1f / FrostStartingScale, 1f) : Vector3.one,
            ContactEvents =
            [
                new(SpellEventKind.Released | SpellEventKind.Pulse | SpellEventKind.Expired, shape.ReadOccupants,
                    emits: SpellEventKind.Actor | SpellEventKind.AreaEntered | SpellEventKind.AreaExited),
            ],
            Effects = [new(on, apply, emits: emits)],
        };
    }

    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => (Vector2)slot;

    private static void Conduct(SpellEffectContext effect)
    {
        WorldTile tile = GroundCoverageV4.At(effect.Result.Point);
        float damage = WetSurface.Contains(World.world, tile) ? 13f : 9f;
        WorldSpellEffects.ApplyDamage(effect, damage, ElementComposition.Static.Lightning);
    }

    private static void Slow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent contact = context.Result;
        Actor target = World.world.units.get(contact.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(contact.Point)) return;
        var applied = CombatStatusEffects.ApplyContactStatusValues(target, StatusEffects.Slow, 1.3f, world.Caster,
            world.Caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Refresh,
            new BaseStats { [strings.S.multiplier_speed] = -.26f });
        if (!applied.Instance.IsNull)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, contact.Point, contact.Target, applied.Remaining, contact.Direction));
    }

    private static void Restore(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent contact = context.Result;
        Actor target = World.world.units.get(contact.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(contact.Point)) return;
        var before = SpringHealCast.ReadLife(target);
        float asked = Mathf.Min(before.Maximum * .035f * world.EffectScale, before.Maximum - before.Current);
        if (!(asked > 0f)) return;
        CombatResourceEffects.RestoreHealth(target, asked);
        float restored = SpringHealCast.ReadLife(target).Current - before.Current;
        if (restored > 0f)
            context.Emit(new SpellEvent(SpellEventKind.Healed, contact.Point, contact.Target, restored, contact.Direction));
    }

    private sealed class AreaShape(Shape kind, float width, float depth, GroundSurfaceStyle style,
        float interval, float duration, int sections, bool friendly) : SpellShape, IWorldSpellPlacement
    {
        private sealed class Occupants
        {
            internal Dictionary<long, Vector3> Previous = new(), Current = new();
        }

        private readonly ConditionalWeakTable<SpellInstance, Occupants> occupants = new();

        public override SpellVolume Measure(in SpellFrame frame) =>
            new((Vector2)frame.Position, new Vector3(width * frame.Size.x, depth * frame.Size.y, .04f),
                frame.Forward, kind != Shape.Strip);

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            GroundCoverageV4.OpenGround(GroundCoverageV4.At(volume.Centre));

        private float Inner(SpellVolume volume) => kind == Shape.Ring ? Mathf.Min(volume.Half.x, volume.Half.y) * .52f : 0f;

        private int Section(SpellVolume volume, Vector3 point) => Mathf.Clamp(
            Mathf.FloorToInt((.5f + .5f * Vector2.Dot(point - volume.Centre, volume.Forward) / volume.Half.y) * sections),
            0, sections - 1);

        private int ActiveSection(float age) => Mathf.Min(sections - 1, Mathf.FloorToInt((age + .001f) / interval));

        internal void ReadOccupants(SpellEffectContext effect)
        {
            var world = (WorldSpellCast)effect.World;
            var state = occupants.GetOrCreateValue(effect.Part);
            SpellVolume volume = effect.Part.Volume;
            state.Current.Clear();
            if (effect.Result.Kind != SpellEventKind.Expired)
            {
                var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom);
                foreach (Actor actor in CombatTargeting.CandidateChunks(volume.Centre, volume.Reach))
                    Collect(actor, enemies);
                if (friendly) Collect(world.Caster, enemies);
            }
            foreach (var previous in state.Previous)
                if (!state.Current.ContainsKey(previous.Key))
                    effect.Emit(new SpellEvent(SpellEventKind.AreaExited, previous.Value, previous.Key, direction: volume.Forward));
            (state.Previous, state.Current) = (state.Current, state.Previous);

            void Collect(Actor actor, CombatTargeting.CastEnemies enemies)
            {
                if (actor?.data == null || !actor.isAlive() || actor.isFlying() || state.Current.ContainsKey(actor.id)) return;
                bool matches = friendly ? actor == world.Caster ||
                    SkillTargetRelationResolver.IsFriendly(world.Caster, actor, world.AttackKingdom) : enemies.Matches(actor);
                Vector3 foot = SpatialActorPose.Foot(actor);
                if (!matches || foot.z > .28f || !world.Allows(foot) ||
                    GroundCoverageV4.At(foot) is not { } tile) return;
                Vector3 centre = GroundCoverageV4.Centre(tile);
                if (!GroundCoverageV4.Contains(volume, centre, Inner(volume)) ||
                    !GroundCoverageV4.Clear(world, volume.Centre, centre)) return;
                state.Current.Add(actor.id, foot);
                if (!state.Previous.ContainsKey(actor.id))
                    effect.Emit(new SpellEvent(SpellEventKind.AreaEntered, foot, actor.id, direction: volume.Forward));
                if (sections == 1 || Section(volume, centre) == ActiveSection(effect.Part.Frame.Age))
                    effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: volume.Forward));
            }
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        /// <summary>减速生效和实际回血才会给对应脚点增加短促画面。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (style == GroundSurfaceStyle.Frost && result.Kind == SpellEventKind.StatusApplied ||
                style == GroundSurfaceStyle.Spring && result.Kind == SpellEventKind.Healed)
                world.GroundSurface(style).NoteHit(result, world.Clock);
        }

        private void Paint(in SpellFrame frame, ISpellBrush brush, bool preparing)
        {
            if (brush is not WorldSpellBrush world) return;
            Vector3 size = preparing && style == GroundSurfaceStyle.Frost
                ? Vector3.Scale(frame.ContactSize, new Vector3(1f / FrostStartingScale, 1f / FrostStartingScale, 1f))
                : frame.ContactSize;
            var actual = new SpellFrame(frame.Position, frame.Forward, size, frame.Age, frame.Progress, frame.Seed);
            SpellVolume area = Measure(actual);
            float fade = preparing ? 1f : Mathf.Clamp01((1f - frame.Progress) * duration / .24f);
            bool material = style is GroundSurfaceStyle.Frost or GroundSurfaceStyle.Spring;
            float opacity = preparing
                ? Mathf.Lerp(.12f, material ? .26f : .38f, frame.Progress)
                : (material ? Mathf.Lerp(.65f, .91f, Mathf.Clamp01(frame.Age / .14f))
                    : Mathf.Lerp(.44f, .82f, Mathf.Clamp01(frame.Age / .14f))) * fade;
            float ripple = preparing ? 0f : Mathf.Lerp(1f, .36f, Mathf.Repeat(frame.Age / interval, 1f));
            if (!material) ripple *= fade;
            world.GroundSurface(style).AddArea(world.Cast, area, Inner(area), opacity, ripple,
                ActiveSection(frame.Age), sections, frame, preparing);
        }
    }
}
