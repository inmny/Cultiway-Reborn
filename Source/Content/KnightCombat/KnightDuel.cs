using Cultiway.Content.Patch;
using Cultiway.Utils.Extension;
using Cultiway.Content.Combat;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>将本地参演者绑定到已编译的武器动作。接触和锋势均采样同一份动作。</summary>
internal sealed partial class KnightDuel : IDisposable, ICombatConstruction
{
    /// <summary>场内持械动作在起手时确定斗气层次，演武沿用参演者资料。</summary>
    private float skillPower;
    private float Height => caster?.Height ?? 1f;
    private readonly CompiledAbility plan;
    private readonly KnightTechniqueAsset technique;
    private readonly string group;
    private readonly Transform root;
    private readonly List<AbilityCapsule> before = new(), after = new();
    private readonly HashSet<(long Actor, int Stage)> struck = new();
    private KnightWeaponStroke stroke;
    private AbilityCast action;
    private BodyActionBinding binding;
    private SubWorldCombat.Fighter caster, enemy;
    private Vector3 start, aim;
    private bool grounded, returned, testFlight, appliedSelf;
    private readonly List<AbilityCapsule> nodes = new(), previousNodes = new();
    private AbilityPredictionPaths paths;
    private BodyLocomotion movement;
    private readonly HashSet<(int Group, long Target)> triggered = new();
    /// <summary>练习对手只送一次来招。无护面的近战按原版迎击规则判断。</summary>
    private bool testStrike;
    /// <summary>挑起确认只随本次动作存活。</summary>
    private bool checkedLift, lifted;
    private Vector3 incoming;
    private float lastTime;
    /// <summary>整次动作的可用护面。只有最终选中的接触才消耗。</summary>
    private float guardRemaining;
    private readonly HashSet<int> groundGroups = new();
    private const float PushTime = .31f;
    internal float Strength = 20f;
    private bool cancelled;
    internal bool Finished => cancelled || action.Finished && stroke.Ended && arrows.Count == 0;
    internal ActorActionId Motion => action.BodyStage >= 0 && action.BodyStage < plan.Body.StageCount &&
        plan.Body.Stages[action.BodyStage].ActorAction is { } current ? current : plan.Body.ActorAction ?? ActorActionId.Unarmed;
    internal float Preparation => plan.Body.ReleaseAt;
    internal Vector2? ActionDirection => action.ControlsBody
        ? ActionSimulation.ActionDirection(action, ActorActionClips.Get(Motion), binding.Facing)
        : null;
    internal bool MirrorRestWeapon => !action.ControlsBody && caster.FacingRight != (binding.Facing.x > 0f);
    internal Vector3 Hand => action.BodyPose?.Hand ?? caster.Foot;
    internal Vector3 Tip => action.BodyPose is { } pose ? binding.StrokePoint(action.Plan.Body.HeldWeaponMatrix(pose), pose.Hand, action.Age) ?? pose.Hand : Hand;
    internal string Group => group;

    internal KnightDuel(KnightTechniqueAsset technique, string group, CompiledAbility plan, Transform root, SpellV4Cadence? cadence)
    {
        this.cadence = cadence;
        this.plan = plan;
        this.technique = technique;
        this.group = group;
        this.root = root;
    }

    /// <summary>已掌握的徒手与持械动作复用同场的真实身体、时间和碰撞。</summary>
    internal bool BeginLesson(BattleOrder order)
    {
        binding = BodyActionBinding.TryCreate(order.Source.Person, plan.Body,
            (order.Target.Foot - order.Source.Foot).normalized, order.Target.Foot + order.Target.SupportOffset, order.Target.Height);
        if (binding == null) return false;
        Start(order.Scene, false, order.Source, order.Target);
        order.Source.Animate(Motion, order.Scene.Time, Preparation);
        order.Source.Weapon = this;
        order.ReadyAt = order.Scene.Time + Preparation;
        return true;
    }

    /// <summary>记录实际亮出的这一段及其关闭时刻。没有正式人物的演武不发战斗通知。</summary>
    private CombatExchange warning;
    private int observedStage;
    private long observationId;

    private void ObserveStage(double now)
    {
        if (enemy.Tactics == null || caster.Tactics == null || !enemy.Alive || !caster.Alive) return;
        var body = plan.Body;
        if (warning != null && (action.Age >= body.Stages[warning.Stage].Until || action.Finished))
        {
            double until = warning.Stage + 1 < body.StageCount ? body.Stages[warning.Stage + 1].From : action.BodyUntil;
            enemy.FinishWarning(warning, now, started + until);
            warning = null;
        }
        while (observedStage < body.StageCount && action.Age >= body.Stages[observedStage].From) observedStage++;
        if (action.Finished || warning != null || observedStage >= body.StageCount ||
            enemy.Opponent != caster || !body.Stages[observedStage].Attacks ||
            !arena.ClearPath(caster.Foot, enemy.Foot)) return;
        int index = observedStage++;
        var stage = body.Stages[index];
        var receiver = ActorHitBoundary.Create(enemy.Foot, enemy.Height, enemy.SupportOffset);
        var path = ActionSimulation.ExchangePath(body, binding, movement, caster.Foot, Height, null, index, receiver);
        if (path == null) return;
        if (observationId == 0) observationId = arena.NextCast();
        warning = new CombatExchange(observationId, index, caster.Person, enemy.Person, direction,
            started + stage.From, started + stage.Until, path.Value);
        enemy.Warn(caster, warning, now);
    }

    private double started;
    private Vector3 direction;
    internal Rect Start(SubWorldCombat scene, bool shield, SubWorldCombat.Fighter performer = null,
        SubWorldCombat.Fighter target = null)
    {
        grounded = returned = appliedSelf = false;
        previousNodes.Clear();
        before.Clear();
        after.Clear();
        struck.Clear();
        triggered.Clear();
        guardRemaining = plan.Body.Guard.Capacity * plan.Power;
        groundGroups.Clear();
        lastTime = 0;
        started = scene.Time;
        cancelled = false;
        direction = performer == null ? Vector3.right : (target.Foot - performer.Foot).normalized;
        checkedLift = lifted = false;
        bool defend = performer == null && plan.Body.Guard.Enabled;
        testFlight = defend && WeaponCombatProfile.For(group).Intercept && !plan.Body.HasAttackStages;
        testStrike = defend && !testFlight;
        released = 0;
        arrows.Clear();
        if (technique?.ActiveUse.Flight != null || testFlight)
            bow ??= new WorldSpellBrush(root, new Rect(0, 0, scene.Grid.Width, scene.Grid.Height));
        var body = plan.Body;
        var use = technique?.ActiveUse.Maneuver ?? default;
        float distance = Mathf.Max(use.Min + .1f, use.Range > 0f ? use.Range * .72f : body.ContactReach * .8f);
        start = performer?.Foot ?? new Vector3(28.5f, 32.5f, 0f);
        aim = target?.Foot ?? start + direction * distance;
        bool self = plan.Use.Target == Core.Skills.ActiveAbilities.ActiveAbilityTargetMode.Self;
        if (self) aim = start;
        caster = performer ?? scene.Add(start, true);
        skillPower = caster.Person == null ? caster.Power : Ways.Power(caster.Person.GetExtend(), Cultisyses.Knight);
        enemy = target ?? scene.Add(self ? start + Vector3.right * 1.25f : aim, false);
        if (shield) enemy.Shield = 35f;
        // 穿透演武把对手排在同一箭路上。实际战斗只使用场中原有的人。
        if (performer == null && !shield && technique?.ActiveUse.Flight is { } flight)
        {
            int count = ArrowContacts.Limit(flight);
            for (int i = 1; i < count; i++) scene.Add(Vector3.Lerp(start, aim, (i + .5f) / (count + .5f)), false);
        }
        binding ??= new BodyActionBinding(body, direction, aim + enemy.SupportOffset, enemy.Height);
        binding.SupportOffset = caster.SupportOffset;
        action = NewAction();
        movement = Movement(scene);
        held = caster.Person?.getWeapon();
        weaponId = held?.data?.id;
        arena = scene;
        Clock = started;
        scene.Casts.Constructions.Add(this);
        if (testStrike) enemy.Move(start + direction * Mathf.Min(distance, 1.36f));
        else if (performer == null && !self && technique?.ActiveUse.Flight == null && !testFlight) enemy.Move(FindOpponent(scene));
        incoming = caster.Foot + new Vector3(Mathf.Max(2f, distance), 0, .55f);
        stroke = new KnightWeaponStroke(0, WeaponCombatProfile.For(group).Art, use.Motion,KnightWeaponStroke.Tier(caster.Person),technique?.Accent);
        stroke.OpenLocal(root, start, scene, caster.Person);
        float width = Mathf.Max(9f, distance + 6f, body.Construction.FootworkTravel + 5f);
        width = Mathf.Max(width, (enemy.Foot - (start + aim) * .5f).magnitude * 2f + 5f);
        Vector2 span = new(width, width / 1.2f);
        return new Rect((Vector2)((start + aim) * .5f) + Vector2.up * (width * .25f) - span * .5f, span);
    }

    private AbilityCast NewAction() => new(plan, Matrix4x4.TRS(aim, Quaternion.identity, Vector3.one),
        binding.Frame(start, Height, plan.Body.Support(0)), new AbilityInputs(start, aim, direction, Height), plan.Power * Strength);

    /// <summary>选站位和真实动作各持有一套脚步状态，地表、步幅、支撑与主图使用同一求解器。</summary>
    private BodyLocomotion Movement(SubWorldCombat scene) => new(caster.Person, plan.Body,
        binding.Frame(start, Height, plan.Body.Support(0)), null, space: scene);

    private Item held;
    private long? weaponId;
    private SubWorldCombat arena;
    private Vector3 predicted;
    private Vector3 previousNormal;
    private int priorStage;
    private bool wasActive;
    public double Clock { get; set; }

    private bool Equipped => caster.Person?.getWeapon() == held && held?.data?.id == weaponId;

    public bool Available(double now)
    {
        if (Finished || caster.Weapon != this || !arena.Owns(caster) || !caster.Alive) return false;
        if (!action.Finished && !Equipped)
        {
            cancelled = true;
            stroke.Cancel();
            return false;
        }
        if (arena.FrozenAt(caster))
        {
            started += now - Clock;
            Clock = now;
        }
        return true;
    }

    public float Boundary(float remaining)
    {
        if (action.Finished) return remaining;
        float step = ActionSimulation.CheckRequiredLift(action, movement, remaining, ref checkedLift,
            lifted && arena.Owns(enemy) && enemy.Alive);
        return action.NextStep(step);
    }

    private AbilityStep PoseStep(AbilityCast cast, BodyLocomotion.Pose move, float seconds)
    {
        cast.SetBodyResponseDelay(move.ResponseDelay);
        binding.SupportOffset = caster.SupportOffset;
        var frame = binding.Frame(move.Root, Height, move.Support);
        var input = new AbilityInputs(move.Root, aim, direction, Height);
        return new AbilityStep(cast, input, frame, aim, seconds);
    }

    public AbilityStep Prepare(float seconds, bool save)
    {
        if (save)
        {
            action.SavePrediction(seconds, false);
            previousNormal = guardRemaining > 0 && action.BodyPose is { } poseBefore ? binding.GuardNormal(poseBefore) : direction;
            priorStage = action.BodyStage;
            wasActive = action.Phase == AbilityCastPhase.Active;
            previousNodes.Clear();
            if (plan.FormCount > 0) action.AppendPredictionContacts(previousNodes, true, false);
        }
        var pose = movement.Sample(action.Age + (action.Finished ? 0 : seconds), Height, null);
        predicted = pose.Root;
        return PoseStep(action, pose, seconds).Collect(previousNodes, nodes, ref paths, false);
    }

    public void Restore() => action.RestoreStep();

    /// <summary>按原动作的有效攻击段采样持物位置，只布置对手。实际出手时仍需重新扫掠。</summary>
    private Vector3 FindOpponent(SubWorldCombat scene)
    {
        var probe = NewAction();
        var feet = Movement(scene);
        Vector3 best = aim;
        float score = float.MaxValue;
        // 只在打开演武时采集连招的各拍触点。优先选几拍都能碰到的站位。
        var samples = plan.Body.StageCount > 1 && plan.Body.RequireLiftAt <= 0
            ? new List<(int Stage, AbilityCapsule Shape, Vector3 Point)>() : null;
        while (!probe.Finished && probe.Age < plan.Lifetime)
        {
            float dt = probe.NextStep(1f / 60);
            if (dt <= 0) break;
            var move = feet.Commit(probe.Age + dt, Height, null);
            PoseStep(probe, move, dt).WithEndContacts(nodes, false).Execute();
            foreach (var node in nodes)
            {
                if (node.Node < 0 || !probe.AffectsActors(node.Node) || !plan.Nodes[node.Node].GroundedBodyRequired) continue;
                var centre = (Vector2)((node.A + node.B) * .5f);
                if (Vector2.Distance(centre, start) < .7f) centre += Vector2.right * Mathf.Min(node.Radius * .6f, .85f);
                return centre;
            }
            // 后段依赖前段挑起时，只能在第一段找靶位，不能直接把人摆在空刺终点。
            if (plan.Body.RequireLiftAt > 0 && probe.Age >= plan.Body.RequireLiftAt) break;
            if (probe.Phase != AbilityCastPhase.Active || probe.BodyStage < 0 || !probe.AffectsActors(-1) ||
                probe.BodyPose is not { } pose) continue;
            after.Clear();
            ActionSimulation.CollectBodyContacts(binding, probe, after, true);
            foreach (var shape in after)
            {
                if (plan.Body.RequireLiftAt > 0)
                {
                    var body = ActorHitBoundary.Create(aim, enemy.Height, enemy.SupportOffset);
                    if (AbilityPairSweep.Find(shape, shape, body, body, out _, out _, out _)) return aim;
                }
                Vector3 centre = (shape.A + shape.B) * .5f;
                if (centre.z < -shape.Radius || centre.z > Height + shape.Radius) continue;
                centre.z = 0;
                if (Vector2.Distance(start, centre) < .7f) continue;
                samples?.Add((probe.BodyStage, shape, centre));
                float cost = (centre - aim).sqrMagnitude;
                if (score <= cost) continue;
                best = centre;
                score = cost;
            }
        }
        after.Clear();
        if (samples == null) return best;
        int most = 0;
        foreach (var candidate in samples)
        {
            if (candidate.Stage > 0) break;
            var body = ActorHitBoundary.Create(candidate.Point, enemy.Height, enemy.SupportOffset);
            int count = 0, prior = -1;
            foreach (var sample in samples)
            {
                if (sample.Stage == prior ||
                    !AbilityPairSweep.Find(sample.Shape, sample.Shape, body, body, out _, out _, out _)) continue;
                prior = sample.Stage;
                count++;
            }
            float cost = (candidate.Point - aim).sqrMagnitude;
            if (count < most || count == most && cost >= score) continue;
            best = candidate.Point;
            most = count;
            score = cost;
        }
        return best;
    }

    public void Capture()
    {
        after.Clear();
        if (action.BodyPose.HasValue && !action.Finished && technique?.ActiveUse.Flight == null)
            ActionSimulation.CollectBodyContacts(binding, action, after, true);
    }

    public void Collect(CombatConstructionBatch batch, double from, double until)
    {
        if (action.Finished) return;
        if (paths != null) ResolveNodes(batch, from, until);
        if (after.Count == 0 || action.Phase != AbilityCastPhase.Active) return;
        if (!grounded && plan.Body.WeaponGround) StrikeGround(batch);
        if (action.BodyStage < 0 || !action.BodyContactEnabled || !action.AffectsActors(-1)) return;
        foreach (var target in arena.Fighters)
        {
            if (!target.Alive || caster.Allied(target)) continue;
            if (target.Weapon is { } guard && guard.Clock == Clock && guard.guardRemaining > 0 && guard.ValidSource &&
                guard.action.BodyContactEnabled && guard.action.Role(-1) == ConstructionContactRole.Barrier)
                Clash(batch, guard);
            if (!action.Impact(-1).SelectedTargetOnly || target == enemy)
                Contact(batch, target, from, until);
        }
    }

    public void Commit(double at)
    {
        if (!returned)
        {
            var move = movement.Commit(action.Age, Height, null);
            if (move.Root != caster.Foot) caster.Move(move.Root);
            before.Clear();
            if (action.BodyPose.HasValue)
                ActionSimulation.CollectBodyContacts(binding, action, before, true);
        }
        ObserveStage(at);
        var report = caster.WeaponResult;
        if (action.Age >= Preparation && !appliedSelf)
        {
            appliedSelf = true;
            if (plan.Use.SelfStatus is { } status) ApplyStatus(arena, caster, status, report);
        }
        var body = plan.Body;
        if (technique?.ActiveUse.Flight is { } flight && action.BodyPose is { } pose && released < body.StageCount &&
            action.Age >= (released == 0 ? body.ReleaseAt : body.Stages[released].From) &&
            (released == 0 || technique.ActiveUse.ReleasesEachStage)) Shoot(pose.Hand, flight, action.Age, released++);
        if (action.Finished && !returned)
        {
            returned = true;
            if ((start - caster.Foot).sqrMagnitude <= .01f) return;
            arena.Moves++;
            report?.Invoke(new SpellEvent(SpellEventKind.Arrived, caster.Foot, caster.Id, (start - caster.Foot).magnitude, direction));
        }
    }

    public void CollectFlights(double now)
    {
        if (arena.FrozenAt(caster)) return;
        if (testStrike && action.Age >= plan.Body.ActiveFrom + .025f)
        {
            testStrike = false;
            float force = 8f;
            if (ActionSimulation.FacesStrike(action, binding, enemy.Foot - caster.Foot, direction,
                    WeaponCombatProfile.For(group).Intercept, true))
                force -= Block(arena, enemy.Id, Tip, force, caster.WeaponResult);
            if (force > 0) WorldSpellCast.Strike(arena, enemy, caster, force, ElementComposition.Static.Iron, caster.Foot);
        }
        if (bow == null) return;
        float time = (float)(now - started);
        if (testFlight) Receive(arena, time);
        else Fly(arena, time, caster.WeaponResult);
        lastTime = time;
    }

    public void Publish(double now)
    {
        if (cancelled || arena.FrozenAt(caster)) return;
        float time = (float)(now - started);
        if (action.Finished && time > plan.Lifetime + 1f) stroke.Cancel();
        stroke.DrawLocal(action, binding, caster.Foot, time);
    }

    private void ApplyStatus(SubWorldCombat scene, SubWorldCombat.Fighter actor, CompiledConstructionStatus status,
        Action<SpellEvent> report)
    {
        SpellEvent result;
        if (actor.Person != null && caster.Person != null)
        {
            var receipt = ActionSimulation.ApplyDeclaredStatus(actor.Person, caster.Person, skillPower,
                status, 1f, Strength * plan.Power);
            if (!receipt.Changed) return;
            result = receipt.ToSpellResult(actor.Foot, direction, body: actor);
        }
        else
        {
            if (actor.Apply(status.Asset.id, scene.Time, status.Duration) == null) return;
            result = SpellOperations.Applied(actor, status.Asset.id, status.Duration);
        }
        scene.Applications++;
        report?.Invoke(result);
    }

    /// <summary>武器之外的地波和友方护佑沿用原构造的生效窗口、部件、接触组和实际作用。</summary>
    private void ResolveNodes(CombatConstructionBatch batch, double from, double until)
    {
        foreach (var path in paths.Paths)
        {
            var shape = path.To;
            int node = shape.Node;
            if (node < 0 || !action.AffectsActors(node)) continue;
            bool hostile = action.Impact(node).Targets == Core.Skills.Usage.SkillUseTargetRelation.Hostile;
            int groupId = action.ContactGroup(node);
            foreach (var actor in arena.Fighters)
            {
                if (hostile ? caster.Allied(actor) : actor != caster) continue;
                if (!actor.Alive || triggered.Contains((groupId, actor.Id))) continue;
                var body = BodyAt(actor, until, true);
                var prior = path.Continuous ? BodyAt(actor, from, false) : body;
                if (!AbilityPairSweep.Find(path.From, shape, prior, body, out float at, out Vector3 point, out _)) continue;
                if (!path.Continuous) at = 1f;
                Vector3 foot = Vector3.Lerp(prior.A, body.A, at);
                if (!arena.ClearPath(Vector3.Lerp(caster.Foot, predicted, at), foot)) continue;
                if (plan.Nodes[node].GroundActorsOnly)
                {
                    Vector2 centre = action.ContactOrigin(node);
                    if (actor.Foot.z > .09f || arena.Wall(Vector2Int.FloorToInt(centre)) || !arena.ClearPath(centre, foot)) continue;
                }
                batch.Offer(at, caster.Id, node, () => Confirm(actor, node, groupId, shape, point, at));
            }
        }
    }

    private void StrikeGround(CombatConstructionBatch batch)
    {
        float earliest = float.PositiveInfinity;
        Vector3 contact = default;
        bool indexed = false;
        for (int i = 0; i < after.Count; i++)
        {
            var shape = after[i];
            if (Mathf.Min(shape.A.z, shape.B.z) > shape.Radius) continue;
            bool continuous = AbilityPredictionPaths.ReadStart(before, i, shape, ref indexed, out var begin);
            Check(begin.A, shape.A);
            Check(begin.B, shape.B);
            void Check(Vector3 a, Vector3 b)
            {
                if (b.z > shape.Radius) return;
                float at = !continuous || !wasActive ? 1f : a.z <= begin.Radius ? 0f :
                    Mathf.InverseLerp(a.z - begin.Radius, b.z - shape.Radius, 0f);
                if (at >= earliest) return;
                var point = Vector3.Lerp(a, b, at);
                if (arena.Wall(Vector2Int.FloorToInt(point))) return;
                earliest = at;
                contact = new Vector3(point.x, point.y);
            }
        }
        if (float.IsInfinity(earliest)) return;
        batch.Offer(earliest, caster.Id, action.BodyStage, () =>
        {
            if (!ValidSource || grounded) return;
            grounded = true;
            stroke.CaptureGroundImpact(contact, direction, action.Age);
            if (technique?.ActiveUse.GroundImpact is { } wave)
                wave.Release(arena, caster, technique, Strength, contact, direction, Clock, PushTime, caster.WeaponResult);
            else caster.WeaponResult?.Invoke(new SpellEvent(SpellEventKind.Ground, contact, direction: direction,
                ground: SpellGroundFootprint.Circle(contact, stroke.GroundRadius, direction)));
        });
    }

    /// <summary>演武和真实来袭都扫过当前防御面，先求接触，再按先后顺序支付。</summary>
    internal bool Guard(Vector3 startPoint, Vector3 endPoint, float radius, out float fraction)
    {
        fraction = float.PositiveInfinity;
        if (!ValidSource || guardRemaining <= 0 || !action.BodyContactEnabled ||
            action.Role(-1) != ConstructionContactRole.Barrier || action.BodyPose is not { } pose) return false;
        Vector3 towards = (startPoint - endPoint).normalized;
        Vector3 normal = WeaponCombatProfile.For(group).Intercept ? binding.GuardNormal(pose) : direction;
        if (Vector3.Dot(normal, towards) < plan.Body.Guard.MinimumDot) return false;
        var startShape = new AbilityCapsule(0, startPoint, startPoint, radius, "iron");
        var endShape = new AbilityCapsule(0, endPoint, endPoint, radius, "iron");
        return ActionSimulation.SweepGuard(startShape, endShape, before, ref fraction, out _);
    }

    internal float BlockAmount(float force) => Mathf.Min(guardRemaining, force);

    /// <summary>只产生实际拦下的额度，携带真实来袭者供后招认领。</summary>
    internal float Block(SubWorldCombat scene, long attacker, Vector3 point, float force, Action<SpellEvent> report)
    {
        float spent = ActionSimulation.SpendGuard(action, ref guardRemaining, point, force);
        if (spent <= 0) return 0;
        ActionSimulation.RespondToBodyResult(action, movement, guardRemaining <= 0f
            ? BodyActionResult.Blocked : BodyActionResult.Contact);
        scene.Intercepts++;
        stroke.HitLocal(point, direction, action.Age, action.BodyStage, true, guardRemaining <= 0);
        report?.Invoke(new SpellEvent(SpellEventKind.Blocked, point, attacker, spent, direction,
            SpellSubject.Actor, guardHeld: spent >= force));
        return spent;
    }

    /// <summary>演武只布置一支来箭，沿用正式投射物的墙、护面与人物接触顺序。</summary>
    private void Receive(SubWorldCombat scene, float time)
    {
        bow.Begin(time);
        if (time >= Preparation && incoming != default)
        {
            var next = Vector3.MoveTowards(incoming, caster.Foot + Vector3.forward * .55f, (time - lastTime) * 14f);
            PatchKnightArrowFollows.DrawWake(bow,next,incoming,Vector2.left,default,false,null,0,time,scene.Casts.Ink);
            SceneFlight.Sweep(scene, enemy, incoming, next, .09f, 8f, 0, (victim, point) =>
            {
                incoming = default;
                if (victim != null) WorldSpellCast.Strike(scene, enemy, victim, 8f, ElementComposition.Static.Iron, point);
            });
            if(incoming!=default)incoming=next;
        }
        bow.Publish();
    }

    /// <summary>每个动作子段只使用对应时段的受击者位置，避免重复扫过整个世界步。</summary>
    private AbilityCapsule BodyAt(SubWorldCombat.Fighter target, double at, bool end)
    {
        Vector3 point = target.Foot;
        if (target.Weapon is { } other && other.Clock == Clock && !other.returned && !other.cancelled)
            point = end ? other.predicted : target.Foot;
        else if (arena.Runtime != null || target.Principal != null)
        {
            float t = 1f - (float)(arena.Time - at) / arena.Clock.Profile.fixed_step;
            point = Vector3.Lerp(target.PreviousFoot, point, t);
        }
        return ActorHitBoundary.Create(point, target.Height, target.SupportOffset);
    }

    /// <summary>双方姿态都已采集后再比较持物。护面抢在身体之前接触才会扣除这一段的余力。</summary>
    private void Clash(CombatConstructionBatch batch, KnightDuel guard)
    {
        int stage = action.BodyStage;
        if (guard.action.BodyPose is not { } pose || !action.ContactInterval(-1, stage, out float from, out float until) ||
            !guard.action.ContactInterval(-1, guard.action.BodyStage, out float raised, out float down)) return;
        float first = Mathf.Max(from, raised), last = Mathf.Min(until, down);
        if (first > last) return;
        float earliest = float.PositiveInfinity;
        Vector3 point = default;
        for (int i = 0; i < after.Count; i++)
        {
            var blade = after[i];
            bool indexed = false;
            bool moving = AbilityPredictionPaths.ReadStart(before, i, blade, ref indexed, out var startShape);
            if (!moving) startShape = blade;
            bool faceIndexed = false;
            for (int j = 0; j < guard.after.Count; j++)
            {
                var face = guard.after[j];
                bool present = AbilityPredictionPaths.ReadStart(guard.before, j, face, ref faceIndexed, out var prior);
                if (!present) prior = face;
                if (!ActionSimulation.GuardPair(action, direction, startShape, blade, moving, prior, face,
                    guard.previousNormal, guard.binding.GuardNormal(pose), guard.plan.Body.Guard.MinimumDot,
                    moving && present ? first : 1f, last, out float at, out var hit, out _, out _) || at >= earliest) continue;
                earliest = at;
                point = hit;
            }
        }
        if (float.IsInfinity(earliest) || !arena.ClearPath(caster.Foot, point)) return;
        batch.Offer(earliest, caster.Id, stage, () =>
        {
            if (!ValidSource || !guard.ValidSource || !action.BodyContactEnabled || !guard.action.BodyContactEnabled) return;
            float force = Strength * plan.Power * action.ImpactAtStage(-1, stage).DamageScale * action.BodyStrikeScale(stage);
            float spent = guard.Block(arena, caster.Id, point, force, guard.caster.WeaponResult);
            if (spent <= 0) return;
            action.ConfirmClash(-1, point, spent);
            action.ReduceBodyStrike(stage, Mathf.Max(0, force - spent) / force);
            stroke.HitLocal(point, direction, action.Age, stage, true, spent >= force);
            if (spent >= force && !ActionSimulation.RespondToBodyResult(action, movement, BodyActionResult.Blocked))
                action.ExhaustBodyStage();
        }, ContactTimeline.Order.Surface);
    }

    private void Contact(CombatConstructionBatch batch, SubWorldCombat.Fighter target, double from, double until)
    {
        int stage = action.BodyStage;
        if (struck.Contains((target.Id, stage))) return;
        var body = BodyAt(target, until, true);
        var prior = BodyAt(target, from, false);
        float earliest = float.PositiveInfinity;
        Vector3 point = default;
        bool indexed = false;
        for (int i = 0; i < after.Count; i++)
        {
            var end = after[i];
            bool continuous = AbilityPredictionPaths.ReadStart(before, i, end, ref indexed, out var begin);
            if (!continuous) begin = end;
            if (!AbilityPairSweep.Find(begin, end, prior, body, out float at, out var contact, out _)) continue;
            if (!continuous || !wasActive || priorStage != stage) at = 1f;
            if (at >= earliest || !arena.ClearPath(Vector3.Lerp(caster.Foot, predicted, at), Vector3.Lerp(prior.A, body.A, at))) continue;
            earliest = at;
            point = contact;
        }
        if (!float.IsInfinity(earliest))
            batch.Offer(earliest, caster.Id, stage, () => Confirm(target, -1, stage, default, point, earliest));
    }

    private bool ValidSource => !cancelled && caster.Weapon == this && Equipped && arena.Owns(caster) && caster.Alive;

    private void Confirm(SubWorldCombat.Fighter target, int node, int key, AbilityCapsule shape, Vector3 point, float fraction)
    {
        if (!ValidSource || !arena.Owns(target) || !target.Alive) return;
        if (node < 0 && !action.BodyContactEnabled) return;
        if (node < 0 ? !struck.Add((target.Id, key)) : !triggered.Add((key, target.Id))) return;
        var report = caster.WeaponResult;
        var impact = action.Impact(node);
        Vector2 origin = action.ContactOrigin(node);
        int stage = action.BodyStage;
        float strength = node < 0 ? action.BodyStrikeScale(stage) : action.ContactAttenuation(node, shape.Shape);
        float scale = ActionSimulation.ContactDamageScale(impact, target.Person, arena, target);
        bool weapon = node < 0 || plan.Nodes[node].BorrowedWeaponDamage;
        var payload = weapon ? (Amount: Strength * plan.Power * scale * strength, Element: impact.Element ?? ElementComposition.Static.Iron)
            : ActionSimulation.NodeDamage(action, node, impact, scale, strength);
        SpellGroundFootprint? area = null;
        if (node >= 0 && plan.Nodes[node].GroundActorsOnly)
        {
            area = SpellGroundFootprint.Circle(origin, shape.Radius, direction);
            if (groundGroups.Add(key))
            {
                stroke.CaptureGroundImpact(origin, direction, action.Age);
                report?.Invoke(new SpellEvent(SpellEventKind.Ground, origin, direction: direction, ground: area));
            }
        }
        if (warning != null) warning.Result |= target == enemy ? CombatExchangeResult.TargetContact : CombatExchangeResult.OtherContact;
        action.ConfirmContact(node, fraction, point, target.Id);
        var result = weapon ? WorldSpellCast.Strike(arena, caster, target, payload.Amount, payload.Element, point)
            : WorldSpellCast.ResolveLocal(arena, target, payload.Amount, payload.Element, skillPower, point, caster);
        if (node < 0 || result.HealthLost > 0 || result.ShieldAbsorbed > 0)
        {
            var touch = new SpellEvent(SpellEventKind.Actor, point, target.Id, direction: direction, ground: area);
            report?.Invoke(WorldSpellEffects.DamageResult(touch, direction, result, target.Foot));
        }
        Respond(arena, target, impact, result, origin, strength, Clock, report);
        if (result.HealthLost > 0 || result.ShieldAbsorbed > 0)
        {
            bool armor = target.Person == null ? target.Has(KnightTechniqueStatuses.ArmorBreak.id, arena.Time) :
                CombatStatusEffects.HasStatus(target.Person, KnightTechniqueStatuses.ArmorBreak, caster.Person);
            stroke.HitLocal(point, direction, action.Age, stage, result.HealthLost == 0, armor: armor);
        }
    }

    /// <summary>部件和手持部位按同一接触结果施加状态与受力，不让挡实触发实伤后的击退。</summary>
    private void Respond(SubWorldCombat scene, SubWorldCombat.Fighter target, CompiledConstructionImpact impact,
        DamageSettlement damage, Vector2 origin, float strength, double when, Action<SpellEvent> report)
    {
        if (!target.Alive) return;
        foreach (var status in impact.Statuses)
            if (!status.AfterDamage || damage.HealthLost > 0) ApplyStatus(scene, target, status, report);
        if (target.Allied(caster) || !target.Alive) return;
        float gap = target.Power - skillPower;
        if (target.Person != null)
        {
            ActionSimulation.ContactReactions(target.Person, caster.Person, impact, skillPower,
                out _, out _, out _, out _, receipt =>
                {
                    scene.Applications++;
                    report?.Invoke(receipt.ToSpellResult(target.Foot, direction, body: target));
                });
        }
        else
        {
            Control("stagger", ControlGroup.Balance, impact.StaggerSeconds);
            Control("bound", ControlGroup.Body, impact.BindSeconds);
        }
        Vector2 center = impact.Origin == ConstructionForceOrigin.Shape ? origin : (Vector2)caster.Foot;
        Vector2 normal = ((Vector2)target.Foot - center).normalized;
        if (normal == Vector2.zero) normal = direction;
        float response = CombatControl.Multiplier(gap, ControlGroup.Motion);
        if (damage.HealthLost > 0 || !impact.ForceAfterDamage)
        {
            Vector3 local = impact.Impulse ?? new Vector3(impact.Force, 0, impact.Launch ? impact.Lift : 0);
            if (local != Vector3.zero)
            {
                var force = ActionSimulation.ContactImpulse(normal, local * strength);
                var change = target.Person != null
                    ? ActionSimulation.AcceptedImpulse(target.Person, caster.Person, force, skillPower)
                    : force * response;
                target.Impulse(when, change, impact.SlideSeconds);
                if (target == enemy && change.z > .04f) lifted = true;
            }
        }
        if (impact.Knockback is { HasEffect: true } push)
            target.Push(when, normal * (push.Distance * response), push.Height * response, PushTime);

        void Control(string key, ControlGroup group, float duration)
        {
            if (duration <= 0) return;
            float actual = CombatControl.Duration(target.Balance, group, duration, gap, when);
            if (actual <= 0 || target.Status(key)?.Until >= when + actual) return;
            target.Apply(key, when, actual);
            target.Balance.Confirm(group, when, actual);
            scene.Applications++;
            report?.Invoke(SpellOperations.Applied(target, key, actual));
        }
    }

    public void Dispose()
    {
        if (warning != null)
        {
            warning.Result |= CombatExchangeResult.Interrupted;
            enemy.FinishWarning(warning, arena.Time, arena.Time);
            warning = null;
        }
        cancelled = true;
        bow?.Dispose();
        stroke?.Cancel();
    }
}
