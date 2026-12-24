using System.Collections.Generic;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>已确认的身体动作交给直接交手者，先结算旧段，再接受新段。</summary>
    private static void ObserveTacticalAction(RunningCast running, in AbilityActionEvent fact)
    {
        if (!running.ObserveTactics || !running.Cast.UsesBodyWindow(fact.Node)) return;
        double now = running.StartedAt + fact.Age;
        var window = running.Exchange;
        if (fact.Node < 0 && fact.Kind == AbilityActionEventKind.Preparing)
        {
            if (window != null && !window.Closed) CombatWorldService.CloseExchange(window, now, now);
            CombatWorldService.EndExchange(window);
            running.Exchange = PrepareExchange(running, fact.Instance, now);
            return;
        }
        if (window == null || fact.Node < 0 && fact.Instance != window.Stage) return;
        if (fact.Kind == AbilityActionEventKind.Contact)
        {
            window.Result |= fact.ContactKind switch
            {
                AbilityActionContactKind.Actor => fact.TargetId == window.ObserverId
                    ? CombatExchangeResult.TargetContact : CombatExchangeResult.OtherContact,
                AbilityActionContactKind.World or AbilityActionContactKind.Building => CombatExchangeResult.Terrain,
                AbilityActionContactKind.Ability => CombatExchangeResult.Clash,
                _ => CombatExchangeResult.None
            };
            return;
        }
        if (fact.Node >= 0) return;
        bool interrupted = fact.Kind == AbilityActionEventKind.Interrupted ||
            fact.BodyResult is BodyActionResult.Interrupted or BodyActionResult.SupportLost;
        if (interrupted) window.Result |= CombatExchangeResult.Interrupted;
        if (fact.BodyResult == BodyActionResult.Blocked) window.Result |= CombatExchangeResult.Blocked;
        if (fact.Kind == AbilityActionEventKind.Recovering && !interrupted)
        {
            var body = running.Cast.Plan.Body;
            float until = !fact.BodyResult.HasValue && window.Stage + 1 < body.StageCount
                ? body.Stages[window.Stage + 1].From : running.Cast.BodyUntil;
            CombatWorldService.CloseExchange(window, now, running.BodyControlled ? running.StartedAt + until : now);
        }
        else if (interrupted || fact.Kind == AbilityActionEventKind.Completed)
        {
            CombatWorldService.CloseExchange(window, now, now);
            CombatWorldService.EndExchange(window);
        }
    }

    /// <summary>用已绑定身体、武器和地形取样亮出的攻击路径；只有已受理动作的实际接触能造成命中。</summary>
    private static CombatExchange PrepareExchange(RunningCast running, int stage, double now)
    {
        var body = running.Cast.Plan.Body;
        var target = running.Target;
        if (!running.BodyControlled || running.Source?.data?.id != running.SourceId || target?.data?.id != running.TargetId ||
            running.Cast.ImpactAtStage(-1, stage).Targets != SkillUseTargetRelation.Hostile || BlocksPerception(running.Source) ||
            !CombatWorldService.CanObserveExchange(target, running.Source)) return null;
        CompiledBodyStage timing = body.Stages[stage];
        if (!timing.Attacks) return null;
        StartingPose(target, out Vector3 foot, out float height);
        var receiver = ActorHitBoundary.Create(foot, height, Vector3.zero);
        var path = ExchangePath(body, running.Body, running.Movement, running.LastSourceFoot, running.LastSourceHeight,
            simulation.terrain, stage, receiver);
        if (!path.HasValue) return null;
        var window = new CombatExchange(running.Id, stage, running.Source, target, running.Body.Direction,
            running.StartedAt + timing.From, running.StartedAt + timing.Until, path.Value);
        CombatWorldService.ObserveExchange(window, now);
        return window;
    }

    /// <summary>主图与场内武器按同一套握点和姿态取样，保留实际攻击形状。</summary>
    internal static CombatExchangePath? ExchangePath(CompiledBodyAction body, BodyActionBinding binding,
        BodyLocomotion movement, Vector3 foot, float height, AbilityHeightField terrain, int stage, AbilityCapsule receiver)
    {
        var timing = body.Stages[stage];
        CombatExchangePath path;
        if (body.Strike is { } strike && (stage + 1 == body.StageCount || timing.Until < body.Stages[stage + 1].From))
        {
            strike.MeasurePath(foot, binding.Facing, height,
                out var start, out var middle, out var end, out float radius);
            path = new CombatExchangePath(in receiver, start, middle, end, radius, strike.Arc != 0f);
        }
        else
        {
            var sweeps = MeasureExchangeShapes(body, binding, movement, foot, height, terrain, in timing);
            if (sweeps.Length == 0) return default;
            path = new CombatExchangePath(in receiver, sweeps: sweeps);
        }
        return path;
    }

    /// <summary>兵器及复杂身体在原来三个姿态取样，观察者只持有自己的冻结结果。</summary>
    private static (AbilityCapsule, AbilityCapsule)[] MeasureExchangeShapes(CompiledBodyAction body,
        BodyActionBinding binding, BodyLocomotion movement, Vector3 foot, float height, AbilityHeightField terrain,
        in CompiledBodyStage timing)
    {
        var paths = simulation.exchangeSweeps;
        paths.Clear();
        var previous = simulation.exchangeShapesA;
        var current = simulation.exchangeShapesB;
        previous.Clear();
        for (int i = 0; i <= 2; i++)
        {
            float age = Mathf.Lerp(timing.From, timing.Until, i * .5f);
            var move = movement?.Sample(age, height, terrain);
            var frame = binding.Frame(move?.Root ?? foot, height, move?.Support);
            var pose = body.Sample(age, in frame);
            current.Clear();
            binding.AppendContactShapes(in pose, current, i == 2);
            foreach (var shape in current)
            {
                if (!binding.UsesTouchShape(shape.Shape, i == 2 ? (timing.From + timing.Until) * .5f : age)) continue;
                AbilityCapsule from = shape;
                foreach (var old in previous)
                    if (old.Shape == shape.Shape) { from = old; break; }
                paths.Add((from, shape));
            }
            (previous, current) = (current, previous);
        }
        return paths.ToArray();
    }

    /// <summary>主线程收集复杂形状时复用存储，每段只复制最终确定的形状。</summary>
    private readonly List<(AbilityCapsule, AbilityCapsule)> exchangeSweeps = new();

    /// <summary>仅在主线程取样已受理的起手时借用，后续观察只读取冻结的形状。</summary>
    private readonly List<AbilityCapsule> exchangeShapesA = new(), exchangeShapesB = new();
}
