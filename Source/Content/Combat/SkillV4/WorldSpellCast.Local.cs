using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast
{
    /// <summary>由小世界直接持有的施放，独立于地图上的活动施放和时钟。</summary>
    internal SubWorldCombat Local { get; private set; }
    internal bool FacingRight => LocalCaster?.FacingRight ?? Caster.flip;
    internal Vector3 Foot => LocalCaster?.Foot ?? SpatialActorPose.Foot(caster);
    internal float BodyHeight => Local == null ? SpatialActorPose.Height(caster) : LocalCaster.Height;
    internal Fighter LocalCaster { get; private set; }
    internal LocalSpellModels Models { get; private set; }
    internal WorldSpellCast Opponent { get; set; }
    /// <summary>同一空间所有在场的屏障参与最早接触比较。</summary>
    internal IReadOnlyList<WorldSpellCast> Concurrent;
    private CastAim originalAim;
    private bool prepaidItem;
    internal float CasterPower => LocalCaster?.Power ?? PowerLevel ?? Caster.GetExtend().GetPowerLevel();
    private bool deflected;
    private Dictionary<SpellInstance, float> readyGuards;

    private void PrepareLocalGuard(SpellInstance part)
    {
        if (part.Recipe.GuardsOpening && part.Recipe.FormsRing && !readyGuards.ContainsKey(part))
            readyGuards.Add(part, 48f);
    }

    /// <summary>演武中的护线使用与世界相同的两端和宽度。</summary>
    private static bool GuardContact(SpellInstance member, Vector3 from, Vector3 to, float radius, out float meet)
    {
        if (member.GuardTip is not { } tip) return member.Volume.SweepPoint(from, to, radius, out meet);
        var wall = GuardLine(member, tip);
        var a = new AbilityCapsule(0, from, from, radius, null);
        var b = new AbilityCapsule(0, to, to, radius, null);
        return AbilityPairSweep.Find(a, b, wall, wall, out meet, out _, out _);
    }

    private void EndLocalGuard(SpellInstance part)
    {
        if (!readyGuards.TryGetValue(part, out var remaining)) return;
        part.RemainingForce *= remaining / 48f;
        readyGuards.Remove(part);
    }
    private double localStart;
    internal bool HasReleased => firstWaveReleased;
    internal bool Settled => runner.Completed && !brush.HasAftermath;

    /// <summary>受理整份编排后才扣除起手费用。所有后招继续交给同一个执行器。</summary>
    internal static WorldSpellCast StartLocal(SubWorldCombat local, Fighter actor, Transform root,
        SpellRecipe recipe, in CastAim aim, string id, SpellFieldIndex fields, bool prepaid = false,
        LocalSpellModels models = null)
    {
        if (!local.Owns(actor) || !actor.Alive || recipe == null || !prepaid && actor.Person == null && actor.Resource < recipe.UpfrontCost)
            return null;
        var cast = new WorldSpellCast(id, null, default, 0, null)
        {
            Id = local.NextCast(), Local = local, prepaidItem = prepaid, localStart = local.Time,
            LocalCaster = actor, originalAim = aim, Fields = fields, Models = models ?? new(), readyGuards = new()
        };
        cast.brush = cast.Own(new WorldSpellBrush(root, new Rect(0, 0, local.Grid.Width, local.Grid.Height)) { Cast = cast });
        try
        {
            if (cast.runner.Schedule(recipe, aim))
            {
                if (prepaid)
                    cast.OnReleased = () => local.UsedItems++;
                else if (actor.Person == null) actor.Resource -= recipe.UpfrontCost;
                return cast;
            }
        }
        catch
        {
            cast.Cancel();
            throw;
        }
        cast.Cancel();
        return null;
    }

    internal static WorldSpellCast ExternalLocal(SubWorldCombat scene, Transform root, SpellRecipe recipe, LocalSpellModels models,
        Fighter source = null, Fighter opponent = null, SpellFieldIndex fields = null)
    {
        source ??= scene.Fighters[0];
        opponent ??= scene.Fighters[1];
        var direction = ((Vector2)(opponent.Foot - source.Foot)).normalized;
        var aim = new CastAim(source.Foot, opponent.Foot, direction, opponent.Id);
        var cast = new WorldSpellCast("external", null, default, 0, null)
        {
            Id = scene.NextCast(), Local = scene, LocalCaster = source, Fields = fields ?? new SpellFieldIndex(), localStart = scene.Time,
            originalAim = aim, Models = models, readyGuards = new()
        };
        cast.brush = cast.Own(new WorldSpellBrush(root, new Rect(0, 0, scene.Grid.Width, scene.Grid.Height)) { Cast = cast });
        cast.externalSource = cast.runner.ExternalSource(recipe, aim);
        return cast;
    }

    internal bool BlockLocalFlight(Vector3 from, Vector3 to, float force, out Vector3 contact)
    {
        contact = to;
        if (!runner.FindBarrier(from, to, .13f, out var barrier, out float fraction)) return false;
        contact = Vector3.Lerp(from, to, fraction);
        runner.Intercept(barrier, contact, force, to - from);
        return true;
    }

    internal static bool Pulse(SubWorldCombat scene, SubWorldCombat.Fighter actor, string key, ElementComposition element)
    {
        if (!actor.Alive || actor.Status(key) is not { Damage: > 0f } status || status.Next > status.Until + .0001)
            return false;
        if (scene.Time < status.Next) return true;
        status.Next += 1;
        if (WorldSpellCast.ResolveLocal(scene, actor, status.Damage, element).HealthLost > 0) status.Pulses++;
        return true;
    }

    internal void StepLocal()
    {
        Advance((float)(Local.Time - localStart));
        if (!Ended) Present();
    }

    /// <summary>只在最早的碰撞被执行器确认时消耗对方屏障，空挥和被抢先截住都不扣容量。</summary>
    private bool LocalBarrier(SpellInstance part, Vector3 from, Vector3 to, float radius, out SpellContact contact)
    {
        contact = default;
        if (Concurrent == null) return Against(Opponent, part, from, to, radius, out contact);
        var guard = Local.FindGuard?.Invoke(LocalCaster, from, to, radius, part.ContactForce);
        bool found = guard.HasValue;
        contact = guard.GetValueOrDefault();
        foreach (var cast in Concurrent)
        {
            if (cast == this || cast.LocalCaster.Allied(LocalCaster) ||
                !Against(cast, part, from, to, radius, out var next) || found && next.Fraction >= contact.Fraction) continue;
            contact = next;
            found = true;
        }
        return found;
    }

    private bool Against(WorldSpellCast opponent, SpellInstance part, Vector3 from, Vector3 to, float radius, out SpellContact contact)
    {
        contact = default;
        var other = opponent?.runner;
        if (other == null) return false;
        bool found = other.FindBarrier(from, to, radius, out var barrier, out float at);
        bool preparing = false;
        foreach (var pair in opponent.readyGuards)
        {
            if (pair.Key.Ended || pair.Value <= 0f || !GuardContact(pair.Key, from, to, radius, out float meet) ||
                found && meet >= at) continue;
            barrier = pair.Key;
            at = meet;
            preparing = found = true;
        }
        if (!found) return false;
        var point = Vector3.Lerp(from, to, at);
        var direction = part.Frame.Forward;
        var kind = (part.Queries & SpellEventKind.Blocked) != 0 ? SpellEventKind.Blocked : SpellEventKind.Obstacle;
        float amount = Mathf.Min(preparing ? opponent.readyGuards[barrier] : barrier.Barrier, part.ContactForce);
        contact = new SpellContact(at, new SpellEvent(kind, point, amount: amount, direction: direction), () =>
        {
            if (preparing)
            {
                opponent.readyGuards[barrier] -= amount;
                other.Emit(barrier, new SpellEvent(SpellEventKind.Intercepted, point, amount: amount, direction: -direction));
                return;
            }
            other.Intercept(barrier, point, part.ContactForce, -direction);
            if (deflected || !barrier.Recipe.Reflects || amount <= 0) return;
            var reply = part.Recipe.Copy();
            reply.Source = null;
            reply.Origin = SpellOrigins.AtSource;
            reply.Windup = 0;
            reply.Trajectory = SpellTrajectories.ToAim(.38f);
            reply.Duration = .38f;
            if (!other.Schedule(reply, new CastAim(point, LocalCaster.Foot, -direction, LocalCaster.Id))) return;
            opponent.deflected = true;
            other.Emit(barrier, new SpellEvent(SpellEventKind.Reflected, point, LocalCaster.Id, amount, -direction));
        });
        return true;
    }

    private readonly struct TargetRule(SpellRecipe recipe)
    {
        internal readonly RecipientChange Recipient = RecipientChange.For(recipe);
        internal readonly SpellEventKind Events = RecipeComposer.AvailableEvents(recipe);
        internal readonly bool Friendly = FriendlyTarget(recipe);
    }

    private Dictionary<SpellRecipe, TargetRule> targetRules;

    internal static bool FriendlyTarget(SpellRecipe recipe)
    {
        if (RecipientChange.For(recipe) is { } change) return change.Friendly;
        var events = RecipeComposer.AvailableEvents(recipe);
        if ((events & SpellEventKind.Damage) != 0) return false;
        return recipe.Relation == Core.Skills.Usage.SkillUseTargetRelation.Friendly ||
            (events & (SpellEventKind.Healed | SpellEventKind.ResourceRestored)) != 0;
    }

    private void CollectLocal(SpellInstance part, SpellEventKind query, SpellVolume first, SpellVolume last,
        Vector3 from, in SpellFrame next, List<SpellContact> contacts)
    {
        if (part.Recipe.NeedsWall && Local.Structure is { } wall &&
            Vector2.Distance(next.Position, wall.Foot) <= .55f && next.Position.z <= 1.35f)
        {
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, next.Position, wall.Id,
                direction: -next.Forward, subject: SpellSubject.Object)));
            return;
        }
        if (part.Step.Shape is ISceneSweep sweep)
        {
            sweep.SweepLocal(this, part, next, contacts);
            return;
        }
        Vector3 to = next.Position;
        // 贴地出手后由法体内部推进的波前，沿当前施放的局部朝向扫掠。
        if (part.Recipe.AfterTravel > 0 && part.Recipe.Duration <= .011f &&
            part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still &&
            (query & SpellEventKind.Actor) != 0 && part.Step.Shape is not (ISpellTravel or GroundAreaV4.AreaShape) &&
            !part.Recipe.WornProtection && last.Reach < Vector2.Distance(part.Step.Origin, part.Step.Aim))
        {
            if (next.LandedAge < 0) return;
            var launch = part.Step.Origin;
            float reach = Mathf.Min(part.Recipe.Range, Vector2.Distance(launch, part.Step.Aim));
            float speed = Mathf.Max(1f, reach / Mathf.Max(.05f, part.Recipe.AfterTravel * .65f));
            Vector3 oldOffset = (Vector3)part.Step.Forward * Mathf.Clamp(part.Frame.LandedAge * speed, 0f, reach);
            Vector3 offset = (Vector3)part.Step.Forward * Mathf.Clamp(next.LandedAge * speed, 0f, reach);
            first = new SpellVolume(first.Centre + oldOffset, first.Half, first.Forward, first.Round);
            last = new SpellVolume(last.Centre + offset, last.Half, last.Forward, last.Round);
            from += oldOffset;
            to += offset;
        }
        if (part.Step.Shape is ISpellPartArt) brush.ContinueArt<IDisposable>(part.Step.Index);
        if (((query | part.Queries) & (SpellEventKind.Obstacle | SpellEventKind.Blocked)) != 0 &&
            LocalBarrier(part, from, to, Mathf.Max(SpellScale.Horizontal(first.Half), SpellScale.Horizontal(last.Half)), out var barrier)) contacts.Add(barrier);
        if ((query & SpellEventKind.Obstacle) != 0)
        {
            float at = FindFlightWall(from, to, Mathf.Max(first.Half.z, last.Half.z), part.Step.FollowPermission);
            if (at <= 1f) contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle,
                Vector3.Lerp(from, to, at), direction: next.Forward)));
        }
        if (part.Recipe.WornProtection)
        {
            if (next.Progress >= 1f && !part.HasTouched(LocalCaster.Id) && (LocalCaster.Foot - to).sqrMagnitude < .25f)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, LocalCaster.Foot, LocalCaster.Id)));
            return;
        }
        if ((query & SpellEventKind.Split) != 0 && next.Progress >= 1f)
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Split, to, direction: next.Forward)));
        if ((query & SpellEventKind.ObjectContact) != 0 && Local.Structure is { } building)
        {
            var point = building.Foot + Vector3.forward * Mathf.Clamp(last.Centre.z - building.Foot.z, 0, 2);
            if (first.SweepPoint(point, point - (to - from), .65f, out float at))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.ObjectContact, point, building.Id, direction: next.Forward)));
        }
        if (part.Step.Shape is ISpellTravel)
        {
            var cell = Vector2Int.FloorToInt(to);
            if (Local.Wall(cell) && to.z < 1.35f)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, LocalCaster.Foot, LocalCaster.Id)));
                return;
            }
            LocalCaster.Move(to);
            if (next.Progress >= 1f && part.Frame.Progress < 1f)
            {
                if ((query & SpellEventKind.Ground) != 0 && first.Bottom <= 0f)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, to, direction: next.Forward)));
                if ((query & SpellEventKind.Arrived) != 0)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, to, LocalCaster.Id,
                        Vector2.Distance(to, part.Step.Origin), next.Forward)));
            }
            return;
        }
        if ((query & SpellEventKind.Arrived) != 0 && part.Recipe.AfterTravel <= 0 && next.Progress >= 1f && part.Frame.Progress < 1f)
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, to, direction: next.Forward)));
        if ((query & SpellEventKind.Actor) == 0) return;
        targetRules ??= new();
        if (!targetRules.TryGetValue(part.Recipe, out var rule))
            targetRules.Add(part.Recipe, rule = new TargetRule(part.Recipe));
        var recipient = rule.Recipient;
        bool friendly = rule.Friendly;
        if ((rule.Events & SpellEventKind.Braked) != 0 &&
            (part.Step.TargetId == LocalCaster.Id || part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource))
        {
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, LocalCaster.Foot, LocalCaster.Id)));
            return;
        }
        foreach (var target in Local.Fighters)
        {
            if (!target.Alive || (target.Allied(LocalCaster)) != friendly) continue;
            if (friendly && target == LocalCaster && part.Step.TargetId != LocalCaster.Id) continue;
            if (recipient != null && (target.Id != part.Step.TargetId || next.Progress < 1f)) continue;
            if (recipient != null && Vector2.Distance(target.Foot, to) <= .42f && Mathf.Abs(target.Foot.z - to.z) <= 1f)
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, to, target.Id, direction: next.Forward)));
                continue;
            }
            Vector3 foot = target.Foot;
            // 贴地法体扫脚点，高处的弹道扫胸口和头部之间最近的一点。
            float height = target.Height;
            float closest = Mathf.Clamp(last.Centre.z - foot.z, .08f * height, .92f * height);
            Vector3 previous = Local.Runtime == null ? foot : target.PreviousFoot;
            if (SweepBody(first, last, from, to, target.Id, previous + Vector3.forward * (closest - .5f * height),
                    height, foot - previous) is { } hit) contacts.Add(hit);
        }
    }

    /// <summary>人物的胶囊近似、相对位移和触点排序在两个世界相同。</summary>
    private static SpellContact? SweepBody(SpellVolume first, SpellVolume last, Vector3 from, Vector3 to, long id,
        Vector3 foot, float height, Vector3 movement = default)
    {
        Vector3 body = foot + Vector3.forward * (height * .5f);
        float thickness = Mathf.Min(.42f, height * .5f);
        if (!first.SweepPoint(body, body + movement - (to - from), thickness, out float at))
        {
            if (!last.SweepPoint(body + movement, body + movement, thickness, out _)) return null;
            at = 1f;
        }
        return new SpellContact(at, new SpellEvent(SpellEventKind.Actor, Vector3.Lerp(from, to, at), id));
    }

    /// <summary>动作统一取本场受击胶囊，后续刃面、锤头和火舌的计算共用。</summary>
    internal void CaptureBodies(Vector2 centre, float radius, HashSet<long> excluded,
        List<CombatTargeting.TargetBody> bodies, long named = 0)
    {
        if (Local == null)
        {
            var enemies = new CombatTargeting.CastEnemies(caster.id, AttackKingdom ?? caster.kingdom, named);
            CombatTargeting.CaptureBodies(centre, radius, enemies, excluded, bodies);
            return;
        }
        bodies.Clear();
        foreach (var target in LocalTargets(centre, radius + 1f))
            if (!excluded.Contains(target.Id)) bodies.Add(new CombatTargeting.TargetBody(target.Id, target.Height,
                ActorHitBoundary.Create(target.Foot, target.Height, default)));
    }

    /// <summary>只向表面类动作提供本场能受地面作用的脚点。</summary>
    internal IEnumerable<(long Id, Vector3 Foot)> GroundTargets(Vector2 centre, float radius, bool dry, long named = 0)
    {
        if (Local != null)
        {
            foreach (var target in LocalTargets(centre, radius))
                if (!dry || target.Foot.z <= .03f && !Local.Wet(Vector2Int.FloorToInt(target.Foot)))
                    yield return (target.Id, target.Foot);
            yield break;
        }
        var enemies = new CombatTargeting.CastEnemies(caster.id, AttackKingdom ?? caster.kingdom, named);
        foreach (Actor target in CombatTargeting.EnemiesAround(centre, radius, enemies))
            if (!dry || !target.isInAir() && !target.isAffectedByLiquid())
                yield return (target.id, SpatialActorPose.Foot(target));
    }

    /// <summary>演武中的护面和墙仅截住挡点后方的近身接触，按最早接触确认一次。</summary>
    private void ClipLocalTouches(SpellInstance part, List<SpellContact> contacts)
    {
        SpellContact? blocked = null;
        for (int i = contacts.Count - 1; i >= 0; i--)
        {
            var contact = contacts[i];
            if (contact.Result.Kind != SpellEventKind.Actor) continue;
            var point = contact.Result.Point;
            Vector3 start = new(Foot.x, Foot.y, point.z);
            float wall = FindFlightWall(start, point, 0f, part.Step.FollowPermission);
            if (LocalBarrier(part, start, point, 0f, out var barrier) && barrier.Fraction < wall)
            {
                if (!blocked.HasValue || contact.Fraction < blocked.Value.Fraction)
                    blocked = new SpellContact(contact.Fraction, barrier.Result, barrier.Confirm);
            }
            else if (wall <= 1f)
            {
                if (!blocked.HasValue || contact.Fraction < blocked.Value.Fraction)
                    blocked = new SpellContact(contact.Fraction, new SpellEvent(SpellEventKind.Obstacle,
                        Vector3.Lerp(start, point, wall), direction: contact.Result.Direction));
            }
            else continue;
            contacts.RemoveAt(i);
        }
        if (blocked.HasValue) contacts.Add(blocked.Value);
    }

    internal IEnumerable<Fighter> LocalTargets(Vector2 point, float radius, bool friendly = false)
    {
        foreach (var actor in Local.Fighters)
            if (actor.Alive && (actor.Allied(LocalCaster)) == friendly &&
                ((Vector2)actor.Foot - point).sqrMagnitude <= radius * radius) yield return actor;
    }

    /// <summary>保留原作用量与穿行余力，结算完成后再交回实际扣血和吸收量。</summary>
    internal void QueueLocal(SpellEffectContext context, float amount, ElementComposition element)
    {
        SpellEvent hit = context.Result;
        float damage = amount * EffectScale * context.Part.RemainingForce;
        context.AwaitImpact(confirm => Local.Enqueue(() =>
        {
            Fighter target = Local.Find(hit.Target);
            if (!LocalCaster.Alive || target == null || !target.Alive) { confirm(default); return; }
            var settled = ResolveLocal(Local, target, damage * LocalCaster.MasteryMultiplier(element), element, LocalCaster.Power, hit.Point, LocalCaster);
            confirm(WorldSpellEffects.DamageResult(hit, context.Part.Frame.Forward, settled, target.Foot));
        }));
    }

    internal static DamageSettlement ResolveLocal(SubWorldCombat local, Fighter target, float damage,
        ElementComposition element, float power = 0f, Vector3? point = null, Fighter source = null)
    {
        if (!local.Owns(target) || !target.Alive || damage <= 0f) return default;
        if (local.ConfirmHit != null) return local.ConfirmHit(source ?? local.Attacker, target, damage, element, point);
        float gap = target.Power - power;
        bool minimum = ActorExtend.ShouldApplyMinimumDamage(damage, gap);
        damage = ActorExtend.ApplyPowerSuppression(damage, gap);
        if (damage >= 1f) damage *= ActorExtend.GetDamageReductionPassRatio(target.Armor, ref element, null);
        damage = ActorExtend.ApplyMinimumDamage(damage, minimum);
        float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref target.Shield);
        int lost = Mathf.Clamp(Mathf.RoundToInt(damage), 0, target.Health);
        target.Health -= lost;
        if (lost > 0) target.LastHit = local.Time;
        local.HealthLost += lost;
        local.Absorbed += absorbed;
        if (lost > 0) target.Injuries++;
        if (absorbed > 0)
        {
            target.Absorptions++;
            target.OnAbsorb?.Invoke(absorbed, point ?? target.Foot + Vector3.forward * .55f);
        }
        return new DamageSettlement(lost, absorbed);
    }

    private void ObserveLocal(SpellInstance part, in SpellEvent result)
    {
        switch (result.Kind)
        {
            case SpellEventKind.Released:
                if (part.Recipe.ConstructedBarrier > 0f) part.Barrier = part.Recipe.ConstructedBarrier;
                Local.Released++;
                if (part.IsFollowUp) Local.FollowUps++;
                break;
            case SpellEventKind.Intercepted: Local.Intercepts++; break;
            case SpellEventKind.Healed: Local.HealthRestored += Mathf.RoundToInt(result.Amount); break;
            case SpellEventKind.StatusApplied: Local.Applications++; break;
            case SpellEventKind.ResourceRestored: Local.Recovered += result.Amount; break;
            case SpellEventKind.ResourceDrained: Local.Drained += result.Amount; break;
            case SpellEventKind.Extinguished when result.Subject == SpellSubject.Actor:
            case SpellEventKind.StatusCleared: Local.Purged++; break;
            case SpellEventKind.WaterReached when result.Subject == SpellSubject.Actor && result.Target > 0:
            case SpellEventKind.Pulled:
            case SpellEventKind.Braked:
            case SpellEventKind.Arrived when result.Target > 0: Local.Moves++; break;
        }
    }

    internal Fighter SelectLocal(SpellV4Follow follow, SpellEvent hit, BasicSpellDefinition definition)
    {
        Fighter target = follow.Target switch
        {
            FollowTarget.Caster => LocalCaster,
            FollowTarget.ResultObject when hit.Subject == SpellSubject.Actor => Local.Find(hit.Target),
            FollowTarget.OriginalTarget => Local.Find(originalAim.TargetId),
            FollowTarget.NearestEnemy or FollowTarget.NearestFriend => Nearest(),
            _ => definition.TargetMode == ActiveAbilityTargetMode.Self ? LocalCaster : null
        };
        if (target is { Alive: false }) target = null;
        if (target == null) return null;
        bool friendly = target.Allied(LocalCaster);
        if (definition.TargetMode == ActiveAbilityTargetMode.Self && !friendly ||
            definition.TargetMode == ActiveAbilityTargetMode.Object &&
            (definition.Relation == Core.Skills.Usage.SkillUseTargetRelation.Hostile && friendly ||
             definition.Relation == Core.Skills.Usage.SkillUseTargetRelation.Friendly && !friendly)) return null;
        return target;

        Fighter Nearest()
        {
            Fighter best = null;
            float distance = follow.Distance * follow.Distance;
            foreach (var other in LocalTargets(hit.Point, follow.Distance, follow.Target == FollowTarget.NearestFriend))
            {
                float gap = (other.Foot - hit.Point).sqrMagnitude;
                if (gap > distance) continue;
                best = other;
                distance = gap;
            }
            return best;
        }

    }

    internal Vector3 OrderedPoint => Local == null ? order.Position : originalAim.Target;
}
