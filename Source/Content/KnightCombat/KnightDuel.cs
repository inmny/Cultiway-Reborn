using Cultiway.Content.Patch;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Libraries;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>将本地参演者绑定到已编译的武器动作。接触和锋势均采样同一份动作。</summary>
internal sealed partial class KnightDuel : IDisposable
{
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
    private readonly List<AbilityCapsule> nodes = new();
    private readonly HashSet<(int Group, long Target)> triggered = new();
    private Vector3 incoming;
    private float lastTime;
    /// <summary>整次动作的可用护面。只有最终选中的接触才消耗。</summary>
    private float guardRemaining;
    private readonly HashSet<int> groundGroups = new();
    private const float PushTime = .31f;
    internal float Strength = 20f;
    internal bool Finished => action.Finished && stroke.Ended && arrows.Count == 0;
    internal ActorActionId Motion => action.BodyStage >= 0 && action.BodyStage < plan.Body.StageCount &&
        plan.Body.Stages[action.BodyStage].ActorAction is { } current ? current : plan.Body.ActorAction ?? ActorActionId.Unarmed;
    internal float Preparation => plan.Body.ReleaseAt;
    internal Vector2? ActionDirection => action.ControlsBody
        ? ConstructedAbilityService.ActionDirection(action, ActorActionClips.Get(Motion), binding.Facing)
        : null;
    internal bool MirrorRestWeapon => !action.ControlsBody && caster.FacingRight != (binding.Facing.x > 0f);
    internal Vector3 Hand => action.BodyPose?.Hand ?? caster.Foot;
    internal Vector3 Tip => action.BodyPose is { } pose ? binding.WeaponAnchor(pose, stroke.Anchor) ?? pose.Hand : Hand;
    internal string Group => group;

    internal KnightDuel(KnightTechniqueAsset technique, string group, CompiledAbility plan, Transform root, SpellV4Cadence? cadence)
    {
        this.cadence = cadence;
        this.plan = plan;
        this.technique = technique;
        this.group = group;
        this.root = root;
    }

    private double started;
    private Vector3 direction;
    internal Rect Start(SubWorldCombat scene, bool shield, SubWorldCombat.Fighter performer = null,
        SubWorldCombat.Fighter target = null)
    {
        grounded = returned = appliedSelf = false;
        before.Clear();
        after.Clear();
        struck.Clear();
        triggered.Clear();
        guardRemaining = plan.Body.Guard.Capacity * plan.Power;
        groundGroups.Clear();
        lastTime = 0;
        started = scene.Time;
        scene.Casts.Enroll(() =>
        {
            if (caster.Alive && !scene.FrozenAt(caster) && caster.Weapon == this)
                Step(scene, caster.WeaponResult);
        }, () => !caster.Alive || caster.Weapon != this || Finished);
        direction = performer == null ? Vector3.right : (target.Foot - performer.Foot).normalized;
        testFlight = performer == null && plan.Body.Guard.Enabled;
        struck.Clear();
        released = 0;
        arrows.Clear();
        if (technique.ActiveUse.Flight.HasValue || testFlight) bow = new WorldSpellBrush(root, new Rect(0, 0, scene.Grid.Width, scene.Grid.Height));
        before.Clear();
        after.Clear();
        var body = plan.Body;
        var use = technique.ActiveUse.Maneuver;
        float distance = Mathf.Max(use.Min + .1f, use.Range > 0f ? use.Range * .72f : body.ContactReach * .8f);
        start = performer?.Foot ?? new Vector3(28.5f, 32.5f, 0f);
        aim = target?.Foot ?? start + direction * distance;
        bool self = technique.ActiveUse.TargetMode == Core.Skills.ActiveAbilities.ActiveAbilityTargetMode.Self;
        if (self) aim = start;
        caster = performer ?? scene.Add(start, true);
        enemy = target ?? scene.Add(self ? start + Vector3.right * 1.25f : aim, false);
        if (shield) enemy.Shield = 35f;
        binding = new BodyActionBinding(body, direction, aim, Height);
        action = NewAction();
        if (performer == null && !self && !technique.ActiveUse.Flight.HasValue && !testFlight) enemy.Move(FindOpponent());
        incoming = caster.Foot + new Vector3(Mathf.Max(2f, distance), 0, .55f);
        stroke = new KnightWeaponStroke(0, WeaponCombatProfile.For(group).Art, use.Motion);
        stroke.OpenLocal(root, start, scene);
        float width = Mathf.Max(9f, distance + 6f, body.Construction.FootworkTravel + 5f);
        width = Mathf.Max(width, (enemy.Foot - (start + aim) * .5f).magnitude * 2f + 5f);
        Vector2 span = new(width, width / 1.2f);
        return new Rect((Vector2)((start + aim) * .5f) + Vector2.up * (width * .25f) - span * .5f, span);
    }

    private AbilityCast NewAction() => new(plan, Matrix4x4.TRS(aim, Quaternion.identity, Vector3.one),
        binding.Frame(start, Height, plan.Body.Support(0)), new AbilityInputs(start, aim, direction, Height), plan.Power * Strength);

    private Vector3 FootAt(float time)
    {
        var body = plan.Body;
        body.Footwork(time, out var delta, out _);
        float? distance = body.Construction.FootworkTargetDistance > 0f
            ? Mathf.Min(Vector2.Distance(aim, start), body.Construction.FootworkTargetDistance) : null;
        Vector3 forward = ((Vector2)direction).normalized;
        return start + BodyLocomotion.ProjectStep(delta, Height, forward, Vector3.Cross(forward, Vector3.forward), distance, 1f);
    }

    /// <summary>按原动作的有效攻击段采样持物位置，只布置对手。实际出手时仍需重新扫掠。</summary>
    private Vector3 FindOpponent()
    {
        var probe = NewAction();
        Vector3 best = aim;
        float score = float.MaxValue;
        while (!probe.Finished && probe.Age < plan.Lifetime)
        {
            float dt = probe.NextStep(1f / 60);
            if (dt <= 0) break;
            var foot = FootAt(probe.Age + dt);
            probe.UpdateBody(binding.Frame(foot, Height, plan.Body.Support(probe.Age + dt)));
            probe.UpdateInputs(new AbilityInputs(foot, aim, direction, Height));
            probe.Advance(dt, aim);
            nodes.Clear();
            probe.AppendContacts(nodes, includeEnd: true);
            foreach (var node in nodes)
            {
                if (node.Node < 0 || !probe.AffectsActors(node.Node) || !plan.Nodes[node.Node].GroundedBodyRequired) continue;
                var centre = (Vector2)((node.A + node.B) * .5f);
                if (Vector2.Distance(centre, start) < .7f) centre += Vector2.right * Mathf.Min(node.Radius * .6f, .85f);
                return centre;
            }
            if (probe.Phase != AbilityCastPhase.Active || probe.BodyStage < 0 || !probe.AffectsActors(-1) ||
                probe.BodyPose is not { } pose) continue;
            after.Clear();
            ConstructedAbilityService.CollectBodyContacts(binding, probe, after, true);
            foreach (var shape in after)
            {
                Vector3 centre = (shape.A + shape.B) * .5f;
                if (centre.z < -shape.Radius || centre.z > Height + shape.Radius) continue;
                centre.z = 0;
                if (Vector2.Distance(start, centre) < .7f) continue;
                float cost = (centre - aim).sqrMagnitude;
                if (score <= cost) continue;
                best = centre;
                score = cost;
            }
        }
        after.Clear();
        return best;
    }

    private void Step(SubWorldCombat scene, Action<SpellEvent> report)
    {
        float time = (float)(scene.Time - started);
        if (action.Finished && time > plan.Lifetime + 1f) stroke.Cancel();
        var body = plan.Body;
        while (!action.Finished && action.Age + .000001f < time)
        {
            float step = action.NextStep(time - action.Age);
            if (step <= 0) break;
            Vector3 foot = FootAt(action.Age + step);
            if (scene.ClearPath(caster.Foot, foot) && !scene.Wall(Vector2Int.FloorToInt(foot))) caster.Move(foot);
            action.UpdateBody(binding.Frame(caster.Foot, Height, body.Support(action.Age + step)));
            action.UpdateInputs(new AbilityInputs(caster.Foot, aim, direction, Height));
            action.Advance(step, aim);
            if (action.Age >= Preparation && !appliedSelf)
            {
                appliedSelf = true;
                if (plan.Use.SelfStatus is { } status) ApplyStatus(scene, caster, status, report);
            }
            float interval = time - lastTime;
            float from = interval > 0 ? Mathf.Clamp01((action.Age - step - lastTime) / interval) : 1;
            float until = interval > 0 ? Mathf.Clamp01((action.Age - lastTime) / interval) : 1;
            ResolveNodes(scene, report, from, until);
            if (action.BodyPose is not { } pose) continue;
            if (technique.ActiveUse.Flight is { } flight)
            {
                if (released < body.StageCount && action.Age >= (released == 0 ? body.ReleaseAt : body.Stages[released].From) &&
                    (released == 0 || technique.ActiveUse.ReleasesEachStage)) Shoot(pose.Hand, flight, action.Age, released++);
                continue;
            }
            after.Clear();
            ConstructedAbilityService.CollectBodyContacts(binding, action, after, true);
            if (!grounded && body.WeaponGround && action.Phase == AbilityCastPhase.Active)
                StrikeGround(scene, report);
            if (action.Phase == AbilityCastPhase.Active && action.BodyStage >= 0 && action.AffectsActors(-1))
                foreach (var target in scene.Fighters)
                    if (target.Alive && !caster.Allied(target) && scene.ClearPath(caster.Foot, target.Foot))
                        Contact(scene, report, target, from, until);
            before.Clear();
            before.AddRange(after);
        }
        if (testFlight) Receive(scene, time, report);
        else if (bow != null) Fly(scene, time, report);
        lastTime = time;
        if (action.Finished && !returned && (start - caster.Foot).sqrMagnitude > .01f)
        {
            returned = true;
            scene.Moves++;
            report?.Invoke(new SpellEvent(SpellEventKind.Arrived, caster.Foot, caster.Id, (start - caster.Foot).magnitude, direction));
        }
        stroke.DrawLocal(action, binding, caster.Foot, time);
    }

    private static void ApplyStatus(SubWorldCombat scene, SubWorldCombat.Fighter actor, CompiledConstructionStatus status,
        Action<SpellEvent> report)
    {
        actor.Apply(status.Asset.id, scene.Time, status.Duration);
        scene.Applications++;
        report?.Invoke(SpellOperations.Applied(actor, status.Asset.id, status.Duration));
    }

    /// <summary>武器之外的地波和友方护佑沿用原构造的生效窗口、部件、接触组和实际作用。</summary>
    private void ResolveNodes(SubWorldCombat scene, Action<SpellEvent> report, float from, float until)
    {
        nodes.Clear();
        action.AppendContacts(nodes, includeEnd: true);
        foreach (var shape in nodes)
        {
            int node = shape.Node;
            if (node < 0 || !action.AffectsActors(node)) continue;
            var impact = action.Impact(node);
            bool hostile = impact.Targets == Core.Skills.Usage.SkillUseTargetRelation.Hostile;
            foreach (var actor in scene.Fighters)
            {
                if (hostile ? caster.Allied(actor) : actor != caster) continue;
                if (!scene.ClearPath(caster.Foot, actor.Foot)) continue;
                int groupId = action.ContactGroup(node);
                if (!actor.Alive || triggered.Contains((groupId, actor.Id))) continue;
                var prior = BodyAt(scene, actor, from);
                var body = BodyAt(scene, actor, until);
                if (!AbilityPairSweep.Find(shape, shape, prior, body, out float at, out Vector3 point, out _)) continue;
                SpellGroundFootprint? area = null;
                if (plan.Nodes[node].GroundActorsOnly)
                {
                    Vector2 centre = action.ContactOrigin(node);
                    if (actor.Foot.z > .09f || scene.Wall(Vector2Int.FloorToInt(centre)) || !scene.ClearPath(centre, actor.Foot)) continue;
                    area = SpellGroundFootprint.Circle(centre, shape.Radius, direction);
                }
                float age = action.Age;
                int stage = action.BodyStage;
                Vector2 origin = action.ContactOrigin(node);
                double when = Math.Min(scene.Time, started + lastTime + (scene.Time - started - lastTime) * Mathf.Lerp(from, until, at));
                scene.Casts.Timeline.Schedule(when, ContactTimeline.Order.Contact, caster.Id, node, () =>
                {
                    if (!scene.Owns(caster) || !caster.Alive || !scene.Owns(actor) || !actor.Alive ||
                        !triggered.Add((groupId, actor.Id))) return;
                    if (area.HasValue && groundGroups.Add(groupId))
                    {
                        stroke.CaptureGroundImpact(origin, direction, age);
                        report?.Invoke(new SpellEvent(SpellEventKind.Ground, origin, direction: direction, ground: area));
                    }
                    action.ConfirmContact(node, at, point, actor.Id);
                    var settled = WorldSpellCast.ResolveLocal(scene, actor, Strength * plan.Power * impact.DamageScale,
                        ElementComposition.Static.Earth, caster.Power, point, caster);
                    if (settled.HealthLost > 0 || settled.ShieldAbsorbed > 0)
                    {
                        var touch = new SpellEvent(SpellEventKind.Actor, point, actor.Id, direction: direction, ground: area);
                        report?.Invoke(WorldSpellEffects.DamageResult(touch, direction, settled, actor.Foot));
                        stroke.HitLocal(point, age, stage, settled.HealthLost == 0);
                    }
                    foreach (var status in impact.Statuses)
                        if (!status.AfterDamage || settled.HealthLost > 0) ApplyStatus(scene, actor, status, report);
                    if (hostile && (settled.HealthLost > 0 || !impact.ForceAfterDamage) && impact.Impulse is { } impulse)
                    {
                        actor.Push(when, (Vector2)impulse * Mathf.Max(.1f, impact.SlideSeconds),
                            Mathf.Max(0, impulse.z * .12f), PushTime);
                    }
                });
            }
        }
    }

    private void StrikeGround(SubWorldCombat scene, Action<SpellEvent> report)
    {
        foreach (var shape in after)
        {
            Vector3 point = shape.A.z < shape.B.z ? shape.A : shape.B;
            if (point.z > shape.Radius || scene.Wall(Vector2Int.FloorToInt(point))) continue;
            grounded = true;
            point.z = 0;
            float age = action.Age;
            double at = Math.Min(scene.Time, started + age);
            scene.Casts.Timeline.Schedule(at, ContactTimeline.Order.Contact, caster.Id, action.BodyStage, () =>
            {
                if (!scene.Owns(caster) || !caster.Alive) return;
                var wave = technique.ActiveUse.GroundImpact;
                var area = wave?.Area(point, direction) ?? SpellGroundFootprint.Circle(point, stroke.GroundRadius, direction);
                stroke.CaptureGroundImpact(point, direction, age);
                report?.Invoke(new SpellEvent(SpellEventKind.Ground, point, direction: direction, ground: area));
                if (wave == null) return;
                float strength = wave.Strength(technique, Strength);
                foreach (var target in scene.Fighters)
                {
                    if (!target.Alive || target.Allied(caster) ||
                        !wave.Reach(target.Foot - point, direction, target.Foot.z, out var normal, out float factor) ||
                        !scene.ClearPath(point, target.Foot)) continue;
                    var settled = WorldSpellCast.ResolveLocal(scene, target, strength * factor, ElementComposition.Static.Earth,
                        caster.Power, target.Foot, caster);
                    if (target.Alive && settled.HealthLost > 0) target.Push(at, normal * wave.Slide, 0, PushTime);
                    var hit = new SpellEvent(SpellEventKind.Actor, target.Foot, target.Id, direction: normal, ground: area);
                    report?.Invoke(WorldSpellEffects.DamageResult(hit, normal, settled, target.Foot));
                }
            });
            return;
        }
    }

    /// <summary>演武和真实来袭都扫过当前防御面，先求接触，再按先后顺序支付。</summary>
    internal bool Guard(Vector3 startPoint, Vector3 endPoint, float radius, out float fraction)
    {
        fraction = float.PositiveInfinity;
        if (guardRemaining <= 0 || action.Phase != AbilityCastPhase.Active || action.BodyPose is not { } pose) return false;
        Vector3 towards = (startPoint - endPoint).normalized;
        Vector3 normal = WeaponCombatProfile.For(group).Intercept ? binding.GuardNormal(pose) : direction;
        if (Vector3.Dot(normal, towards) < plan.Body.Guard.MinimumDot) return false;
        var startShape = new AbilityCapsule(0, startPoint, startPoint, radius, "iron");
        var endShape = new AbilityCapsule(0, endPoint, endPoint, radius, "iron");
        foreach (var shape in after)
            if (AbilityPairSweep.Find(startShape, endShape, shape, shape, out float at, out _, out _))
                fraction = Mathf.Min(fraction, at);
        return fraction <= 1;
    }

    internal float BlockAmount(float force) => Mathf.Min(guardRemaining, force);

    /// <summary>只产生实际拦下的额度，携带真实来袭者供后招认领。</summary>
    internal float Block(SubWorldCombat scene, long attacker, Vector3 point, float force, Action<SpellEvent> report)
    {
        float spent = BlockAmount(force);
        if (spent <= 0) return 0;
        guardRemaining -= spent;
        scene.Intercepts++;
        stroke.HitLocal(point, action.Age, action.BodyStage, true);
        report?.Invoke(new SpellEvent(SpellEventKind.Blocked, point, attacker, spent, direction,
            SpellSubject.Actor, guardHeld: spent >= force));
        return spent;
    }

    /// <summary>演武场空手布置的来袭物也必须穿过实际护面。</summary>
    private void Receive(SubWorldCombat scene, float time, Action<SpellEvent> report)
    {
        bow.Begin(time);
        if (time >= Preparation && incoming.x > caster.Foot.x)
        {
            var next = Vector3.MoveTowards(incoming, caster.Foot + Vector3.forward * .55f, (time - lastTime) * 14f);
            PatchKnightArrowFollows.DrawWake(bow, next, Vector2.left, default, false);
            if (Guard(incoming, next, .09f, out float at))
            {
                var point = Vector3.Lerp(incoming, next, at);
                float absorbed = Block(scene, enemy.Id, point, 8f, report);
                if (absorbed < 8f) WorldSpellCast.ResolveLocal(scene, caster, 8f - absorbed, ElementComposition.Static.Iron);
                incoming = default;
            }
            else
            {
                incoming = next;
                if (next.x <= caster.Foot.x) WorldSpellCast.ResolveLocal(scene, caster, 8f, ElementComposition.Static.Iron);
            }
        }
        bow.Publish();
    }

    /// <summary>每个动作子段只使用对应时段的受击者位置，避免重复扫过整个世界步。</summary>
    private static AbilityCapsule BodyAt(SubWorldCombat scene, SubWorldCombat.Fighter target, float fraction)
    {
        var point = scene.Runtime == null ? target.Foot : Vector3.Lerp(target.PreviousFoot, target.Foot, fraction);
        return ActorHitBoundary.Create(point, target.Height, Vector3.zero);
    }

    private void Contact(SubWorldCombat scene, Action<SpellEvent> report, SubWorldCombat.Fighter target,
        float from, float until)
    {
        int stage = action.BodyStage;
        if (struck.Contains((target.Id, stage))) return;
        var body = BodyAt(scene, target, until);
        var prior = BodyAt(scene, target, from);
        float earliest = float.PositiveInfinity;
        Vector3 point = default;
        foreach (var end in after)
        {
            var begin = end;
            foreach (var previous in before)
                if (previous.Shape == end.Shape) { begin = previous; break; }
            if (!AbilityPairSweep.Find(begin, end, prior, body, out float at, out var contact, out _) ||
                at >= earliest) continue;
            earliest = at;
            point = contact;
        }
        if (float.IsInfinity(earliest)) return;
        var impact = action.Impact(-1);
        float age = action.Age;
        double when = started + lastTime + (scene.Time - started - lastTime) * Mathf.Lerp(from, until, earliest);
        scene.Casts.Timeline.Schedule(Math.Min(scene.Time, when), ContactTimeline.Order.Contact,
            caster.Id, stage, Confirm);

        void Confirm()
        {
            if (!scene.Owns(caster) || !scene.Owns(target) || !caster.Alive || !target.Alive ||
                !struck.Add((target.Id, stage))) return;
            var result = WorldSpellCast.ResolveLocal(scene, target, Strength * plan.Power * impact.DamageScale,
                ElementComposition.Static.Iron, caster.Power, point, caster);
            float gap = target.Power - caster.Power;
            float stagger = CombatControl.Duration(target.Balance, ControlGroup.Balance, impact.StaggerSeconds, gap, when);
            if (stagger > 0 && target.Apply("stagger", when, stagger) != null)
                target.Balance.Confirm(ControlGroup.Balance, when, stagger);
            if ((result.HealthLost > 0 || !impact.ForceAfterDamage) && impact.Knockback is { HasEffect: true } push)
            {
                float scale = CombatControl.Multiplier(gap, ControlGroup.Motion);
                target.Push(when, ((Vector2)(target.Foot - caster.Foot)).normalized * (push.Distance * scale),
                    push.Height * scale, PushTime);
            }
            bool blocked = result.HealthLost == 0 && result.ShieldAbsorbed > 0;
            stroke.HitLocal(point, age, stage, blocked);
            var touch = new SpellEvent(SpellEventKind.Actor, point, target.Id, direction: direction);
            report?.Invoke(WorldSpellEffects.DamageResult(touch, direction, result, target.Foot));
        }
    }

    public void Dispose()
    {
        bow?.Dispose();
        stroke?.Cancel();
    }
}
