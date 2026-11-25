using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.EmberStar;

/// <summary>烬星有独立的蓄势、牵引和坍缩，仅通过共同入口提交战斗结果。</summary>
internal sealed class EmberStarCast(ActiveAbilityTarget order) : PixelWorldCast
{
    internal const float BlastRadius = 5.1f;
    private const float PullStart = .43f, Collapse = 1.83f, PullInterval = .07f, HeatLifetime = 3.3f;
    private readonly Dictionary<long, Vector2> pullOrigins = new();
    private readonly HashSet<long> recordedPulls = new();
    private readonly HashSet<long> hit = new();
    private readonly CombustionHistory combustion = new();
    private Vector2 centre, direction;
    private long sourceId, namedTarget;
    private Kingdom kingdom;
    private ConstructionWorldScope scope;
    private GetHitEvent damage;
    private EmberStarDrawing drawing;
    private float time, nextPull = PullStart, fadeAt, front, nextHeat = .20f;
    private int pending;
    private bool paid, released, interrupted, cancelled;

    protected override bool SurvivesSource => released || pending != 0;

    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - Source.current_position).normalized;
        sourceId = Source.id;
        scope = order.WorldScope;
        namedTarget = order.Object?.getID() ?? 0L;
        kingdom = input.Opponents ?? Source.kingdom;
        drawing = Own(new EmberStarDrawing(Root, centre));
        Report("烬星凝聚", centre, 0f, direction, kind: EffectEventKind.Preparing);
    }

    internal void Interrupt()
    {
        if (interrupted || released) return;
        interrupted = true;
        fadeAt = time;
        Report("凝火中断", centre, time, direction, kind: EffectEventKind.Interrupted);
    }

    protected override void OnCancel() => cancelled = true;

    protected override void Advance(float elapsed)
    {
        if (scope?.IsValid() == false) { Complete(); return; }
        if (elapsed <= time) return;
        time = elapsed;
        foreach (var pair in pullOrigins)
        {
            if (recordedPulls.Contains(pair.Key)) continue;
            Actor actor = Map.units.get(pair.Key);
            if (actor?.isAlive() != true ||
                (actor.current_position - centre).sqrMagnitude >= (pair.Value - centre).sqrMagnitude - .02f) continue;
            recordedPulls.Add(pair.Key);
            Report("烬星牵引", actor.current_position, time, direction, pair.Key);
        }
        if (interrupted)
        {
            drawing.Draw(time, 0f, 0f, -1f, time - fadeAt);
            if (time - fadeAt >= .38f) Complete();
            return;
        }
        if (!released && time >= PullStart)
        {
            if (!paid)
            {
                paid = EmberStarSkills.Pay(Source.GetExtend());
                if (!paid) { Interrupt(); return; }
                damage = CombatDamageEffects.PrepareDamage(Source, 62f * order.RuntimeData.ResolveEffectScale(),
                    ElementComposition.Static.Fire, attackType: AttackType.Fire);
                Report("烬星开始牵引", centre, time, direction, kind: EffectEventKind.Active);
            }
            if (time >= Collapse)
            {
                released = true;
                Report("烬星爆开", centre, time, direction, kind: EffectEventKind.Contact);
            }
            else if (time >= nextPull)
            {
                nextPull = time + PullInterval;
                EventSystemHub.Publish(new CombatGroundPull(sourceId, kingdom, namedTarget, centre, 6.4f,
                    Mathf.Lerp(2.5f, 6.2f, Progress), Mathf.Min(PullInterval, Collapse - time), damage.AttackerPowerLevel,
                    CanPull, RememberPull));
            }
        }

        float burstAge = released ? time - Collapse : -1f;
        if (released) Burn(burstAge);
        drawing.Draw(time, Progress, front, burstAge, -1f);
        if (released && burstAge >= HeatLifetime + .5f && pending == 0) Complete();
    }

    private float Progress => Mathf.InverseLerp(PullStart, Collapse, time);
    private bool CanPull() => !cancelled && !interrupted && !released && SourceAlive && scope?.IsValid() != false;

    private void RememberPull(long id, Vector2 origin)
    {
        if (!pullOrigins.ContainsKey(id)) pullOrigins.Add(id, origin);
    }

    private void Burn(float age)
    {
        var enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, namedTarget);
        if (front < BlastRadius)
        {
            front = Mathf.Min(BlastRadius, BlastRadius * Mathf.Max(.13f, age / .10f));
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, front, enemies))
            {
                if (actor.position_height > 1.4f || !hit.Add(actor.id)) continue;
                float relative = Vector2.Distance(actor.current_position, centre) / BlastRadius;
                Strike(actor, Mathf.Lerp(.90f, .48f, relative));
            }
            float at = time;
            EventSystemHub.Publish(new CombatIgnition(sourceId, kingdom, centre, new CombatFootprint(direction, 1f),
                front * .86f, 0f, scope, combustion, null,
                count => Report("地块起火", centre, at, direction, kind: EffectEventKind.WorldResult, strength: count)));
        }
        if (age < nextHeat || age >= HeatLifetime) return;
        nextHeat = age + .46f;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, BlastRadius * .86f, enemies))
        {
            if (actor.position_height > .25f || actor.current_tile?.Type.liquid != false) continue;
            Strike(actor, .13f);
        }
    }

    private void Strike(Actor actor, float scale)
    {
        long id = actor.id;
        Vector3 location = actor.current_position;
        float at = time;
        if (CombatDamageEffects.QueueContact(damage, id, location, scale, result =>
            {
                pending--;
                if (result.SettledCount > 0)
                    Report("实际受击", location, at, direction, id, result.HealthLost, result.ShieldAbsorbed, EffectEventKind.Damage);
            })) pending++;
    }
}
