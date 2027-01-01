using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GroundAreaV4
{
    /// <summary>霜滩的预警给出全范围，生效区从较小的一片开始。</summary>
    private const float FrostStartingScale = .38f;
    // 正常高阶法宝的圆面可以完整交接，异常过大的场地仍受大小限制。
    private const float MaxInheritedHalf = 16f;

    internal static SpellRecipe Inherit(SpellRecipe recipe, in SpellGroundFootprint source)
    {
        if (recipe.Shape is not AreaShape area || source.Volume.Half.x <= .001f || source.Volume.Half.y <= .001f)
            return null;
        var fitted = recipe.Copy(area.WithFootprint(Limit(source)));
        // 已传入实际生效的分片。保留生长时序，但成熟时只填充原片。
        fitted.Size = new Vector3(1f / recipe.Growth.x, 1f / recipe.Growth.y, recipe.Size.z);
        return fitted;
    }

    /// <summary>同一上限用于继承覆盖和按落区布阵。</summary>
    internal static SpellGroundFootprint Limit(in SpellGroundFootprint source)
    {
        if (source.Pieces is { } pieces)
        {
            var limited = new List<SpellGroundFootprint>(pieces.Count);
            foreach (var piece in pieces) limited.Add(Limit(piece));
            return SpellGroundFootprint.Combine(limited);
        }
        SpellVolume volume = source.Volume;
        float scale = Mathf.Min(1f, MaxInheritedHalf / Mathf.Max(volume.Half.x, volume.Half.y));
        Vector2 centre = Vector2.LerpUnclamped(source.Source, volume.Centre, scale);
        return source.WithVolume(new SpellVolume(centre, volume.Half * scale, volume.Forward,
            volume.Round), source.Inner * scale);
    }

    /// <summary>地面作用明确提供的材质，创法不依赖当前地图上有没有人施法。</summary>
    private static readonly HashSet<string> availableMaterials = new();

    /// <summary>查询已有地面作用能否提供这种材质。</summary>
    /// <param name="material">需要借用的材质。</param>
    internal static bool Supports(string material) => availableMaterials.Contains(material);

    internal static readonly SpellRecipe LightningLane = Build(1.5f, 5.5f, 2.55f, GroundCadenceV4.Interval,
        GroundSurfaceStyle.Lightning, [SpellV4Decorations.Lightning],
        SpellEventKind.Actor, Conduct, SpellEventKind.Damage | SpellEventKind.Blocked, round: false);
    internal static readonly SpellRecipe FrostBank = Build(3.1f, 3.1f, 3.2f, .15f,
        GroundSurfaceStyle.Frost, [SpellV4Decorations.Ice],
        SpellEventKind.AreaEntered, Slow, SpellEventKind.StatusApplied, grow: .9f);
    internal static readonly SpellRecipe SpringWell = Build(3.1f, 3.1f, 3.5f, .75f,
        GroundSurfaceStyle.Spring, [SpellV4Decorations.Wood, SpellV4Decorations.Water],
        SpellEventKind.Actor, context => WorldSpellEffects.Restore(context, .035f), SpellEventKind.Healed, friendly: true);
    internal static readonly SpellRecipe SpringRing = Build(3.1f, 3.1f, 3.5f, .75f,
        GroundSurfaceStyle.Spring, [SpellV4Decorations.Wood, SpellV4Decorations.Water],
        SpellEventKind.Actor, context => WorldSpellEffects.Restore(context, .035f), SpellEventKind.Healed, friendly: true, ring: true);
    internal static readonly SpellRecipe EmberTrail = Build(1.25f, 1.25f, 1.45f, .45f,
        GroundSurfaceStyle.Ember, [SpellV4Decorations.Fire],
        SpellEventKind.Actor, effect => WorldSpellEffects.ApplyDamage(effect, 5f,
            ElementComposition.Static.Fire), SpellEventKind.Damage | SpellEventKind.Blocked);
    internal static readonly SpellRecipe MudPool = Build(2.8f, 2.8f, 3.1f, .15f,
        GroundSurfaceStyle.Mud, [SpellV4Decorations.Earth, SpellV4Decorations.Water],
        SpellEventKind.AreaEntered, Slow, SpellEventKind.StatusApplied);
    internal static readonly SpellRecipe PoisonPool = Build(2.2f, 2.2f, 2.4f, .3f,
        GroundSurfaceStyle.Poison, [SpellV4Decorations.Poison],
        SpellEventKind.AreaEntered, Poison, SpellEventKind.StatusApplied, windup: 0f);

    private static SpellRecipe Build(float width, float depth, float duration, float interval, GroundSurfaceStyle style,
        string[] materials, SpellEventKind on, Action<SpellEffectContext> apply, SpellEventKind emits, bool friendly = false,
        bool round = true, bool ring = false, float grow = 0f, float windup = .24f)
    {
        // 第一项为主材质，其余只供借势。能借水不代表地面留下了可导电的水体。
        availableMaterials.UnionWith(materials);
        return new SpellRecipe(new AreaShape(width, depth, style, materials, friendly, round, ring))
        {
            Material = materials[0],
            Origin = GroundSlot,
            Windup = windup,
            Duration = duration,
            PulseInterval = interval,
            GrowthSeconds = grow,
            Size = grow > 0f ? new Vector3(FrostStartingScale, FrostStartingScale, 1f) : Vector3.one,
            Growth = grow > 0f ? new Vector3(1f / FrostStartingScale, 1f / FrostStartingScale, 1f) : Vector3.one,
            PublicDecorations = style == GroundSurfaceStyle.Poison ? [SpellV4Decorations.Poison] : [],
            ContactEvents =
            [
                new(SpellEventKind.Released | SpellEventKind.Pulse | SpellEventKind.Expired,
                    effect => ((AreaShape)effect.Part.Step.Shape).ReadOccupants(effect),
                    emits: SpellEventKind.Actor | SpellEventKind.AreaEntered | SpellEventKind.AreaExited),
            ],
            Effects = [new(on, apply, style == GroundSurfaceStyle.Poison ? SpellRepeat.OncePerTarget : SpellRepeat.EveryEvent,
                emits: emits)],
        };
    }

    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => (Vector2)slot;

    private static void Conduct(SpellEffectContext effect) =>
        WorldSpellEffects.ApplyDamage(effect, effect.Result.Amount, ElementComposition.Static.Lightning);

    private static void Slow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent contact = context.Result;
        Actor target = world.ContactPerson(contact.Target);
        if (world.Local != null && target == null)
        {
            SpellOperations.ApplyStatus(context, "slow", 1.3f);
            return;
        }
        if (target?.data == null || !target.isAlive() || !world.Allows(contact.Point)) return;
        var applied = CombatStatusEffects.ApplyContactStatusValues(target, StatusEffects.Slow, 1.3f, world.PresentAuthor,
            world.CasterPower, ConstructionStatusApplication.Refresh,
            new BaseStats { [strings.S.multiplier_speed] = -.26f });
        context.EmitStatus(applied);
    }

    private static void Poison(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent touch = effect.Result;
        const float poisonSeconds = 3f, damagePerSecond = 3f;
        var body = world.Local?.Find(touch.Target);
        if (world.Local != null && body?.Person == null)
        {
            if (body is { Alive: true } && !body.Has("poison", world.Local.Time))
                SpellOperations.ApplyStatus(effect, "poison", poisonSeconds, damagePerSecond * world.EffectScale);
            return;
        }
        if (body is { Alive: false } || !world.Allows(touch.Point)) return;
        Actor target = world.ContactPerson(touch.Target);
        effect.EmitStatus(VenomDartCast.ApplyPoison(target, world.PresentAuthor,
            world.CasterPower, poisonSeconds, damagePerSecond * world.EffectScale));
    }

    /// <summary>同一份逻辑覆盖供预警、脚点查找、地面材质和本拍雷路读取。</summary>
    internal sealed class AreaShape(float width, float depth, GroundSurfaceStyle style, string[] materials,
        bool friendly, bool round, bool ring, SpellGroundFootprint? inherited = null) : SpellShape
    {
        private sealed class Occupants
        {
            internal Dictionary<long, Vector3> Previous = new(), Current = new();
            internal Dictionary<long, (int Beat, int Count)> Struck;
        }

        private readonly ConditionalWeakTable<SpellInstance, Occupants> occupants = new();
        internal bool Independent => inherited == null;

        /// <summary>只记上一拍仍在域中的人和已消耗的雷击次数。中间扫描表和地格引用不入档。</summary>
        internal void Capture(SpellInstance part, SpellFlightArchive.Member row, Func<long, long> identity)
        {
            if (!occupants.TryGetValue(part, out var state)) return;
            foreach (var entry in state.Previous)
            {
                var hit = state.Struck?.GetValueOrDefault(entry.Key) ?? default;
                (row.Crossings ??= new()).Add(new()
                {
                    Target = identity(entry.Key), Foot = entry.Value, Beat = hit.Beat, Count = hit.Count
                });
            }
            if (state.Struck == null) return;
            foreach (var entry in state.Struck)
                if (!state.Previous.ContainsKey(entry.Key))
                    (row.Crossings ??= new()).Add(new()
                    {
                        Target = identity(entry.Key), Beat = entry.Value.Beat, Count = entry.Value.Count
                    });
        }

        /// <summary>沿原阵位接回最近一次生效的覆盖。起手未落地时只恢复预警，不能提前供别的招式借用。</summary>
        internal void Restore(WorldSpellCast world, SpellInstance part, SpellFlightArchive.Member row, Func<long, long> resolve)
        {
            if (!Independent || part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still ||
                part.Released && !part.Started || !part.Released && row.Crossings != null)
                throw new InvalidOperationException("地面作用的阵位或落地记录无效");
            if (!part.Started) return;
            Prepare(world, part);
            if (!part.Released) return;
            if (!float.IsFinite(part.NextPulse) || part.NextPulse <= 0f || part.Recipe.PulseInterval <= 0f)
                throw new InvalidOperationException("地面作用的下一拍无效");
            float at = Mathf.Max(0f, part.NextPulse - part.Recipe.PulseInterval);
            if (row.Crossings != null)
            {
                var state = occupants.GetOrCreateValue(part);
                foreach (var item in row.Crossings)
                {
                    if (item.Target <= 0 || item.Count is < 0 or > GroundCadenceV4.Sweeps ||
                        item.Count != 0 && (!Lightning || item.Beat < 0 || item.Beat > GroundCadenceV4.Beat(at)))
                        throw new InvalidOperationException("入域记录无效");
                    long id = resolve(item.Target);
                    if (item.Foot is { } foot)
                    {
                        if (!float.IsFinite(foot.X) || !float.IsFinite(foot.Y) || !float.IsFinite(foot.Z))
                            throw new InvalidOperationException("入域脚点无效");
                        state.Previous.Add(id, foot);
                    }
                    if (item.Count != 0) (state.Struck ??= new()).Add(id, (item.Beat, item.Count));
                }
            }
            var field = world.Ground(part.Step.Index);
            RefreshCoverage(part, field, at);
            world.Fields.Register(world, part, field, materials);
        }

        internal bool Provides(string material) => Array.IndexOf(materials, material) >= 0;
        internal bool Friendly => friendly;
        internal bool Ring => ring;
        internal GroundSurfaceStyle Surface => style;
        private bool Lightning => style == GroundSurfaceStyle.Lightning;

        internal AreaShape WithFootprint(in SpellGroundFootprint footprint) =>
            new(width, depth, style, materials, friendly, round, ring, footprint);

        private SpellVolume Measure(in SpellFrame frame, Vector3 size) => inherited is { } source
            ? new SpellVolume(source.Volume.Centre,
                new Vector3(source.Volume.Half.x * size.x, source.Volume.Half.y * size.y, .04f),
                source.Volume.Forward, source.Volume.Round)
            : new SpellVolume((Vector2)frame.Position, new Vector3(width * size.x, depth * size.y, .04f), frame.Forward, round);

        public override SpellVolume Measure(in SpellFrame frame) => Measure(frame, frame.Size);

        internal bool CanPlace(WorldSpellCast world, in CastStep step) =>
            world.Allows(step.Origin, step.FollowPermission) && world.Allows(step.Aim, step.FollowPermission) &&
            GroundCoverageV4.OpenGround(GroundCoverageV4.At(step.Origin));

        internal void Prepare(WorldSpellCast world, SpellInstance part)
            => world.PrepareGround(part, Footprint(part));

        internal SpellGroundFootprint Footprint(SpellInstance part) => Footprint(part.Recipe, part.Frame);

        /// <summary>预览按成熟尺寸展示可覆盖地块，空心和继承范围沿用结算计算。</summary>
        internal SpellGroundFootprint Footprint(SpellRecipe recipe, in SpellFrame frame)
        {
            SpellVolume volume = Measure(frame, Vector3.Scale(recipe.Size, recipe.Growth));
            float inner = inherited?.Inner ?? 0f;
            if (ring) inner = Mathf.Max(inner, Mathf.Min(volume.Half.x, volume.Half.y) * .52f);
            return inherited is { Pieces: not null } multi
                ? ScalePieces(multi, Vector3.Scale(recipe.Size, recipe.Growth))
                : inherited is { } source ? source.WithVolume(volume, inner) :
                new SpellGroundFootprint(volume, volume.Centre, inner);
        }

        internal void RefreshCoverage(SpellInstance part, GroundCoverageV4.Field field, float at)
        {
            var actual = SpellScale.Sample(part.Recipe, at, part.Duration, part.RemainingSize);
            float scale = actual.x / (part.Recipe.Size.x * part.Recipe.Growth.x);
            field.Refresh(scale, collectWalls: Lightning);
        }

        private SpellGroundFootprint ScalePieces(in SpellGroundFootprint source, Vector3 size)
        {
            var scaled = new List<SpellGroundFootprint>(source.Pieces.Count);
            foreach (var piece in source.Pieces)
            {
                var volume = new SpellVolume(piece.Volume.Centre, Vector3.Scale(piece.Volume.Half, size),
                    piece.Volume.Forward, piece.Volume.Round);
                float hole = ring ? Mathf.Max(piece.Inner, Mathf.Min(volume.Half.x, volume.Half.y) * .52f) : piece.Inner;
                scaled.Add(piece.WithVolume(volume, hole));
            }
            return SpellGroundFootprint.Combine(scaled);
        }

        internal void ReadOccupants(SpellEffectContext effect)
        {
            var world = (WorldSpellCast)effect.World;
            if (world.Ground(effect.Part.Step.Index) is not { } field) return;
            var state = occupants.GetOrCreateValue(effect.Part);
            bool expired = effect.Result.Kind == SpellEventKind.Expired;
            float at = effect.Result.Kind == SpellEventKind.Released ? 0f : effect.Part.NextPulse;
            if (expired)
            {
                world.Fields.Expire(world, effect.Part);
            }
            else
            {
                RefreshCoverage(effect.Part, field, at);
                // 预警也会刷新覆盖，只有实际落地后才开放。后续脉冲直接更新同一份地格。
                if (effect.Result.Kind == SpellEventKind.Released)
                    world.Fields.Register(world, effect.Part, field, materials);
                if (field.Active.Count != 0) effect.RecordGround(field.Footprint);
            }
            int beat = Lightning ? GroundCadenceV4.Beat(at) : 0;
            bool checkOccupancy = !Lightning || expired || GroundCadenceV4.Section(beat) == 0;
            var enemies = world.Local == null ? new CombatTargeting.CastEnemies(world.AuthorId, world.AttackKingdom) : default;
            if (checkOccupancy) state.Current.Clear();
            if (!expired)
            {
                if (world.Local is { } local)
                {
                    foreach (var unit in local.Fighters)
                        if (unit.Alive && (unit.Allied(world.LocalCaster)) == friendly && field.HasCellAt(unit.Foot))
                            Visit(unit.Id, unit.Foot);
                }
                else
                {
                    Autonomy.PopulationRegister.Ground(world, field, style, beat);
                    if (field.Pieces == null) Scan(field);
                    else foreach (var piece in field.Pieces) Scan(piece);
                    if (friendly) Collect(world.Caster);
                }
            }
            if (!checkOccupancy) return;
            foreach (var previous in state.Previous)
                if (!state.Current.ContainsKey(previous.Key))
                    effect.Emit(new SpellEvent(SpellEventKind.AreaExited, previous.Value, previous.Key, direction: field.Volume.Forward));
            (state.Previous, state.Current) = (state.Current, state.Previous);

            void Scan(GroundCoverageV4.Field piece)
            {
                foreach (Actor actor in CombatTargeting.CandidateChunks(piece.Volume.Centre, piece.Volume.Reach + .72f))
                    Collect(actor);
            }

            void Collect(Actor actor)
            {
                if (!TryReadFoot(actor, world, enemies, out Vector3 foot) || !field.HasCellAt(foot)) return;
                Visit(actor.id, foot);
            }

            void Visit(long id, Vector3 foot)
            {
                var piece = field.AtPiece(foot);
                Vector2 forward = piece.Volume.Forward;
                if (checkOccupancy)
                {
                    if (state.Current.ContainsKey(id)) return;
                    state.Current.Add(id, foot);
                    if (!state.Previous.ContainsKey(id) &&
                        (!(style is GroundSurfaceStyle.Frost or GroundSurfaceStyle.Mud) ||
                         !world.Fields.Hold(world,id,foot)))
                        effect.Emit(new SpellEvent(SpellEventKind.AreaEntered, foot, id, direction: forward,
                            ground: field.Footprint, recipientFoot: foot));
                }
                if (!Lightning)
                {
                    effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, id, direction: forward, ground: field.Footprint));
                    return;
                }
                if (!GroundCadenceV4.InBudget(beat) ||
                    field.SectionAt(foot) != GroundCadenceV4.Section(beat)) return;
                var struck = state.Struck ??= new();
                struck.TryGetValue(id, out var last);
                if (!GroundCadenceV4.CanStrike(beat, last.Beat, last.Count)) return;
                struck[id] = (beat, last.Count + 1);
                float power = last.Count == 0 ? 3f : 2f;
                if (world.Local?.Wet(Vector2Int.FloorToInt(foot)) ?? WetSurface.Contains(World.world, GroundCoverageV4.At(foot))) power += 1f;
                Vector2 outward = (Vector2)foot - (Vector2)piece.Volume.Centre;
                if (piece.Volume.Round && outward.sqrMagnitude > .0001f) forward = outward.normalized;
                effect.Emit(new SpellEvent(SpellEventKind.Actor, foot, id, power, forward, ground: field.Footprint));
            }
        }

        /// <summary>共用脚点、敌我和离地检查。</summary>
        private bool TryReadFoot(Actor actor, WorldSpellCast world, CombatTargeting.CastEnemies enemies, out Vector3 foot)
        {
            foot = default;
            if (actor?.data == null || !actor.isAlive() || actor.isFlying()) return false;
            bool matches = friendly ? actor == world.Caster ||
                SkillTargetRelationResolver.IsFriendly(world.Caster, actor, world.AttackKingdom) : enemies.Matches(actor);
            if (!matches) return false;
            foot = SpatialActorPose.Foot(actor);
            return foot.z <= (style == GroundSurfaceStyle.Poison ? .06f : .28f) && world.Allows(foot);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        /// <summary>根据实际确认的效果在脚边画对应材质。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if ((style, result.Kind) is (GroundSurfaceStyle.Frost or GroundSurfaceStyle.Mud, SpellEventKind.StatusApplied) or
                (GroundSurfaceStyle.Spring, SpellEventKind.Healed))
                world.GroundSurface(style).NoteHit(result, world.Clock);
            if (style == GroundSurfaceStyle.Poison && result.Kind == SpellEventKind.StatusApplied &&
                world.Ground(frame.Seed) is { } field)
            {
                var piece = field.AtPiece(result.Point);
                if (piece != null) PoisonArt(world, frame.Seed, piece).Touch(result.Point,
                    ((Vector2)(result.Point - piece.Volume.Centre)).normalized, frame.Age);
            }
        }

        private void Paint(in SpellFrame frame, ISpellBrush brush, bool preparing)
        {
            if (brush is not WorldSpellBrush world || world.Ground(frame.Seed) is not { } field || field.Active.Count == 0)
                return;
            if (style == GroundSurfaceStyle.Poison)
            {
                if (field.Pieces == null) PaintPoison(world, frame, field);
                else foreach (var piece in field.Pieces) PaintPoison(world, frame, piece);
                return;
            }
            SpellInstance part = world.GroundPart(frame.Seed);
            float fade = preparing ? 1f : Mathf.Clamp01((1f - frame.Progress) * part.Duration / .24f);
            float opacity = preparing
                ? Mathf.Lerp(.12f, .26f, frame.Progress)
                : Mathf.Lerp(.65f, .91f, Mathf.Clamp01(frame.Age / .14f)) * fade;
            float ripple = preparing ? 0f : Mathf.Lerp(1f, .36f, Mathf.Repeat(frame.Age / part.Recipe.PulseInterval, 1f));
            int beat = Lightning && !preparing ? GroundCadenceV4.Beat(frame.Age) : -1;
            var surface = world.GroundSurface(style);
            if (field.Pieces == null) surface.AddArea(field, opacity, ripple, beat, frame, preparing);
            else foreach (var piece in field.Pieces) surface.AddArea(piece, opacity, ripple, beat, frame, preparing);
        }

        private static void PaintPoison(WorldSpellBrush brush, in SpellFrame frame, GroundCoverageV4.Field piece)
        {
            if (piece.Active.Count == 0) return;
            PoisonArt(brush, frame.Seed, piece).DrawPool(piece.Volume, frame.Age,
                Mathf.InverseLerp(.72f, 1f, frame.Progress), piece.HasCellAt);
        }

        private static VenomMistDrawing PoisonArt(WorldSpellBrush world, int index, GroundCoverageV4.Field piece) =>
            world.UseArt(index, root => new PoisonPictures(root, unchecked(world.Seed - index))).Get(piece);

        private sealed class PoisonPictures(Transform root, int seed) : IDisposable
        {
            private readonly Dictionary<GroundCoverageV4.Field, VenomMistDrawing> pictures = new();

            internal VenomMistDrawing Get(GroundCoverageV4.Field field)
            {
                if (pictures.TryGetValue(field, out var art)) return art;
                var area = field.Volume;
                art = new VenomMistDrawing(root, area.Centre, seed + pictures.Count,
                    Mathf.Max(area.Half.x, area.Half.y), default, 0f);
                pictures.Add(field, art);
                return art;
            }

            public void Dispose()
            {
                foreach (var picture in pictures.Values) picture.Dispose();
            }
        }
    }
}
