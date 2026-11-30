using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.EmberStar;

/// <summary>烬星有独立的蓄势、牵引和坍缩，仅通过共同入口提交战斗结果。</summary>
/// <param name="order">实际瞄准及已经含主位倍率的伤害资料。</param>
/// <param name="costScale">本次主位的费用倍率，独立施放使用一倍。</param>
/// <param name="fieldScale">牵引和爆开的地面尺度，收束的星核也会更早坍缩。</param>
/// <param name="appearance">巨相的最终高度和增长时长。</param>
internal sealed class EmberStarCast(ActiveAbilityTarget order, float costScale = 1f, float fieldScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    internal const float BlastRadius = 5.1f;
    /// <summary>开始牵引和支付的世界秒数。</summary>
    internal const float PullStart = .43f;
    internal const float PullRadius = 6.4f;
    /// <summary>牵引、坍缩扩张和余热的原有时间。</summary>
    internal const float ChargeTime = 1.40f, PullInterval = .07f, BurstSpread = .10f, HeatLifetime = 3.3f;
    /// <summary>地火和余热覆盖爆区的比例。</summary>
    internal const float HeatReach = .86f;
    /// <summary>余热初次作用的时间、两次作用的间隔和伤害倍率。</summary>
    internal const float HeatStart = .20f, HeatInterval = .46f, HeatStrength = .13f;
    private readonly float collapse = PullStart + ChargeTime * fieldScale;
    private readonly float blastRadius = BlastRadius * fieldScale;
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
    private float time, nextPull = PullStart, fadeAt, front, nextHeat = HeatStart;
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
        drawing = Own(new EmberStarDrawing(Root, centre, fieldScale, appearance));
        Report("烬星凝聚", centre, 0f, direction, kind: EffectEventKind.Preparing);
        ActorExtend.HealthLossConfirmed += OnHealthLost;
    }

    /// <summary>同一世界的施术者真实失血时，按原有时点打断这一发烬星。</summary>
    private void OnHealthLost(Actor actor, BaseSimObject attacker, int lost, Vector3? point)
    {
        if (!Ended && actor == Source && lost > 0 && SourceAlive && Map == World.world) Interrupt();
    }

    /// <summary>爆开前收掉凝火，并停止后续牵引。</summary>
    private void Interrupt()
    {
        if (interrupted || released) return;
        interrupted = true;
        fadeAt = time;
        Report("凝火中断", centre, time, direction, kind: EffectEventKind.Interrupted);
    }

    /// <summary>正常结束、取消和换世界时一并解除扣血监听。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        ActorExtend.HealthLossConfirmed -= OnHealthLost;
    }

    protected override void Advance(float elapsed)
    {
        if (scope?.IsValid() == false) { Cancel(); return; }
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
            if (time - fadeAt >= .38f) Cancel();
            return;
        }
        if (!released && time >= PullStart)
        {
            if (!paid)
            {
                paid = EmberStarSkills.Pay(Source.GetExtend(), costScale);
                if (!paid) { Interrupt(); return; }
                damage = PrepareFireDamage(Source, order.RuntimeData.ResolveEffectScale());
                Report("烬星开始牵引", centre, time, direction, kind: EffectEventKind.Active);
            }
            if (time >= collapse)
            {
                released = true;
                Report("烬星爆开", centre, time, direction, kind: EffectEventKind.Contact);
            }
            else if (time >= nextPull)
            {
                nextPull = time + PullInterval;
                EventSystemHub.Publish(new CombatGroundPull(sourceId, kingdom, namedTarget, centre, PullRadius * fieldScale,
                    Mathf.Lerp(2.5f, 6.2f, Progress), Mathf.Min(PullInterval, collapse - time), damage.AttackerPowerLevel,
                    CanPull, RememberPull));
            }
        }

        float burstAge = released ? time - collapse : -1f;
        if (released) Burn(burstAge);
        drawing.Draw(time, Progress, front, burstAge, -1f);
        if (released && burstAge >= HeatLifetime + .5f && pending == 0) Complete();
    }

    private float Progress => Mathf.InverseLerp(PullStart, collapse, time);
    private bool CanPull() => !cancelled && !interrupted && !released && SourceAlive && scope?.IsValid() != false;

    private void RememberPull(long id, Vector2 origin)
    {
        if (!pullOrigins.ContainsKey(id)) pullOrigins.Add(id, origin);
    }

    private void Burn(float age)
    {
        var enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, namedTarget);
        if (front < blastRadius)
        {
            front = BlastFront(blastRadius, age);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, front, enemies))
            {
                if (actor.position_height > 1.4f || !hit.Add(actor.id)) continue;
                float relative = Vector2.Distance(actor.current_position, centre) / blastRadius;
                Strike(actor, BlastStrength(relative), blast: true);
            }
            float at = time;
            EventSystemHub.Publish(new CombatIgnition(sourceId, kingdom, centre, new CombatFootprint(direction, 1f),
                front * HeatReach, 0f, scope, combustion, null,
                count => Report("地块起火", centre, at, direction, kind: EffectEventKind.WorldResult, strength: count)));
        }
        if (age < nextHeat || age >= HeatLifetime) return;
        nextHeat = age + HeatInterval;
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, blastRadius * HeatReach, enemies))
        {
            if (actor.position_height > .25f || actor.current_tile?.Type.liquid != false) continue;
            Strike(actor, HeatStrength);
        }
    }

    /// <summary>按施法者的精通和本次倍率确定烬星的火伤。</summary>
    /// <param name="caster">烬星实际归属的人物。</param>
    /// <param name="scale">本次施放的效果倍率。</param>
    /// <param name="origin">主伤害或接续伤害。</param>
    internal static GetHitEvent PrepareFireDamage(Actor caster, float scale, DamageOrigin origin = DamageOrigin.Primary) =>
        CombatDamageEffects.PrepareDamage(caster, 62f * scale, ElementComposition.Static.Fire,
            damageOrigin: origin, attackType: AttackType.Fire);

    /// <summary>按坍缩经过的时间计算实际爆开的外沿。</summary>
    /// <param name="radius">完全展开后的半径。</param>
    /// <param name="age">坍缩以来的世界秒数。</param>
    internal static float BlastFront(float radius, float age) =>
        radius * Mathf.Clamp(age / BurstSpread, .13f, 1f);

    /// <summary>离暗核越远，坍缩伤害越轻。</summary>
    /// <param name="relativeDistance">目标距离占爆区半径的比例。</param>
    internal static float BlastStrength(float relativeDistance) => Mathf.Lerp(.90f, .48f, relativeDistance);

    private void Strike(Actor actor, float scale, bool blast = false)
    {
        long id = actor.id;
        Vector3 location = actor.current_position;
        float height = actor.position_height;
        float at = time;
        if (CombatDamageEffects.QueueContact(damage, id, location, scale, result =>
            {
                pending--;
                if (result.SettledCount > 0)
                    Report("实际受击", location, at, direction, id, result.HealthLost, result.ShieldAbsorbed, EffectEventKind.Damage);
                if (blast && result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, location, direction, id, result.HealthLost, height: height);
            })) pending++;
    }
}
