using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>按已经显形的阵位向交手者提供观察机会。只读取当前运动和预警，不推进法体。</summary>
internal sealed partial class WorldSpellCast
{
    /// <summary>同一次施放只保留最近一段威胁，分波需重新观察。</summary>
    private CombatExchange warning;
    /// <summary>由原施放局部时间节流，避免逐帧反复观察同一阵列。</summary>
    private float nextLook;

    /// <summary>落点预告采用实际半径，运动中的法体只向前外推一小段。</summary>
    private void ObserveAttack(float at)
    {
        if (Local != null || externalOpen || reflectionCount != 0 || at < nextLook || !SourceAlive) return;
        double now = Map.getCurWorldTime();
        if (warning != null)
        {
            if (now < warning.Until) return;
            FinishWarning(true);
        }
        nextLook = at + .075f;
        Actor observer = order.Object as Actor ?? caster.attack_target as Actor;
        if (observer == null || observer.data == null || observer == caster || !observer.isAlive() ||
            !new CombatTargeting.CastEnemies(caster.id, AttackKingdom ?? caster.kingdom).Matches(observer) ||
            !CombatWorldService.CanReact(observer, caster, now)) return;
        Vector2 foot = observer.current_position;
        var target = ActorHitBoundary.Create(SpatialActorPose.Foot(observer), SpatialActorPose.Height(observer), Vector3.zero);
        float nearest = .76f;
        CombatExchangePath path = default;
        Vector2 direction = default;
        SpellInstance chosen = null;
        foreach (var part in runner.Parts)
        {
            if (!part.Started || part.Ended || part.InTransit || part.HasTouched(observer.id) || part.Recipe.SelfTarget) continue;
            var frame = part.Frame;
            float lead;
            CombatExchangePath arc;
            Vector2 heading = frame.Forward;
            if (!part.Released && part.Step.Shape is ISpellOverheadStrike or GroundAreaV4.AreaShape { Friendly: false })
            {
                lead = part.Step.Start + part.PausedSeconds - at;
                Vector3 site = part.Step.Aim;
                site.z = observer.position_height + .12f;
                float radius = Mathf.Max(part.Volume.Half.x, part.Volume.Half.y);
                arc = new CombatExchangePath(target, site, site, site, radius);
                heading = (foot - caster.current_position).normalized;
            }
            else if (part.Step.Shape is ISpellSweepWarning sweep &&
                     sweep.TryRead(this, part, foot, out var from, out var to, out lead, out float width))
            {
                arc = new CombatExchangePath(target, from, from, to, width);
                heading = (to - from).normalized;
            }
            else if (part.Released && part.Step.Shape is not IWorldSpellBody &&
                     (part.Queries & SpellEventKind.Actor) != 0 && frame.Velocity.sqrMagnitude > .01f)
            {
                Vector3 speed = frame.Velocity;
                Vector3 centre = part.Volume.Centre;
                lead = Vector3.Dot((target.A + target.B) * .5f - centre, speed) / speed.sqrMagnitude;
                if (lead <= .04f || lead >= nearest || lead > part.Duration - frame.Age + .02f) continue;
                Vector3 end = centre + speed * lead;
                arc = new CombatExchangePath(target, centre, centre, end, Mathf.Max(part.Volume.Half.x, part.Volume.Half.z));
                if (((Vector2)speed).sqrMagnitude > .01f) heading = ((Vector2)speed).normalized;
            }
            else continue;
            if (lead <= .04f || lead >= nearest || !arc.Contains(foot)) continue;
            chosen = part;
            nearest = lead;
            path = arc;
            direction = heading;
        }
        if (chosen == null || !CombatWorldService.CanObserveExchange(observer, caster)) return;
        warning = new CombatExchange(Id, chosen.Step.Index, caster, observer, direction, now + nearest,
            now + nearest + .09d, path) { IndependentAttack = true };
        CombatWorldService.ObserveExchange(warning, now);
    }

    /// <summary>接触、拦截或中断都会取消基于躲开的回手。</summary>
    private void ConfirmWarning(SpellInstance part, in SpellEvent result)
    {
        if (warning == null) return;
        if (result.Target == warning.ObserverId && result.Kind is SpellEventKind.Actor or SpellEventKind.Damage)
            warning.Result |= CombatExchangeResult.TargetContact;
        if (warning.Stage != part.Step.Index) return;
        if (result.Kind is SpellEventKind.Blocked or SpellEventKind.Intercepted or SpellEventKind.Obstacle)
            warning.Result |= CombatExchangeResult.Blocked;
        if (result.Kind == SpellEventKind.Interrupted) warning.Result |= CombatExchangeResult.Interrupted;
    }

    /// <summary>到达预计交锋时点后再核对原路径、真实碰撞和脚点。撤销不产生回手机会。</summary>
    private void FinishWarning(bool completed)
    {
        if (warning == null) return;
        double now = Map.getCurWorldTime();
        if (!completed || now + .02d < warning.ActiveFrom && (warning.Result & CombatExchangeResult.TargetContact) == 0) warning.Result |= CombatExchangeResult.Interrupted;
        CombatWorldService.CloseExchange(warning, now, now + .48d);
        warning = null;
    }
}

/// <summary>持续扫掠由原攻击形态提供已经亮出的下一段。</summary>
internal interface ISpellSweepWarning
{
    /// <summary>以实际轴心、遮挡和扫速给出到达目标方向的时刻。</summary>
    bool TryRead(WorldSpellCast cast, SpellInstance part, Vector2 foot, out Vector3 from,
        out Vector3 to, out float lead, out float width);
}
