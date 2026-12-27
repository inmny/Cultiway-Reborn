using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;
using strings;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat;

/// <summary>本场的普通攻击。持久人物可保存起手，短期参战者只在存续期间持有。</summary>
internal struct SceneMelee
{
    internal long Target;
    internal Vector3 Aim;
    internal double At;

    internal static float Reach(Fighter body, Fighter target) =>
        Mathf.Min(Mathf.Max(1f, body.Stat(S.range)), Mathf.Max(1f, body.Height + target.Height));

    internal bool Begin(SubWorldCombat scene, Fighter body, Fighter target, out double next)
    {
        next = scene.Time + .35;
        var offset = target.Foot - body.Foot;
        if (offset.magnitude > Reach(body, target) + ActorHitBoundary.Radius(target.Height) ||
            !scene.ClearPath(body.Foot, target.Foot)) return false;
        float speed = body.Stat(S.attack_speed);
        next = scene.Time + Mathf.Max(.22f, 1f / (speed > 0 ? speed : 1f));
        body.Animate(ActorActionId.Unarmed, scene.Time, .36f);
        At = scene.Time + .14;
        Target = target.Id;
        var aim = offset + target.SupportOffset - body.SupportOffset + Vector3.forward * (.5f * (target.Height - body.Height));
        Aim = aim.sqrMagnitude > .0001f ? aim.normalized : Vector3.right;
        return true;
    }

    /// <summary>出手前目标可以移开。先碰到的墙和护面优先，真正触及时再复核双方身份。</summary>
    internal void Advance(SubWorldCombat scene, Fighter owner)
    {
        if (Target == 0 || scene.FrozenAt(owner)) return;
        if (owner.Afflicted(scene.Time)) { Target = 0; return; }
        if (scene.Time < At) return;
        Fighter target = scene.Find(Target);
        Target = 0;
        if (target is not { Alive: true } || owner.Allied(target)) return;
        var start = owner.Foot + owner.SupportOffset + Vector3.forward * (.5f * owner.Height);
        var end = start + Aim * Reach(owner, target);
        var tip = new AbilityCapsule(0, start, start, .12f, null);
        var finish = new AbilityCapsule(0, end, end, .12f, null);
        var body = ActorHitBoundary.Create(target.Foot, target.Height, target.SupportOffset);
        var previous = ActorHitBoundary.Create(target.PreviousFoot, target.Height, target.SupportOffset);
        if (!AbilityPairSweep.Find(tip, finish, previous, body, out float fraction, out var point, out _)) return;
        float wall = scene.FirstWall(new SpellFlightSegment(start, end), .12f);
        if (wall <= fraction) return;
        scene.Casts.Timeline.Schedule(At, ContactTimeline.Order.Contact, owner.Id, 0, () =>
        {
            if (!scene.Owns(owner) || !scene.Owns(target) || !owner.Alive || !target.Alive || owner.Allied(target) ||
                owner.Afflicted(scene.Time) || scene.FrozenAt(owner)) return;
            float force = Mathf.Max(1f, owner.Stat(S.damage) + owner.BonusDamage);
            if (WorldSpellCast.FindSurface(scene, owner, start, end, .12f, force, out var block) && block.Fraction <= fraction)
            {
                block.Confirm();
                force -= block.Result.Amount;
            }
            if (force > 0) WorldSpellCast.Strike(scene, owner, target, force, ElementComposition.Static.Earth, point);
        });
    }
}

/// <summary>短期实体的场地任务。选敌与人物共用战术快照，位移只读本场通行数据。</summary>
internal sealed class SummonDuty : IDisposable
{
    private readonly SubWorldCombat scene;
    private readonly Fighter owner, body;
    private readonly double until;
    private double decide, ready, previous;
    private Fighter target;
    private Vector3 destination;
    private SceneMelee strike;
    private readonly List<CombatantSnapshot> choices = new();
    private readonly CombatPlanningSnapshot input = new();

    internal SummonDuty(SubWorldCombat scene, Fighter owner, Fighter body, double lifetime)
    {
        this.scene = scene;
        this.owner = owner;
        this.body = body;
        previous = scene.Time;
        until = previous + lifetime;
        owner.Leaving += Dispose;
        scene.Casts.Enroll(Advance, Finished, this);
    }

    private bool Finished() => !owner.Alive || !body.Alive || scene.Time >= until;

    private void Advance()
    {
        if (Finished()) { Dispose(); return; }
        double now = scene.Time;
        float dt = (float)(now - previous);
        previous = now;
        if (scene.FrozenAt(body)) return;
        if (scene.Runtime != null) WorldSpellCast.TickEffects(scene, body);
        if (!body.Alive) return;
        strike.Advance(scene, body);
        if (body.Afflicted(now) || body.Forced || strike.Target != 0) return;
        if (now >= decide || target is { Alive: false })
        {
            decide = now + .35;
            target = body.Opponent = Select();
            if (target != null) destination = Approach(target);
        }
        if (target == null || !target.Alive || body.Allied(target)) return;
        body.FacingRight = Visuals.ActorActionDisplay.ResolveFacing(target.Foot - body.Foot, body.FacingRight);
        if (now >= ready && strike.Begin(scene, body, target, out double next))
        {
            ready = next;
            return;
        }
        bool direct = scene.ClearPath(body.Foot, target.Foot);
        if (direct && (target.Foot - body.Foot).magnitude <= SceneMelee.Reach(body, target)) return;
        float speed = Mathf.Max(.5f, body.Stat(S.speed) * PathfindingConfig.Default.WalkSpeedScale);
        if (body.Has("slow", now)) speed *= .74f;
        var step = Vector3.MoveTowards(body.Foot, direct ? (Vector3)(Vector2)target.Foot : destination, dt * speed);
        if (scene.ClearPath(body.Foot, step)) body.Move(step);
    }

    private Fighter Select()
    {
        choices.Clear();
        foreach (var enemy in scene.Fighters)
        {
            if (!enemy.Alive || body.Allied(enemy) || (enemy.Foot - body.Foot).sqrMagnitude > 81f) continue;
            if (enemy == owner.Opponent) return enemy;
            choices.Add(enemy.Snapshot(choices.Count, enemy.Id, body, scene));
        }
        if (choices.Count == 0) return null;
        input.ActorId = body.Id;
        input.CurrentTargetId = target?.Id ?? 0;
        input.HealthRatio = (float)body.Health / body.Maximum;
        input.SelfPower = Mathf.Max(1, body.Power);
        input.Position = body.Foot;
        input.Enemies = choices.ToArray();
        return CombatPlanner.TrySelectPrimaryEnemy(input, out var picked) ? scene.Find(picked.Id) : null;
    }

    private Vector3 Approach(Fighter enemy)
    {
        if (scene.ClearPath(body.Foot, enemy.Foot)) return enemy.Foot;
        if (scene.Runtime == null) return body.Foot;
        int start = scene.Site(body.Foot), end = scene.Site(enemy.Foot);
        var routes = scene.Runtime.GroundRoutes(start, 12);
        if (!routes.Previous.ContainsKey(end)) return body.Foot;
        while (end != start && routes.Previous[end] != start) end = routes.Previous[end];
        return scene.Runtime.GetTileCenter(end);
    }

    public void Dispose()
    {
        owner.Leaving -= Dispose;
        body.Depart();
    }
}
