using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>按当前快照采样出手与落区，正式离手仍会重查宿主、目标和障碍。</summary>
internal static class SpellAimPreview
{
    internal static void Read(ActorExtend caster, string id, in ActiveAbilityTarget target, AbilityAimPreview result)
    {
        var recipe = SpellV4Catalog.RecipeFor(id);
        if (recipe == null) return;
        Actor actor = caster.Base;
        Vector2 foot = actor.current_position;
        Vector2 direction = (Vector2)target.Position - foot;
        if (direction.sqrMagnitude < 1e-6f) direction = actor.is_looking_left ? Vector2.left : Vector2.right;
        var aim = new CastAim(new Vector3(foot.x, foot.y, actor.position_height), target.Position, direction,
            target.Object?.getID() ?? 0);
        var scheduled = WorldSpellCast.Preview(id, actor, target, recipe, aim);
        if (scheduled == null)
        {
            result.Mark(target.Position, true);
            result.ExactArea = true;
            return;
        }
        foreach (SpellInstance part in scheduled)
        {
            var step = part.Step;
            var slot = step.Aim;
            if (recipe.Source != null || recipe.FormsRing || recipe.Opening.Seconds > 0)
            {
                result.Mark(recipe.Source == null ? step.Origin : part.SourceOutlet, false);
                if (recipe.Source?.SearchRadius > 0f) result.Mark(slot, false);
            }
            if (recipe is { CloseStrike: true, StrikesBehind: true })
            {
                Vector2 edge = foot + recipe.StrikeDirection(step.Forward) * recipe.Range;
                result.Segments.Add((foot, edge, false));
            }
            else if (recipe.Shape is GroundAreaV4.AreaShape area)
            {
                Vector3 origin = step.Origin;
                result.ExactArea = true;
                if (!GroundCoverageV4.OpenGround(GroundCoverageV4.At(origin)))
                {
                    result.Mark(origin, true);
                    continue;
                }
                var frame = new SpellFrame(origin, step.Forward, recipe.Size, 0, 0, step.Index, aim: slot);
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
                     (recipe.Contact.Stop & SpellEventKind.Obstacle) != 0)
            {
                Trace(actor, part, result);
            }
        }
    }

    /// <summary>沿法体给出的轨迹检查地形与当前屏障，只读取交点，不消费盾量。</summary>
    private static void Trace(Actor actor, SpellInstance part, AbilityAimPreview result)
    {
        var recipe = part.Recipe;
        Vector3 from = part.Step.Origin;
        for (int i = 1; i <= 20; i++)
        {
            float time = part.Duration * i / 20;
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

internal sealed partial class WorldSpellCast
{
    internal bool Previewing { get; private set; }

    /// <summary>只排阵和采样，不启动执行器、注册屏障、借用器身或监听状态。</summary>
    internal static System.Collections.Generic.IReadOnlyList<SpellInstance> Preview(string id, Actor actor,
        in ActiveAbilityTarget target, SpellRecipe recipe, in CastAim aim)
    {
        var cast = new WorldSpellCast(id, actor, target, 0, null) { Previewing = true };
        if (!cast.runner.Schedule(recipe, aim)) return null;
        var opening = (ISpellWorldOpening)cast;
        foreach (var part in cast.runner.Parts)
        {
            cast.elapsed = part.Step.Start;
            if (recipe.Source != null)
            {
                if (!cast.Sources.Continue(part, cast.elapsed, cast.elapsed, out _)) return null;
                cast.UpdateSourceAim(part);
            }
            if (recipe.FormsRing) part.PrepareRing(cast.elapsed, opening.OpeningAnchor(part));
            else if (recipe.Opening.Seconds > 0f) part.PrepareOpening(0, opening.OpeningAnchor(part), opening.OpeningSide);
            if (recipe.Source == null) continue;
            if (recipe.Source.Kind == SpellSourceKind.Artifact)
            {
                part.SourceOutlet = part.Step.Origin;
                continue;
            }
            cast.Sources.Prepare(part, cast.elapsed);
            if (!cast.Sources.CanRelease(part)) return null;
        }
        return cast.runner.Parts;
    }

    /// <summary>人物收势后只显示仍在作用的最新法体，余光和未离手的下一拍不计入。</summary>
    internal static float RemainingEffect(Actor actor)
    {
        for (int i = Main.Active.Count - 1; i >= 0; --i)
        {
            if (Main.Active[i] is not WorldSpellCast cast) continue;
            if (cast.caster != actor || cast.reflectionCount != 0) continue;
            foreach (var part in cast.runner.Parts)
            {
                if (!part.Released || part.Ended) continue;
                float duration = part.Duration + part.Recipe.AfterTravel;
                if (duration > .5f && part.Frame.Age < duration) return 1f - part.Frame.Age / duration;
            }
        }
        return 0;
    }
}
