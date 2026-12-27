using System;
using Cultiway.Core;
using Cultiway.Content.Artifacts;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>沿当地投射物的运动段求交。按时序处理穿透，墙面与有效拦截始终截断剩余接触。</summary>
internal static class SceneFlight
{
    internal static void Sweep(SubWorldCombat scene, Fighter source, Vector3 from, Vector3 to, float radius,
        float force, int member, Action<Fighter, Vector3> stop, ArtifactFlightGeometry blade = default,
        float size = 0f, float behind = 0f, Fighter selected = null, bool touchesBodies = true,
        Func<Fighter, Vector3, bool> stopsAtBody = null)
    {
        if (from == to) return;
        var timeline = scene.Casts.Timeline;
        double end = scene.Time;
        double seconds = scene.Clock.Profile.fixed_step;
        bool settled = false;
        double At(float fraction) => end - seconds * (1d - Mathf.Clamp01(fraction));

        Vector2 direction = ((Vector2)(to - from)).normalized;
        var start = new AbilityCapsule(0, from, from, radius, "iron");
        var finish = new AbilityCapsule(0, to, to, radius, "iron");
        var origin = from - (Vector3)direction * behind;
        var endPoint = to - (Vector3)direction * behind;
        bool hasBlade = blade.Span > 0f;
        if (hasBlade)
        {
            var before = blade.Contact(ArtifactAppearanceRenderer.Project(blade, origin, direction, 0, size, 1));
            before.Move(blade.Contact(ArtifactAppearanceRenderer.Project(blade, endPoint, direction, 0, size, 1)));
            start = before.Before(1);
            finish = before.After(1);
            from = start.B;
            to = finish.B;
            radius = finish.Radius;
        }
        foreach (var target in scene.Fighters)
        {
            if (!touchesBodies) break;
            if (selected != null && selected != target || !target.Alive || target.Allied(source)) continue;
            var body = ActorHitBoundary.Create(target.Foot, target.Height, target.SupportOffset);
            bool fixedTarget = scene.Runtime == null && target.Principal == null;
            var previous = fixedTarget ? body : ActorHitBoundary.Create(target.PreviousFoot, target.Height, target.SupportOffset);
            float at;
            Vector3 point;
            if (blade.Blade != null)
            {
                // 在目标的相对坐标中扫过真实三角面，再把首次触点还原到对应时刻。
                Vector3 travel = fixedTarget ? Vector3.zero : target.Foot - target.PreviousFoot;
                var firstPose = ArtifactAppearanceRenderer.Project(blade, origin, direction, 0, size, 1);
                var lastPose = ArtifactAppearanceRenderer.Project(blade, endPoint - travel, direction, 0, size, 1);
                var sweep = new AbilityMeshSweep(blade.Blade, firstPose, lastPose, null);
                if (!sweep.Find(previous, false, out point, out _, out at)) continue;
                point += travel * at;
            }
            else if (!AbilityPairSweep.Find(start, finish, previous, body, out at, out point, out _)) continue;
            timeline.Schedule(At(at), ContactTimeline.Order.Contact, source.Id, member, () =>
            {
                if (settled || !scene.Owns(target) || !target.Alive || target.Allied(source)) return;
                if (stopsAtBody != null) settled = stopsAtBody(target, point);
                else
                {
                    settled = true;
                    stop(target, point);
                }
            });
        }
        float wall = scene.FirstWall(new SpellFlightSegment(from, to), radius);
        if (wall <= 1f)
        {
            timeline.Schedule(At(wall), ContactTimeline.Order.Surface, source.Id, member, () =>
            {
                if (settled) return;
                settled = true;
                stop(null, Vector3.Lerp(from, to, wall));
            });
        }
        // 本拍有可能刚举起新的护面。先等全部动作完成本段的姿态采样，再取得第一个挡点。
        timeline.Schedule(At(0), ContactTimeline.Order.Surface, source.Id, member, () => Probe(-1f));
        void Probe(float after)
        {
            if (settled || !WorldSpellCast.FindSurface(scene, source, from, to, radius, force, out var contact)) return;
            if (contact.Fraction > after)
            {
                timeline.Schedule(At(contact.Fraction), ContactTimeline.Order.Surface, source.Id, member, () => Probe(contact.Fraction));
                return;
            }
            settled = true;
            contact.Confirm();
            stop(null, contact.Result.Point);
        }
    }
}
