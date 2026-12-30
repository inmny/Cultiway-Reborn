using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Components;
using System.Collections.Generic;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>器身在独立格网中的实际运动与接触。演武提供替身，洞天借用原件与在场人物。</summary>
internal sealed partial class ArtifactBattle : IDisposable
{
    private readonly ArtifactAbilityAsset asset;
    private readonly ArtifactFlightGeometry geometry;
    private const float ArrayBladeHeight = 2.4f, VolleyBladeHeight = 2.1f, SingleBladeHeight = 3.75f;
    private SubWorldCombat.Fighter holder, opponent;
    private readonly ArtifactProjection[] projections;
    private readonly ArtifactAbilityInstance ability;
    private readonly LocalSpellModels model = new();
    private readonly PixelWorldCanvas ground, air;
    private readonly ArtifactAreaDrawing.Area field;
    private readonly float radius, speed, shield, damage, impact, interval, lifetime;
    private readonly Transform root;
    private readonly int rows;
    private readonly List<WorldSpellCast> shots = new();
    private readonly int count;
    private readonly float fanAngle;
    private readonly bool chime, cleanse, array, pearl, projectile;
    private Vector3 start = new(27, 32, 0);
    private Vector3 target = new(35, 32, 0);
    private ArtifactSwordArrayExecutionState formationState;
    private ArtifactSpatialAttackMotion pursuit;
    private Rotation rotation;
    private readonly ArtifactBladePassage[] passages;
    private readonly SpellSwarm formation;
    private readonly Vector3[] blades;
    private readonly float[] departure;
    private readonly bool[] arrived;
    private readonly float ringRadius;
    private bool Volley => Flight && count > 1;
    internal bool CanBlock => Flight || array || projectile;
    private Vector3 centre, position, contact;
    private float pulse, next, end, feedback;
    private int launched;
    private bool returning, activated;
    internal bool Flight => speed > 0f;
    internal bool Protects => shield > 0f;
    internal bool Finished { get; private set; }
    internal float Preparation { get; }
    internal LocalSpellModels Model => model;
    internal bool Ready { get; }

    internal static SpellRecipe Follow(Actor owner, SpellDamageFrequency frequency)
    {
        if (owner?.data == null || owner.isRekt()) return null;
        foreach (var skill in ArtifactSpellFollow.Candidates(owner.GetExtend()))
        {
            var id = skill.GetComponent<SpecializedActiveAbility>().EntryId;
            if (!SpellV4Catalog.TryGet(id, out var definition) || !ArtifactSpellFollow.AcceptsRole(SpellEventKind.Damage, definition.Role)) continue;
            var rule = SpellV4Catalog.ResultFollow(id, SpellEventKind.Damage);
            if (rule != null) return ExternalSpellFollow.Build(SpellEventKind.Damage, rule, frequency: frequency);
        }
        return null;
    }

    internal ArtifactBattle(Transform root, ArtifactAppearance appearance, ArtifactAbilityInstance instance, SubWorldCombat space = null)
    {
        this.root = root;
        context = new ArtifactAbilityExecutionContext(default, this);
        ability = instance;
        asset = Libraries.Manager.ArtifactAbilityLibrary.get(instance.ability_id);
        if (asset?.active_use == null) return;
        speed = Value("flight_speed");
        impact = Value("impact_delay");
        chime = asset.active_use.Cadence != null;
        cleanse = asset.active_use.Purifies;
        array = asset.active_use.Formation != null;
        projections = asset.active_use.Projection?.Invoke(instance);
        projectile = projections is { Length: > 0 };
        pearl = projections is { Length: > 1 };
        fanAngle = Value("cone_angle");
        radius = fanAngle > 0 ? Value("attack_range") : Value("effect_radius", Value("field_radius"));
        shield = Value(ArtifactAbilities.ShieldCapacity);
        damage = SkillContext.DefaultStrength * Value("damage_multiplier");
        interval = asset.lifecycle.tick_interval > 0f ? asset.lifecycle.tick_interval : 1f;
        count = projections?.Length ?? 1;
        if ((array || Flight) && !ArtifactAppearanceRenderer.TryGetBladeGeometry(appearance, out geometry)) return;
        if (Flight)
        {
            count = ArtifactAbilities.FlightOpeningCount(instance);
            if (count > 1)
            {
                blades = new Vector3[count];
                departure = new float[count];
                arrived = new bool[count];
                ringRadius = SpellRingFormation.Radius(count, 2.25f, 1.45f * 1.08f);
                formation = ArtifactAbilities.FlightFormation(instance);
                for (int i = 0; i < count; i++)
                    departure[i] = SpellRingFormation.FirstRelease + formation.Delay(i) * .001f;
            }
        }
        if (chime)
        {
            var cadence = asset.active_use.Cadence(instance);
            count = cadence.Count;
            interval = cadence.Interval;
        }
        if (array)
        {
            formation = asset.active_use.Formation(instance);
            count = formation.Count;
            blades = new Vector3[count];
            passages = new ArtifactBladePassage[count];
            arrived = new bool[count];
            ringRadius = ArtifactSwordArrayExecution.ResolveRingRadius(1, count);
        }
        lifetime = Max(.48f, Value("effect_duration", Value("field_duration", .6f)));
        if (chime || pearl) lifetime = Max(lifetime, (count - 1) * interval + .8f);
        Preparation = array ? .15f + formation.Shift * .001f : Volley ? SpellRingFormation.FirstRelease : impact > 0 ? impact : asset.area_body?.Motion?.ReadyTime ?? .38f;
        var anchor = asset.area_body?.Outlet ?? (Flight ? ArtifactBodyAnchorRef.ForwardTip : ArtifactBodyAnchorRef.Center);
        if (!model.Load(appearance, anchor)) return;
        if (!array && asset.area_look is { } look && radius > 0 && !Protects)
            field = ArtifactAreaDrawing.LocalArea(asset, look, radius);
        int columns = space?.Grid.Width ?? 64;
        rows = space?.Grid.Height ?? 64;
        Vector2 middle = new(columns * .5f, rows * .5f);
        ground = new PixelWorldCanvas(root, "法器地纹", RenderSortingLayerNames.Objects_4, -102, columns * 16, rows * 16, 16);
        air = new PixelWorldCanvas(root, "法器辉光", RenderSortingLayerNames.EffectsTop_5, 8, columns * 16, rows * 16, 16, spatial: true);
        ground.Place(middle, false);
        air.Place(middle, false);
        Ready = true;
    }

    private float Value(string key, float fallback = 0)
    {
        foreach (var value in ability.parameters ?? [])
            if (value.key == key) return value.kind == ArtifactAbilityValueKind.Integer ? value.integer : value.number;
        return fallback;
    }

    internal Rect Start(SubWorldCombat scene, bool personal, BattleOrder order = null)
    {
        EndBindings();
        this.scene = scene;
        began = scene.Time;
        if (order != null)
        {
            start = order.Source.Foot;
            target = order.Target.Foot;
            forward = ((Vector2)(target - start)).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector2.right;
        }
        state = new ArtifactAbilityRuntimeEntry { instance_id = ability.instance_id,
            values = ArtifactAbilityValues.Clone(ability.initial_state), activity_started_at = began };
        waves.Clear();
        sequence = null;
        absorption = null;
        activated = returning = Finished = false;
        launched = 0;
        next = Preparation;
        end = Preparation + lifetime;
        feedback = pulse = -10;
        position = start + Vector3.forward * .82f;
        if (Flight)
        {
            float initial = speed * ArtifactSpatialAttackExecution.BaseSpeedMultiplier;
            pursuit = new ArtifactSpatialAttackMotion
            {
                geometry = geometry, direction = forward, speed = initial,
                current_speed = initial * ArtifactSpatialAttackExecution.LaunchSpeedRatio,
                turn_rate = Value("turn_rate") * ArtifactSpatialAttackExecution.TurnRateMultiplier
            };
            rotation = default;
        }
        bool self = asset.active_use.target_mode == ActiveAbilityTargetMode.Self || fanAngle > 0 || projectile;
        if (order == null && self && radius > 0) target = start + Vector3.right * Min(radius * .68f, 7f);
        if (Volley)
        {
            Array.Clear(arrived, 0, arrived.Length);
            for (int i = 0; i < count; i++) blades[i] = position;
            end = departure[count - 1] + (8f + ringRadius) / speed;
        }
        if (array)
        {
            if (order == null) target = start + Vector3.right * Min(5.5f, ringRadius * .7f);
            var slots = new ArtifactSwordArrayBladeState[count];
            Array.Clear(passages, 0, count);
            for (int i = 0; i < count; i++)
            {
                blades[i] = position;
                slots[i] = new ArtifactSwordArrayBladeState { slot_index = i, position = position, phase_origin = position };
            }
            formationState = ArtifactSwordArrayExecution.Begin(slots, (float)began, lifetime, formation, ringRadius, ArrayBladeHeight);
            end = formationState.duration - formationState.collapse_duration;
        }
        centre = Protects || self || array ? start : target;
        state.activity_position = centre;
        holder = order?.Source ?? scene.Add(start, true);
        var enemy = opponent = order?.Target ?? scene.Add(target, cleanse, maximum: Max(120, CeilToInt(damage * 2f)));
        if (order == null && cleanse) enemy.Apply("poison", 0, 30);
        if (field != null && asset.lifecycle.tick_interval > 0f) next = Max(next, interval);
        if (personal) enemy.Shield = 35;
        if (order == null && asset.area_look is ArtifactAreaLook.Banner or ArtifactAreaLook.Canopy) scene.Add(centre + Vector3.up * Min(1.75f, radius * .6f), true);
        float span = Clamp(radius * 2.55f + 2, 15f, 35f);
        if (array) span = Max(span, ringRadius * 2.55f + 3f);
        if (Volley) span = Max(span, ringRadius + target.x - start.x + 4f);
        Vector2 size = new(span, span / 1.2f);
        if (Volley)
        {
            Vector2 middle = new((start.x - ringRadius + target.x) * .5f, 32.7f);
            return new Rect(middle - size * .5f, size);
        }
        return new Rect(new Vector2(radius > 3 ? centre.x : 31, 32f + span * .075f) - size * .5f, size);
    }

    internal void Step(SubWorldCombat scene, Action<SpellEvent> report)
    {
        if (disposed || Finished) return;
        float time = (float)(scene.Time - began);
        receive = report;
        if (Protects || chime || array || asset.active_use.target_mode == ActiveAbilityTargetMode.Self) centre = holder.Foot;
        if (sustained != null && !holder.Has(sustained, Time)) Interrupt();
        if (activated && time >= end && (sustained != null || spirits.Count > 0)) EndBindings();
        if (Protects && activated && time >= end && holder.OnAbsorb == absorption)
        {
            holder.Shield = 0;
            holder.OnAbsorb = null;
            absorption = null;
        }
        if (Flight && !returning && opponent.Alive) target = opponent.Foot;
        if (!activated && asset.active_use.target_mode == ActiveAbilityTargetMode.Object && !scene.Owns(opponent))
        {
            Finished = true;
            return;
        }
        if (time >= Preparation && !activated)
        {
            float cost = borrowed == null ? Value("activation_cost") : 0;
            if (holder.Resource < cost) { Finished = true; return; }
            holder.Resource -= cost;
            activated = true;
            scene.Released++;
        }
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            if (!shots[i].Settled) continue;
            shots[i].Cancel();
            shots.RemoveAt(i);
        }
        if (Volley) StepVolley(scene, time, report);
        else if (array) StepBlades(scene, time, report);
        else if (projectile && launched < count && time >= next)
        {
            Vector3 source = BodyPose(time, false);
            for (; launched < count; launched++)
            {
                var shot = projections[launched].Cast(scene, holder, opponent, root, source);
                if (shot == null) continue;
                shot.OnPrimaryResult = (result, _) => { if (ArtifactSpellFollow.Accepts(result)) report(result); };
                shots.Add(shot);
            }
        }
        else if (Flight && !returning && time >= Preparation)
        {
            var old = position;
            var current = new Position { value = position };
            ArtifactSpatialAttackExecution.Pursue(ref pursuit, ref current, ref rotation, target,
                target.z + opponent.Height * .49f, scene.Clock.Profile.fixed_step);
            position = current.value;
            forward = pursuit.direction;
            SceneFlight.Sweep(scene, holder, old, position, .13f, damage, 0, (victim, point) =>
            {
                if (disposed || !scene.Owns(holder)) return;
                position = point;
                if (victim != null) BladeHit(scene, report, time, victim, point);
                else Flash(point, time);
                returning = true;
                end = time;
            }, geometry, SingleBladeHeight, 1.05f);
            if (!opponent.Alive || time > Preparation + 3f ||
                Vector2.Distance(holder.Foot, position) > Value("attack_range")) returning = true;
            if (returning) end = time;
        }
        else if (!Flight && !projectile && time >= next && next < end)
        {
            bool upkeep = asset.lifecycle.tick_requires_activity && borrowed != null &&
                asset.lifecycle.ResolveMaintenanceCost != null;
            if ((upkeep && !ArtifactAbilityLifecycle.PayMaintenance(asset.lifecycle, context, ability)) || !Release())
            {
                EndBindings();
                Finished = true;
                return;
            }
            pulse = time;
            launched++;
            bool repeat = chime ? launched < count : !Protects && asset.lifecycle.tick_interval > 0 && impact == 0;
            next = repeat ? next + interval : end;
        }
        AdvanceWaves(time);
        Finished = shots.Count == 0 && waves.Count == 0 && (!Flight || returning) && time >= end + .5f;
    }

    /// <summary>刃面只上报实伤、挡实和触点，区域法器走原能力声明。</summary>
    private void BladeHit(SubWorldCombat scene, Action<SpellEvent> report, float time, SubWorldCombat.Fighter victim, Vector3 point)
    {
        var receipt = WorldSpellCast.ResolveLocal(scene, victim, damage * context.effect_scale,
            ElementComposition.Static.Iron, holder.Power, point, holder);
        Vector2 direction = ((Vector2)(point - holder.Foot)).normalized;
        var touch = new SpellEvent(SpellEventKind.Actor, point, victim.Id, direction: direction);
        var result = WorldSpellEffects.DamageResult(touch, direction, receipt, victim.Foot);
        if (result.Kind != SpellEventKind.None) report?.Invoke(result);
        Flash(point, time);
    }

    private void Flash(Vector3 point, float time)
    {
        contact = point;
        feedback = time;
    }

    private Vector3 BodyPose(float now, bool draw)
    {
        float release = now - Preparation;
        float rise = SmoothStep(0, 1, now / Preparation);
        float recall = SmoothStep(0, 1, (now - end) / .48f);
        var profile = asset.area_body;
        var pose = profile?.Motion?.Sample(now, pulse < 0 ? release : now - pulse);
        float angle = pose?.Angle.z ?? (Flight ? (Atan2(forward.y, forward.x) * Rad2Deg - 90f) * rise : 0);
        if (chime) angle = Sin(now * PI / interval) * 24;
        if (fanAngle > 0) angle = Lerp(-62, 33, rise);
        float height = Lerp(profile?.OpeningHeight ?? 4, profile?.HeldHeight ?? SingleBladeHeight, rise);
        if (radius > 3) height = Max(height, Min(10, radius * .95f));
        var body = centre + Vector3.forward * (.55f * height + (pose?.Height ?? 0));
        if (array) body = holder.Foot + Vector3.forward * 2.2f;
        if (Flight) body = position - (Vector3)forward * 1.05f + Vector3.forward * (1 - rise);
        if (impact > 0) body = centre + Vector3.forward * (height * .38f + ArtifactAbilities.FallHeight(Clamp01(now / impact)) * 1.75f);
        body = Vector3.Lerp(body, start + Vector3.forward * 1.6f, recall);
        return model.Place(body, height * (1 - recall * .75f), angle, (1 - recall) * Clamp01(now * 9), draw ? ground : null, Flight);
    }

    /// <summary>普通飞剑的预备阵沿用成品份数、逐发间隔和齐发选择，各剑共用一场接续额度。</summary>
    private void StepVolley(SubWorldCombat scene, float now, Action<SpellEvent> report)
    {
        if (returning) return;
        bool moving = false;
        for (int i = 0; i < count; i++)
        {
            if (arrived[i]) continue;
            if (now < departure[i])
            {
                blades[i] = formation.Sample(position, position, forward, i, now, ringRadius).Position;
                moving = true;
                continue;
            }
            Vector3 from = blades[i];
            Vector3 aim = target + Vector3.forward * .72f;
            Vector3 to = Vector3.MoveTowards(from, aim, speed * scene.Clock.Profile.fixed_step);
            int member = i;
            SceneFlight.Sweep(scene, holder, from, to, .13f, damage, member, (victim, hit) =>
            {
                if (disposed || !scene.Owns(holder)) return;
                if (victim != null) BladeHit(scene, report, now, victim, hit);
                else Flash(hit, now);
                blades[member] = hit;
                arrived[member] = true;
            }, geometry, VolleyBladeHeight);
            if (to == aim) arrived[i] = true;
            else moving = true;
            blades[i] = to;
        }
        if (moving) return;
        returning = true;
        end = now;
    }

    private void StepBlades(SubWorldCombat scene, float now, Action<SpellEvent> report)
    {
        if (now >= end) return;
        ArtifactSwordArrayExecution.AdvanceFormation(scene, holder, ref formationState, passages, 1f);
        for (int i = 0; i < count; i++)
        {
            var slot = formationState.blades[i];
            Vector3 before = blades[i];
            blades[i] = slot.position;
            if (slot.phase != ArtifactSwordArrayBladePhase.Traversing)
            {
                arrived[i] = false;
                continue;
            }
            if (arrived[i]) continue;
            int member = i;
            SceneFlight.Sweep(scene, holder, before, slot.position, formationState.blade_size * .1f, damage, member, (victim, hit) =>
            {
                if (disposed || !scene.Owns(holder)) return;
                arrived[member] = true;
                if (victim != null) BladeHit(scene, report, now, victim, hit);
                else
                {
                    Flash(hit, now);
                    passages[member] = ArtifactSpatialAttackExecution.Returning(hit, holder.Foot, passages[member].Direction, (float)scene.Time);
                    blades[member] = hit;
                }
            }, geometry, ArrayBladeHeight);
        }
    }

    internal void ResetShots()
    {
        foreach (var shot in shots) shot.Cancel();
        shots.Clear();
    }

    internal void Draw(SubWorldCombat scene)
    {
        float now = (float)(scene.Time - began);
        ground.Clear();
        air.Clear();
        model.Begin();
        if (!Finished)
        {
            float release = now - Preparation;
            float recall = SmoothStep(0, 1, (now - end) / .48f);
            Vector3 anchor = BodyPose(now, !Volley);
            if (Volley)
            {
                for (int i = 0; i < count; i++)
                {
                    if (arrived[i] && i != 0) continue;
                    Vector3 blade = blades[i];
                    Vector2 heading = (Vector2)(target - blade);
                    float angle = Atan2(heading.y, heading.x) * Rad2Deg - 90;
                    model.Place(Vector3.Lerp(blade, position, recall), VolleyBladeHeight, angle, 1 - recall, ground, blade: true);
                    if (now >= departure[i] && !arrived[i])
                    {
                        var last = blade - (Vector3)heading.normalized * 1.65f;
                        air.Bind(WorldPlane.Along(blade, last, WorldSpellBrush.HeightProjection));
                        air.Bar(Pixel(blade), Pixel(last), 1.2f, "#9cf8ff", .74f);
                    }
                }
            }
            if (array)
                for (int i = 0; i < count; i++)
                {
                    Vector2 heading = passages[i].Duration > 0f ? passages[i].Direction : (Vector2)(start - blades[i]);
                    model.Place(Vector3.Lerp(blades[i], start, recall), ArrayBladeHeight, Atan2(heading.y, heading.x) * Rad2Deg - 90f, 1 - recall, ground, blade: true);
                }
            foreach (var wave in waves)
            {
                var sector = wave.Sector;
                float reach = sector.FrontAtAge(wave.Age);
                if (reach <= 0) continue;
                float opacity = 1f - Clamp01((wave.Age - sector.FrontEnd) / sector.Tail);
                Glow(sector.Mouth, reach, opacity, wave.Material.Edge, true, sector);
            }
            if (field != null)
            {
                // 把原画师的像素原点换到本场画布，主地图画布保持独立。
                var origin = ArtifactCombatDrawing.Pixel(Vector3.zero) / ArtifactCombatDrawing.Density;
                Vector3 shift = new(-origin.x, origin.y - rows, 0);
                field.DrawLocal(ground, air, centre + shift, anchor + shift, now, Preparation, pulse, end);
            }
            if (Protects && release >= 0 && holder.Shield > 0)
                Glow(holder.Foot + Vector3.forward * .8f, 1.45f * SmoothStep(0, 1, release * 6), 1 - recall, "#ffdc78");
            if (impact > 0 && release >= 0) Glow(centre, radius * Sqrt(Clamp01(release * 2.5f)), Clamp01(1 - release * 2.5f), "#e9b05c", true);
            if (Flight && !Volley && release > 0)
            {
                var tail = position - (Vector3)forward * Min(3, Vector2.Distance(start, position));
                air.Bind(WorldPlane.Along(position, tail, WorldSpellBrush.HeightProjection));
                air.Bar(Pixel(position), Pixel(tail), 2, "#9cf8ff", .68f * (1 - recall));
            }
            if (now - feedback < .32f) Glow(contact, .18f + (now - feedback) * 2.5f, 1 - (now - feedback) / .32f, "#fff8b6");
        }
        if (borrowed != null) air.Figures = model.Draws;
        ground.Publish();
        air.Publish();
    }

    private Vector2 Pixel(Vector3 p) => new(p.x * 16, (rows - p.y - p.z * WorldSpellBrush.HeightProjection) * 16);

    private void Glow(Vector3 point, float radius, float alpha, string color, bool floor = false, ArtifactAreaSector sector = null)
    {
        var canvas = floor ? ground : air;
        canvas.Bind(WorldPlane.Upright(point.y));
        var center = Pixel(point);
        float size = radius * 16;
        if (fanAngle <= 0 && sector == null) canvas.Disc(center, size, size, color, .14f * alpha);
        float spread = floor && fanAngle > 0 ? fanAngle * Deg2Rad : 2 * PI;
        float baseAngle = -Atan2(forward.y, forward.x);
        Vector2 last = center + new Vector2(Cos(baseAngle - spread / 2), Sin(baseAngle - spread / 2)) * size;
        for (int i = 1; i <= 48; i++)
        {
            float angle = baseAngle + spread * (i / 48f - .5f);
            Vector2 edge = center + new Vector2(Cos(angle), Sin(angle)) * size;
            if (sector == null || sector.Coverage.CanReachFront((Vector2)point + new Vector2(Cos(angle), -Sin(angle)) * radius))
                canvas.Bar(last, edge, 1.2f, color, alpha * (.7f + .3f * Cos(angle * 4)));
            last = edge;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        EndBindings();
        if (holder != null) holder.Leaving -= Dispose;
        if (absorption != null && holder?.OnAbsorb == absorption)
        {
            holder.OnAbsorb = null;
            holder.Shield = 0;
        }
        borrowed?.Dispose();
        if (Finished) context.Follow?.Finish();
        else context.Follow?.Cancel();
        ResetShots();
        ground?.Dispose();
        air?.Dispose();
    }
}
