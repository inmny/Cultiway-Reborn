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

    /// <summary>雷脉每拍放电一次，每四拍扫完一轮。</summary>
    internal const float LightningInterval = .16f;
    internal const int LightningSections = 4;
    private const int LightningSweeps = 4;
    private const float LightningTargetInterval = .45f;

    internal static readonly SpellRecipe LightningLane = Build(Shape.Strip, 1.5f, 5.5f, 2.55f, LightningInterval,
        GroundSurfaceStyle.Lightning, SpellEventKind.Actor, Conduct, SpellEventKind.Damage | SpellEventKind.Blocked);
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
        bool friendly = false, float grow = 0f)
    {
        var shape = new AreaShape(kind, width, depth, style, interval, duration, friendly);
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
        => WorldSpellEffects.ApplyDamage(effect, effect.Result.Amount, ElementComposition.Static.Lightning);

    /// <summary>放电按实例时间推进，第一拍发生在释放时。</summary>
    internal static int LightningBeat(float age) => Mathf.FloorToInt((age + .0001f) / LightningInterval);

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
        float interval, float duration, bool friendly) : SpellShape, IWorldSpellPlacement
    {
        private sealed class Occupants
        {
            internal Dictionary<long, Vector3> Previous = new(), Current = new();
            /// <summary>每个已接触目标最近的放电拍与累计次数，护盾挡下也占一拍。</summary>
            internal Dictionary<long, (int Beat, int Count)> Struck;
        }

        private readonly ConditionalWeakTable<SpellInstance, Occupants> occupants = new();

        public override SpellVolume Measure(in SpellFrame frame) =>
            new((Vector2)frame.Position, new Vector3(width * frame.Size.x, depth * frame.Size.y, .04f),
                frame.Forward, kind != Shape.Strip);

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            GroundCoverageV4.OpenGround(GroundCoverageV4.At(volume.Centre));

        private float Inner(SpellVolume volume) => kind == Shape.Ring ? Mathf.Min(volume.Half.x, volume.Half.y) * .52f : 0f;

        internal void ReadOccupants(SpellEffectContext effect)
        {
            var world = (WorldSpellCast)effect.World;
            var state = occupants.GetOrCreateValue(effect.Part);
            SpellVolume volume = effect.Part.Volume;
            bool lightning = style == GroundSurfaceStyle.Lightning;
            bool expired = effect.Result.Kind == SpellEventKind.Expired;
            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom);
            if (lightning && !expired)
            {
                // 同帧追上多拍时，执行器仍逐个派发到点的脉冲。用本拍的时间分段。
                int beat = effect.Result.Kind == SpellEventKind.Released ? 0 : LightningBeat(effect.Part.NextPulse);
                if (beat % LightningSections == 0)
                    UpdateOccupants();
                StrikeSection(effect, world, volume, enemies, state, beat);
                return;
            }
            UpdateOccupants();

            void UpdateOccupants()
            {
                state.Current.Clear();
                if (!expired)
                {
                    foreach (Actor actor in CombatTargeting.CandidateChunks(volume.Centre, volume.Reach))
                        Collect(actor);
                    if (friendly) Collect(world.Caster);
                }
                foreach (var previous in state.Previous)
                    if (!state.Current.ContainsKey(previous.Key))
                        effect.Emit(new SpellEvent(SpellEventKind.AreaExited, previous.Value, previous.Key, direction: volume.Forward));
                (state.Previous, state.Current) = (state.Current, state.Previous);
            }

            void Collect(Actor actor)
            {
                if (!TryReadFoot(actor, world, enemies, out Vector3 foot, out Vector3 centre) ||
                    state.Current.ContainsKey(actor.id) || !GroundCoverageV4.Contains(volume, centre, Inner(volume)) ||
                    !GroundCoverageV4.Clear(world, volume.Centre, centre)) return;
                state.Current.Add(actor.id, foot);
                if (!state.Previous.ContainsKey(actor.id))
                    effect.Emit(new SpellEvent(SpellEventKind.AreaEntered, foot, actor.id, direction: volume.Forward));
                if (!lightning)
                    effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, direction: volume.Forward));
            }
        }

        /// <summary>只结算本拍所在的一段。沿雷带跑动和被护盾挡住都不能刷新伤害额度。</summary>
        private void StrikeSection(SpellEffectContext effect, WorldSpellCast world, SpellVolume volume,
            CombatTargeting.CastEnemies enemies, Occupants state, int beat)
        {
            if (beat >= LightningSections * LightningSweeps) return;
            var struck = state.Struck ??= new();
            int section = beat % LightningSections;
            float halfLength = volume.Half.y / LightningSections;
            Vector2 centre = (Vector2)volume.Centre + volume.Forward * ((2 * section + 1 - LightningSections) * halfLength);
            float reach = new Vector2(volume.Half.x, halfLength).magnitude;
            foreach (Actor actor in CombatTargeting.CandidateChunks(centre, reach))
            {
                if (!TryReadFoot(actor, world, enemies, out Vector3 foot, out Vector3 tile) ||
                    !GroundCoverageV4.Contains(volume, tile, 0f)) continue;
                float along = Vector2.Dot(tile - volume.Centre, volume.Forward);
                int slot = Mathf.Clamp(Mathf.FloorToInt(.5f * (1f + along / volume.Half.y) * LightningSections),
                    0, LightningSections - 1);
                if (slot != section) continue;
                struck.TryGetValue(actor.id, out var last);
                if (last.Count > 0 && (last.Count >= LightningSweeps || last.Beat / LightningSections == beat / LightningSections ||
                    (beat - last.Beat) * LightningInterval < LightningTargetInterval)) continue;
                if (!GroundCoverageV4.Clear(world, volume.Centre, tile)) continue;
                struck[actor.id] = (beat, last.Count + 1);
                float power = last.Count == 0 ? 3f : 2f;
                if (WetSurface.Contains(World.world, GroundCoverageV4.At(tile))) power += 1f;
                effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, actor.id, power, volume.Forward));
            }
        }

        /// <summary>不同地面材料共用脚点、敌我和离地检查。</summary>
        private bool TryReadFoot(Actor actor, WorldSpellCast world, CombatTargeting.CastEnemies enemies,
            out Vector3 foot, out Vector3 centre)
        {
            foot = centre = default;
            if (actor?.data == null || !actor.isAlive() || actor.isFlying()) return false;
            bool matches = friendly ? actor == world.Caster ||
                SkillTargetRelationResolver.IsFriendly(world.Caster, actor, world.AttackKingdom) : enemies.Matches(actor);
            if (!matches) return false;
            foot = SpatialActorPose.Foot(actor);
            if (foot.z > .28f || !world.Allows(foot) || GroundCoverageV4.At(foot) is not { } tile) return false;
            centre = GroundCoverageV4.Centre(tile);
            return true;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        /// <summary>对应材质只在实际结算的脚点留下短促反馈。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && (style, result.Kind) is
                (GroundSurfaceStyle.Frost or GroundSurfaceStyle.Mud, SpellEventKind.StatusApplied) or
                (GroundSurfaceStyle.Spring, SpellEventKind.Healed) or
                (GroundSurfaceStyle.Ember or GroundSurfaceStyle.Lightning, SpellEventKind.Damage or SpellEventKind.Blocked))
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
            float opacity = preparing
                ? Mathf.Lerp(.12f, .26f, frame.Progress)
                : Mathf.Lerp(.65f, .91f, Mathf.Clamp01(frame.Age / .14f)) * fade;
            float ripple = preparing ? 0f : Mathf.Lerp(1f, .36f, Mathf.Repeat(frame.Age / interval, 1f));
            world.GroundSurface(style).AddArea(world.Cast, area, Inner(area), opacity, ripple,
                style == GroundSurfaceStyle.Lightning && !preparing ? LightningBeat(frame.Age) : -1, frame, preparing);
        }
    }
}
