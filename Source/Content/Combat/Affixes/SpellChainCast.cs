using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>维持一次主招及其后续，结算回报只入队，后续按世界时钟发出。</summary>
internal sealed class SpellChainCast(SpellPatternPlan rootPlan) : PixelWorldCast
{
    private static readonly Vector2[] Banks = [Vector2.right, Vector2.up, Vector2.left, Vector2.down];
    private readonly List<Node> parts = new();
    private readonly List<(Node Node, SpellResult Result)> results = new();
    private readonly List<Pending> pending = new();
    private readonly HashSet<(SpellTrigger Rule, long Target)> sharedTargets = new();
    private float lastFrame = -1f;
    private int reserved;

    protected override bool SurvivesSource => parts.Any(node => !node.Cast.Ended);

    protected override void Begin(PixelWorldCastInput input) => Open(rootPlan, 0);

    /// <summary>先让在场法术结算，再收取上一世界拍的结果和发出到期的后续。</summary>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= lastFrame) return;
        lastFrame = elapsed;
        if (rootPlan.Target.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        foreach (var node in parts) node.Cast.TickPart();
        if (!SourceAlive)
        {
            results.Clear();
            pending.Clear();
        }
        else
        {
            double now = Map.getCurWorldTime();
            foreach (var entry in results.Where(entry => entry.Result.Time < now)
                         .OrderBy(entry => entry.Result.Time).ThenBy(entry => entry.Node.Index)
                         .ThenBy(entry => entry.Result.Group).ThenBy(entry => entry.Result.Target)
                         .ThenBy(entry => entry.Result.Point.x).ThenBy(entry => entry.Result.Point.y))
                Queue(entry.Node, entry.Result, elapsed);
            results.RemoveAll(entry => entry.Result.Time < now);
            foreach (var next in pending.Where(next => next.At <= now).OrderBy(next => next.At))
            {
                var plan = SpellPatternPlanner.PlanReaction(next.Parent.Plan, next.Rule, next.Origin, next.Direction,
                    next.Result);
                if (plan == null) continue;
                float due = next.Rule.PayOnStart
                    ? plan.Cost + SpellPatternPlanner.ReserveForTriggers(plan.Recipe, upfront: true) : 0f;
                using var payment = due > 0f ? ConstructionResources.TryBegin(plan.Caster, "wakan", due) : null;
                if (due > 0f && payment == null || !Open(plan, next.Parent.Depth + 1)) continue;
                payment?.Commit();
                Report("接续起手", next.Origin, elapsed, next.Direction, next.Result.Target,
                    kind: EffectEventKind.Released, strength: next.Parent.Depth + 1);
            }
            pending.RemoveAll(next => next.At <= now);
        }

        if (results.Count != 0 || pending.Count != 0 || parts.Any(node => !node.Cast.Ended)) return;
        Report("接续收势", rootPlan.Anchor, elapsed, rootPlan.Forward, kind: EffectEventKind.Completed);
        Complete();
    }

    private bool Open(SpellPatternPlan plan, int depth)
    {
        var node = new Node(parts.Count, depth, plan, SpellPatternCatalog.CreateCast(plan));
        if (depth < SpellTrigger.MaxDepth && plan.Recipe.Triggers is { Length: > 0 })
            node.Cast.ResultObserver = result =>
            {
                if (SourceAlive && !Ended && reserved < SpellTrigger.MaxReleases) results.Add((node, result));
            };
        parts.Add(node);
        StartPart("affix." + plan.Recipe.Id, node.Cast, new PixelWorldCastInput(Source, plan.Anchor,
            opponents: plan.Target.AttackKingdom, options: plan));
        return !node.Cast.Ended || node.Cast.Finished;
    }

    private void Queue(Node node, SpellResult result, float elapsed)
    {
        foreach (var rule in node.Plan.Recipe.Triggers)
        {
            if (reserved >= SpellTrigger.MaxReleases || rule.Result != result.Kind || !(result.Amount >= rule.Minimum))
                continue;
            if (rule.FollowFront && result.FrontContact == null) continue;
            if (rule.PrimaryOnly && !node.Plan.Recipe.Primary.Contains(result.Group + 1)) continue;
            if (!node.Used.TryGetValue(rule, out var groups))
                node.Used.Add(rule, groups = new HashSet<Vector2Int>());
            Vector2Int key = GroupKey(rule.Group, result);
            var targetClaim = (rule, result.Target);
            if (groups.Count >= rule.Limit || groups.Contains(key) ||
                rule.ShareTargets && sharedTargets.Contains(targetClaim)) continue;

            Vector2 facing = result.Direction.sqrMagnitude > .000001f ? result.Direction.normalized : node.Plan.Forward;
            if (rule.Origin == SpellTriggerOrigin.Reverse) facing = -facing;
            Vector2 origin = result.Point;
            if (rule.Origin is SpellTriggerOrigin.DryBank or SpellTriggerOrigin.NearGround)
            {
                string spell = SpellPatternCatalog.GetRecipe(rule.Recipe).Spell;
                var bank = Banks.OrderByDescending(offset => Vector2.Dot(offset, facing))
                    .Select(offset => result.Point + offset)
                    .FirstOrDefault(point => SpellPatternPlanner.Tile(point) is { } tile &&
                        DistrictSpellCast.OpenGround(tile) && tile.building?.isAlive() != true &&
                        !Skills.WorldMaterialService.HasGroundSpellWater(Vector2Int.FloorToInt(point)) &&
                        node.Plan.Target.WorldScope?.Allows(spell, tile) != false);
                if (bank == default) continue;
                origin = bank;
            }
            if (SpellPatternPlanner.PlanReaction(node.Plan, rule, origin, facing, result) == null) continue;

            groups.Add(key);
            if (rule.ShareTargets) sharedTargets.Add(targetClaim);
            reserved++;
            pending.Add(new Pending(node, rule, result, origin, facing, result.Time + rule.Delay));
            Report("接续采用结果", result.Point, elapsed, result.Direction, result.Target,
                kind: EffectEventKind.WorldResult, strength: result.Amount);
            Report("接续锁点", origin, elapsed, facing, result.Target, kind: EffectEventKind.Preparing,
                strength: node.Depth + 1);
        }
    }

    private static Vector2Int GroupKey(SpellTriggerGroup group, SpellResult result) => group switch
    {
        SpellTriggerGroup.Slot => new Vector2Int(result.Group, 0),
        SpellTriggerGroup.Side => new Vector2Int(result.Group % 2, 0),
        SpellTriggerGroup.Target => new Vector2Int(unchecked((int)result.Target), (int)(result.Target >> 32)),
        SpellTriggerGroup.Cell => Vector2Int.FloorToInt(result.Point),
        _ => default
    };

    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        foreach (var node in parts)
            if (node.Cast.PaintPart(actor, renderer)) return true;
        return false;
    }

    protected override void OnCancel()
    {
        results.Clear();
        pending.Clear();
        foreach (var node in parts) node.Cast.Cancel();
    }

    /// <summary>每套配方各自记录已经用过的位置或人物。</summary>
    private sealed class Node(int index, int depth, SpellPatternPlan plan, PixelWorldCast cast)
    {
        internal readonly int Index = index, Depth = depth;
        internal readonly SpellPatternPlan Plan = plan;
        internal readonly PixelWorldCast Cast = cast;
        internal readonly Dictionary<SpellTrigger, HashSet<Vector2Int>> Used = new();
    }

    /// <summary>已锁定起点及到期时间的后续。</summary>
    private readonly struct Pending(Node parent, SpellTrigger rule, SpellResult result, Vector2 origin,
        Vector2 direction, double at)
    {
        internal readonly Node Parent = parent;
        internal readonly SpellTrigger Rule = rule;
        internal readonly SpellResult Result = result;
        internal readonly Vector2 Origin = origin, Direction = direction;
        internal readonly double At = at;
    }
}
