using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>只计算静态可知的阵位、落区和路线，不创建施放、不搜寻随机目标，也不触发词条。</summary>
internal static class SpellAimPreview
{
    internal static void Read(ActorExtend caster, string id, in ActiveAbilityTarget target, AbilityAimPreview result)
    {
        var recipe = SpellV4Catalog.RecipeFor(id);
        if (recipe == null || recipe.Source?.SearchRadius > 0f) return;
        Actor actor = caster.Base;
        Vector2 foot = actor.current_position;
        Vector2 direction = (Vector2)target.Position - foot;
        if (direction.sqrMagnitude < 1e-6f) direction = actor.is_looking_left ? Vector2.left : Vector2.right;
        var aim = new CastAim(new Vector3(foot.x, foot.y, actor.position_height), target.Position, direction,
            target.Object?.getID() ?? 0);
        int count = recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites ? 1 : recipe.Count;
        for (int i = 0; i < count; i++)
        {
            var lane = SpellRunner.ResolveLane(recipe, aim, i, out var slot);
            if (recipe.Shape is GroundAreaV4.AreaShape area)
            {
                Vector3 origin = recipe.Origin(lane, slot);
                result.ExactArea = true;
                if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(origin)))
                {
                    result.Mark(origin, true);
                    continue;
                }
                var frame = new SpellFrame(origin, lane.Forward, recipe.Size, 0, 0, i, aim: slot);
                var field = new GroundCoverageV4.Field(area.Footprint(recipe, frame), static tile => tile != null,
                    GroundCoverageV4.Surface.Ground);
                field.Refresh();
                foreach (var site in field.Active) result.Cells.Add(site.Cell);
            }
            else if (recipe.Shape is IWorldSpellRoute { ContinuesFromArrival: true } route)
            {
                result.ExactArea = true;
                bool valid = route.CanTraverse(actor, foot, new ActiveAbilityTarget(null, slot), id);
                result.Mark(slot, !valid);
                if (!valid) break;
                result.Segments.Add((foot, slot, false));
                foot = slot;
            }
            else if (recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
                     recipe.Shape is not (IWorldSpellBody or IWorldSpellMotion) &&
                     (recipe.Contact.Stop & SpellEventKind.Obstacle) != 0 && !recipe.FormsRing)
            {
                Trace(actor, recipe, new CastStep(recipe.Origin(lane, slot), slot, lane.Forward, 0, i, lane.TargetId,
                    recipe.Shape, formationIndex: i, castForward: direction.normalized), result);
            }
        }
    }

    /// <summary>沿法体给出的轨迹检查地形与当前屏障，只读取交点，不消费盾量。</summary>
    private static void Trace(Actor actor, SpellRecipe recipe, in CastStep step, AbilityAimPreview result)
    {
        var part = new SpellInstance(recipe, step, 0, System.Array.Empty<string>());
        Vector3 from = step.Origin;
        for (int i = 1; i <= 20; i++)
        {
            float time = recipe.Duration * i / 20;
            Vector3 to = part.PlannedAt(time);
            var segment = new SpellFlightSegment(from, to);
            var half = part.VolumeAt(part.FrameAt(to, time)).Half;
            float wall = WorldSpellCast.FindFlightWall(segment, half.z);
            if ((recipe.Contact.Stop & SpellEventKind.Blocked) != 0 &&
                WorldSpellCast.FindBarrier(actor, actor.id, actor.kingdom, from, to, half.x, out var hit))
                wall = Mathf.Min(wall, hit.Fraction);
            if (wall <= 1)
            {
                var stop = segment.At(wall);
                result.Segments.Add((from, stop, false));
                result.Mark(stop, true);
                result.ExactArea = true;
                return;
            }
            if (((Vector2)(to - from)).sqrMagnitude > .0001f) result.Segments.Add((from, to, false));
            from = to;
        }
    }
}
