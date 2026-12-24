using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>已成形的待发法体。修士和器物共用实际位置、余力及挡点。</summary>
internal sealed class PreparedProjectileGuard(Actor owner, Kingdom side, float capacity,
    Action<Vector3, Vector3, float> onHit) : IDisposable
{
    private static readonly List<PreparedProjectileGuard> active = new();
    internal static bool HasActive => active.Count != 0 || Crafting.InscribedDevices.Wards.Count > 0;
    private readonly MapBox map = World.world;
    private readonly Actor holder = owner;
    private readonly Kingdom kingdom = side;
    private readonly float maximum = capacity;
    private Vector3 position;
    private AbilityCapsule previous, current;
    private float spent;
    private int frame = -100;
    private bool registered;

    /// <summary>仍有承力余量的阵位才维持连接。</summary>
    internal bool Available => spent < maximum;

    /// <summary>离手时剩余的攻击份额。</summary>
    internal float Remaining => 1f - Mathf.Clamp01(spent / maximum) * .65f;

    /// <summary>跟随实物，同时保留上一拍的短程扫掠。</summary>
    internal void Place(Vector3 centre, float size) => Place(new AbilityCapsule(0, centre, centre, size, null));

    internal void Place(in AbilityCapsule shape)
    {
        int now = Time.frameCount;
        Vector3 centre = (shape.A + shape.B) * .5f;
        if (!registered)
        {
            registered = true;
            active.Add(this);
            previous = shape;
        }
        else if (frame != now)
            previous = (position - centre).sqrMagnitude < 9f ? current : shape;
        frame = now;
        position = centre;
        current = shape;
    }

    /// <summary>在更近的屏障以前找能承受本次来力的法体。只确认最终挡点。</summary>
    internal static bool Find(Vector3 from, Vector3 to, float radius, Kingdom kingdom, long source, float force,
        float limit, out float fraction, out Vector3 point, out Action confirm)
    {
        fraction = limit;
        point = default;
        confirm = null;
        if (!HasActive) return false;
        bool ward = Crafting.InscribedDevices.FindWard(from, to, kingdom, source, Mathf.Max(1, force), ref fraction, out point, out confirm);
        if (active.Count == 0 || force <= 0) return ward;
        Actor attacker = source == 0 ? null : World.world.units.get(source);
        var first = new AbilityCapsule(0, from, from, radius, null);
        var next = new AbilityCapsule(0, to, to, radius, null);
        PreparedProjectileGuard matched = null;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var guard = active[i];
            if (guard.map != World.world || !guard.holder.isAlive() || Time.frameCount - guard.frame > 2)
            {
                guard.registered = false;
                active.RemoveAt(i);
                continue;
            }
            if (guard.holder.id == source || guard.maximum - guard.spent < force ||
                !(attacker != null ? new CombatTargeting.CastEnemies(guard.holder.id, guard.kingdom).Matches(attacker) :
                    kingdom != null && guard.kingdom?.isEnemy(kingdom) == true)) continue;
            float span = radius + Mathf.Max(guard.previous.Radius, guard.current.Radius);
            Vector3 low = Vector3.Min(from, to) - Vector3.one * span;
            Vector3 high = Vector3.Max(from, to) + Vector3.one * span;
            Vector3 firstGuard = Vector3.Min(Vector3.Min(guard.previous.A, guard.previous.B), Vector3.Min(guard.current.A, guard.current.B));
            Vector3 lastGuard = Vector3.Max(Vector3.Max(guard.previous.A, guard.previous.B), Vector3.Max(guard.current.A, guard.current.B));
            if (firstGuard.x > high.x || lastGuard.x < low.x || firstGuard.y > high.y || lastGuard.y < low.y ||
                firstGuard.z > high.z || lastGuard.z < low.z) continue;
            if (!AbilityPairSweep.Find(first, next, guard.previous, guard.current, out float at, out Vector3 hit, out _) || at >= fraction)
                continue;
            fraction = at;
            point = hit;
            matched = guard;
        }
        if (matched == null) return ward;
        Vector3 contact = point;
        confirm = () => matched.Confirm(contact, to - from, force);
        return true;
    }

    private void Confirm(Vector3 point, Vector3 travel, float force)
    {
        spent += force;
        onHit(point, travel, force);
    }

    public void Dispose()
    {
        if (!registered) return;
        registered = false;
        active.Remove(this);
    }
}
