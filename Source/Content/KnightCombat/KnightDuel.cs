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
    private const float Height = 1f;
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
    private Vector3 knockedFrom, knockedTo;
    private float knockedAt, lift;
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
        triggered.Clear();
        knockedAt = -1;
        lastTime = 0;
        started = scene.Time;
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
        if (body.Construction.FootworkTargetDistance > 0f)
            delta.x *= Mathf.Min((aim - start).magnitude, body.Construction.FootworkTargetDistance);
        return start + new Vector3(delta.x, -delta.y, delta.z);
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
            binding.AppendContacts(pose, after);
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

    internal void Step(SubWorldCombat scene, Action<SpellEvent> report)
    {
        float time = (float)(scene.Time - started);
        if (knockedAt >= 0f)
        {
            float u = Mathf.Clamp01((time - knockedAt) / PushTime);
            var position = Vector3.Lerp(knockedFrom, knockedTo, u * (2f - u));
            position.z += 4f * u * (1f - u) * lift;
            if (!scene.Wall(Vector2Int.FloorToInt(position))) enemy.Move(position);
            if (u >= 1f) knockedAt = -1f;
        }
        if (action.Finished && time > plan.Lifetime + 1f) stroke.Cancel();
        var body = plan.Body;
        while (!action.Finished && action.Age + .000001f < time)
        {
            float step = action.NextStep(time - action.Age);
            if (step <= 0) break;
            Vector3 foot = FootAt(action.Age + step);
            if (!scene.Wall(Vector2Int.FloorToInt(foot))) caster.Move(foot);
            action.UpdateBody(binding.Frame(caster.Foot, Height, body.Support(action.Age + step)));
            action.UpdateInputs(new AbilityInputs(caster.Foot, aim, direction, Height));
            action.Advance(step, aim);
            if (action.Age >= Preparation && !appliedSelf)
            {
                appliedSelf = true;
                if (plan.Use.SelfStatus is { } status) ApplyStatus(scene, caster, status, report);
            }
            ResolveNodes(scene, report);
            if (action.BodyPose is not { } pose) continue;
            if (technique.ActiveUse.Flight is { } flight)
            {
                if (released < body.StageCount && action.Age >= (released == 0 ? body.ReleaseAt : body.Stages[released].From) &&
                    (released == 0 || technique.ActiveUse.ReleasesEachStage)) Shoot(pose.Hand, flight, action.Age, released++);
                continue;
            }
            after.Clear();
            binding.AppendContacts(pose, after);
            if (!grounded && body.WeaponGround && action.Phase == AbilityCastPhase.Active)
                StrikeGround(scene, report);
            if (action.Phase == AbilityCastPhase.Active && action.BodyStage >= 0 && action.AffectsActors(-1) && enemy.Alive)
                Contact(scene, report);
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
            report?.Invoke(new SpellEvent(SpellEventKind.Arrived, caster.Foot, caster.Id, (start - caster.Foot).magnitude, Vector2.right));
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
    private void ResolveNodes(SubWorldCombat scene, Action<SpellEvent> report)
    {
        nodes.Clear();
        action.AppendContacts(nodes, includeEnd: true);
        foreach (var shape in nodes)
        {
            int node = shape.Node;
            if (node < 0 || !action.AffectsActors(node)) continue;
            var impact = action.Impact(node);
            bool hostile = impact.Targets == Core.Skills.Usage.SkillUseTargetRelation.Hostile;
            var actor = hostile ? enemy : caster;
            int groupId = action.ContactGroup(node);
            if (!actor.Alive || triggered.Contains((groupId, actor.Id))) continue;
            var body = ActorHitBoundary.Create(actor.Foot, Height, Vector3.zero);
            if (!AbilityPairSweep.Find(shape, shape, body, body, out _, out Vector3 point, out _)) continue;
            triggered.Add((groupId, actor.Id));
            action.ConfirmContact(node, 1f, point, actor.Id);
            SpellGroundFootprint? area = null;
            if (plan.Nodes[node].GroundActorsOnly)
            {
                Vector2 centre = action.ContactOrigin(node);
                if (scene.Wall(Vector2Int.FloorToInt(centre))) continue;
                area = SpellGroundFootprint.Circle(centre, shape.Radius, Vector2.right);
                stroke.CaptureGroundImpact(centre, Vector2.right, action.Age);
                report?.Invoke(new SpellEvent(SpellEventKind.Ground, centre, direction: Vector2.right, ground: area));
            }
            var settled = WorldSpellCast.ResolveLocal(scene, actor, Strength * plan.Power * impact.DamageScale,
                ElementComposition.Static.Earth, caster.Power);
            if (settled.HealthLost > 0 || settled.ShieldAbsorbed > 0)
            {
                var touch = new SpellEvent(SpellEventKind.Actor, point, actor.Id, direction: Vector2.right, ground: area);
                report?.Invoke(WorldSpellEffects.DamageResult(touch, Vector2.right, settled, actor.Foot));
                stroke.HitLocal(point, action.Age, action.BodyStage, settled.HealthLost == 0);
            }
            foreach (var status in impact.Statuses)
                if (!status.AfterDamage || settled.HealthLost > 0) ApplyStatus(scene, actor, status, report);
            if (hostile && (settled.HealthLost > 0 || !impact.ForceAfterDamage) && impact.Impulse is { } impulse)
            {
                knockedAt = action.Age;
                knockedFrom = enemy.Foot;
                knockedTo = (Vector2)knockedFrom + (Vector2)impulse * Mathf.Max(.1f, impact.SlideSeconds);
                lift = Mathf.Max(0, impulse.z * .12f);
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
            float radius = stroke.GroundRadius;
            var ground = SpellGroundFootprint.Circle(point, radius, Vector2.right);
            stroke.CaptureGroundImpact(point, Vector2.right, action.Age);
            report?.Invoke(new SpellEvent(SpellEventKind.Ground, point, direction: Vector2.right, ground: ground));
            Vector2 gap = enemy.Foot - point;
            if (gap.magnitude > radius || enemy.Foot.z > .09f || technique.ActiveUse.GroundImpact == null) return;
            if (WeaponCombatProfile.For(group).Intercept && gap.normalized.x < Mathf.Cos(KnightShieldImpact.HalfAngle * Mathf.Deg2Rad)) return;
            float scale = WeaponCombatProfile.For(group).Impact ? technique.ActiveUse.Maneuver.Motion == KnightManeuver.Skyfall ? .64f : .40f
                : technique.AiDamageMultiplier;
            float force = Strength * scale * (1f - (WeaponCombatProfile.For(group).Intercept ? .27f : .35f) * gap.magnitude / radius);
            var settled = WorldSpellCast.ResolveLocal(scene, enemy, force, ElementComposition.Static.Earth);
            var hit = new SpellEvent(SpellEventKind.Actor, enemy.Foot, enemy.Id, direction: gap.normalized, ground: ground);
            report?.Invoke(WorldSpellEffects.DamageResult(hit, Vector2.right, settled, enemy.Foot));
            return;
        }
    }

    /// <summary>来袭沿对手到施术者的线段前进。只有武器接触且方向合格才消耗格挡量。</summary>
    private void Receive(SubWorldCombat scene, float time, Action<SpellEvent> report)
    {
        bow.Begin(time);
        if (time >= Preparation && incoming.x > caster.Foot.x)
        {
            var next = Vector3.MoveTowards(incoming, caster.Foot + Vector3.forward * .55f, (time - lastTime) * 14f);
            PatchKnightArrowFollows.DrawWake(bow, next, Vector2.left, default, false);
            var from = new AbilityCapsule(0, incoming, incoming, .09f, "iron");
            var to = new AbilityCapsule(0, next, next, .09f, "iron");
            incoming = next;
            var guard = plan.Body.Guard;
            if (action.Phase == AbilityCastPhase.Active && action.BodyPose is { } pose &&
                (!WeaponCombatProfile.For(group).Intercept || Vector3.Dot(binding.GuardNormal(pose), Vector3.right) >= guard.MinimumDot))
            {
                foreach (var shape in after)
                {
                    if (!AbilityPairSweep.Find(from, to, shape, shape, out _, out var contact, out _)) continue;
                    float absorbed = Mathf.Min(guard.Capacity * plan.Power, 8f);
                    scene.Intercepts++;
                    stroke.HitLocal(contact, time, action.BodyStage, true);
                    report?.Invoke(new SpellEvent(SpellEventKind.Blocked, contact, enemy.Id, absorbed,
                        Vector2.right, SpellSubject.Actor, guardHeld: absorbed >= 8f));
                    if (absorbed < 8f) WorldSpellCast.ResolveLocal(scene, caster, 8f - absorbed, ElementComposition.Static.Iron);
                    incoming = default;
                    break;
                }
            }
            if (incoming == next && next.x <= caster.Foot.x)
                WorldSpellCast.ResolveLocal(scene, caster, 8f, ElementComposition.Static.Iron);
        }
        bow.Publish();
    }

    private void Contact(SubWorldCombat scene, Action<SpellEvent> report)
    {
        int stage = action.BodyStage;
        if (struck.Contains((enemy.Id, stage))) return;
        var body = ActorHitBoundary.Create(enemy.Foot, Height, Vector3.zero);
        foreach (var end in after)
        {
            var begin = end;
            foreach (var previous in before)
                if (previous.Shape == end.Shape) { begin = previous; break; }
            if (!AbilityPairSweep.Find(begin, end, body, body, out _, out Vector3 point, out _)) continue;
            struck.Add((enemy.Id, stage));
            var impact = action.Impact(-1);
            var result = WorldSpellCast.ResolveLocal(scene, enemy, Strength * plan.Power * impact.DamageScale,
                ElementComposition.Static.Iron, caster.Power);
            float gap = enemy.Power - caster.Power;
            float stagger = CombatControl.Duration(enemy.Balance, ControlGroup.Balance, impact.StaggerSeconds, gap, scene.Time);
            if (stagger > 0 && enemy.Apply("stagger", scene.Time, stagger) != null)
                enemy.Balance.Confirm(ControlGroup.Balance, scene.Time, stagger);
            if ((result.HealthLost > 0 || !impact.ForceAfterDamage) && impact.Knockback is { HasEffect: true } push)
            {
                knockedAt = action.Age;
                knockedFrom = enemy.Foot;
                float scale = CombatControl.Multiplier(gap, ControlGroup.Motion);
                knockedTo = (Vector2)knockedFrom + ((Vector2)(knockedFrom - caster.Foot)).normalized * (push.Distance * scale);
                lift = push.Height * scale;
            }
            bool blocked = result.HealthLost == 0 && result.ShieldAbsorbed > 0;
            stroke.HitLocal(point, action.Age, stage, blocked);
            var touch = new SpellEvent(SpellEventKind.Actor, point, enemy.Id, direction: Vector2.right);
            report?.Invoke(WorldSpellEffects.DamageResult(touch, Vector2.right, result, enemy.Foot));
            break;
        }
    }

    public void Dispose()
    {
        bow?.Dispose();
        stroke?.Cancel();
    }
}
