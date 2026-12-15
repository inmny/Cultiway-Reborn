using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast : ISpellGroupTargets, ISpellFormationWorld
{
    /// <summary>飞行法体临离阵时复核一次原目标。落地预警和离手后的轨迹仍保持原位。</summary>
    private void LockGroupAim(SpellInstance part)
    {
        var step = part.Step;
        if (step.TargetId == 0 || part.AimLocked || !part.Recipe.FormsRing ||
            part.Recipe.Swarm is not { Distribute: true } || part.Recipe.Source is { SearchRadius: > 0f } ||
            step.Start - (elapsed - part.PausedSeconds) > .08f) return;
        part.AimLocked = true;
        Vector3 target;
        Vector2 owner;
        if (Local != null)
        {
            var actor = Local.Find(step.TargetId);
            if (actor == null || !actor.Alive || actor.Friendly == LocalCaster.Friendly) return;
            target = actor.Foot;
            owner = LocalCaster.Foot;
        }
        else
        {
            var actor = World.world.units.get(step.TargetId);
            if (!new CombatTargeting.CastEnemies(caster.id, AttackKingdom ?? caster.kingdom).Matches(actor)) return;
            target = actor.current_position;
            target.z = actor.position_height;
            owner = caster.current_position;
        }
        float range = part.Recipe.MemberRange > 0f ? part.Recipe.MemberRange : part.Recipe.Range;
        if (((Vector2)target - owner).sqrMagnitude > range * range || !Allows(target, step.FollowPermission)) return;
        if (part.Recipe.Arrangement.VolleySize > 1)
        {
            Vector2 delta = (Vector2)target - owner;
            var aim = new CastAim(owner, target, delta.sqrMagnitude > .0001f ? delta.normalized : step.CastForward, step.TargetId);
            SpellRunner.ResolveLane(part.Recipe, aim, step.FormationIndex, out target);
        }
        part.MoveOrigin(part.NominalOrigin, part.NominalForward, target);
    }

    /// <summary>施放时按距瞄点远近分派，目标离开仍可躲过已锁定的落击。</summary>
    IReadOnlyList<CastAim> ISpellGroupTargets.CollectGroup(in CastAim aim, SpellRecipe recipe) =>
        CollectTargets(aim, recipe, recipe.Swarm.Extent * .25f);

    /// <summary>初次分派围绕瞄点，归阵再出围绕本人。</summary>
    private IReadOnlyList<CastAim> CollectTargets(in CastAim aim, SpellRecipe recipe, float radius)
    {
        var centre = aim.Target;
        var origin = aim.Source;
        var axis = aim.Forward;
        var targets = new List<CastAim>();
        if (Local != null)
        {
            foreach (var enemy in LocalTargets(centre, radius)) Consider(enemy.Id, enemy.Foot);
        }
        else
        {
            var enemies = new CombatTargeting.CastEnemies(caster.id, AttackKingdom ?? caster.kingdom);
            foreach (var enemy in CombatTargeting.EnemiesAround(centre, radius, enemies))
                Consider(enemy.id, enemy.current_position);
        }
        targets.Sort((a, b) =>
        {
            int byRange = (a.Target - centre).sqrMagnitude.CompareTo((b.Target - centre).sqrMagnitude);
            return byRange != 0 ? byRange : a.TargetId.CompareTo(b.TargetId);
        });
        return targets;

        void Consider(long id, Vector3 foot)
        {
            Vector2 offset = foot - origin;
            float reach = recipe.MemberRange > 0f && recipe.Companions == null ? recipe.MemberRange : recipe.Range;
            if (!Allows(foot, recipe.FollowPermission) || offset.sqrMagnitude > reach * reach) return;
            targets.Add(new CastAim(origin, foot, offset.sqrMagnitude > .0001f ? offset.normalized : axis, id));
        }
    }

    /// <summary>原生弹跳、追踪与反射只在可以转向时查询。每拍共用候选，保留物理约束。</summary>
    internal bool Redirect(SpellInstance part, Vector3 position, Vector2 heading, out Vector2 direction)
    {
        direction = heading;
        if (part.Recipe.Swarm is not { Guided: true } || interruptedWaves ||
            Local == null && (!SourceAlive || CombatControl.BlocksCast(caster))) return false;
        float score = float.PositiveInfinity;
        foreach (var candidate in Nearby(part))
        {
            Vector2 delta = candidate.Target - position;
            if (delta.sqrMagnitude < .04f || part.HasTouched(candidate.TargetId) ||
                Vector2.Dot(delta.normalized, heading) < .45f || !Allows(candidate.Target, part.Step.FollowPermission)) continue;
            float distance = delta.sqrMagnitude;
            if (distance >= score) continue;
            score = distance;
            direction = delta.normalized;
        }
        return score < float.PositiveInfinity;
    }

    /// <summary>只在有法体可重新选敌时采集一次所在世界的局部敌情。</summary>
    private IReadOnlyList<CastAim> Nearby(SpellInstance part)
    {
        var origin = LocalCaster?.Foot ?? SpatialActorPose.Foot(caster);
        return ObserveGroup(part, origin, part.Recipe.MemberRange > 0f ? part.Recipe.MemberRange : part.Recipe.Range);
    }

    /// <summary>同帧交错放行时，各成员的权限、实际阵心与射程分别复用。不跨施放保留候选。</summary>
    private Dictionary<SpellRecipe, (Vector3 Centre, float Range, IReadOnlyList<CastAim> Targets)> observations;
    private float observedAt;
    private IReadOnlyList<CastAim> ObserveGroup(SpellInstance part, Vector3 centre, float range)
    {
        observations ??= new();
        if (observedAt != elapsed)
        {
            observedAt = elapsed;
            observations.Clear();
        }
        if (observations.TryGetValue(part.Recipe, out var sample) && sample.Centre == centre && sample.Range == range)
            return sample.Targets;
        var scan = new CastAim(centre, centre, part.Step.CastForward, 0);
        var targets = CollectTargets(scan, part.Recipe, range);
        observations[part.Recipe] = (centre, range, targets);
        return targets;
    }

    /// <summary>所有阵位更新完成后再连边。护卫入阵、离阵或中途遇墙时，作用段与亮线同步变化。</summary>
    private void JoinDefenders()
    {
        foreach (var part in runner.Parts)
        {
            if (part.Neighbour is not { } next || part.Released) continue;
            part.GuardTip = null;
            if (next.Released || next.Ended || !Ready(part) || !Ready(next)) continue;
            Vector3 a = part.Volume.Centre, b = next.Volume.Centre;
            if ((a - b).sqrMagnitude > 36f || FindFlightWall(a, b, .15f, part.Step.FollowPermission) <= 1f) continue;
            part.GuardTip = b;
            if (Local == null) openingGuards[part.Step.Index].Place(GuardLine(part, b));
            brush.DrawGuardLink(a, b, part.Recipe.Material, elapsed);
        }

        bool Ready(SpellInstance member) => Local != null
            ? readyGuards.TryGetValue(member, out float capacity) && capacity > 0f
            : openingGuards.TryGetValue(member.Step.Index, out var guard) && guard.Available;
    }

    /// <summary>两端实际位置组成细长护面。</summary>
    private static Core.Skills.AbilityCapsule GuardLine(SpellInstance part, Vector3 tip) =>
        new(0, part.Volume.Centre, tip, .16f, null);

    bool ISpellFormationWorld.Home(SpellInstance part, out Vector3 centre)
    {
        centre = default;
        if (Local != null)
        {
            if (!LocalCaster.Alive) return false;
            centre = LocalCaster.Foot;
        }
        else
        {
            if (!SourceAlive || interruptedWaves || CombatControl.BlocksCast(caster)) return false;
            if (part.Station != null) return part.Station(out centre) && Allows(centre, part.Step.FollowPermission);
            centre = caster.current_position;
            centre.z = caster.position_height;
        }
        centre.z += 1.12f;
        return Allows(centre, part.Step.FollowPermission);
    }

    bool ISpellFormationWorld.Redeploy(SpellInstance part, int round, out CastAim aim)
    {
        aim = default;
        if (!((ISpellFormationWorld)this).Home(part, out var centre)) return false;
        var swarm = part.Recipe.Swarm;
        float range = part.Recipe.MemberRange > 0f ? part.Recipe.MemberRange : part.Recipe.Range;
        var sortieTargets = ObserveGroup(part, centre, range);
        int count = sortieTargets.Count;
        for (int i = 0; i < count; i++)
        {
            int index = swarm.Distribute ? part.Step.FormationIndex + round : 0;
            var next = sortieTargets[(index + i) % count];
            if (part.HasTouched(next.TargetId) || !Allows(next.Target, part.Step.FollowPermission) ||
                ((Vector2)(next.Target - centre)).sqrMagnitude > range * range) continue;
            var heading = (Vector2)(next.Target - part.Frame.Position);
            aim = new CastAim(part.Frame.Position, next.Target, heading.sqrMagnitude > .0001f ? heading.normalized : next.Forward, next.TargetId);
            if (Local == null) Report($"归阵再发 · {part.Step.Index}", part.Frame.Position, part.Frame.Age, aim.Forward,
                next.TargetId, kind: PixelFx.EffectEventKind.Marker, strength: round, height: part.Frame.Position.z);
            return true;
        }
        return false;
    }
}
