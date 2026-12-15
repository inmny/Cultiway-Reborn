using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast : ISpellGroupTargets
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
        float range = part.Recipe.Range;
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
    IReadOnlyList<CastAim> ISpellGroupTargets.CollectGroup(in CastAim aim, SpellRecipe recipe)
    {
        var centre = aim.Target;
        var origin = aim.Source;
        var axis = aim.Forward;
        float radius = recipe.Swarm.Extent * .25f;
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
            if (!Allows(foot, recipe.FollowPermission) || offset.sqrMagnitude > recipe.Range * recipe.Range) return;
            targets.Add(new CastAim(origin, foot, offset.sqrMagnitude > .0001f ? offset.normalized : axis, id));
        }
    }
}
