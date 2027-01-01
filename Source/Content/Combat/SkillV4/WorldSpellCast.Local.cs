using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellCast : ISpellBodySupport
{
    /// <summary>载体在本界的支撑点。器物和反射拥有自己的出口。</summary>
    Vector3 ISpellBodySupport.SupportOffset => independent || reflectionCount != 0 || PowerLevel.HasValue ? default :
        LocalCaster?.SupportOffset ?? (caster == null ? default : RidingSystem.Offset(caster, BodyHeight));

    /// <summary>由小世界直接持有的施放，独立于地图上的活动施放和时钟。</summary>
    internal SubWorldCombat Local { get; private set; }
    internal bool FacingRight => LocalCaster?.FacingRight ?? Caster?.flip ?? true;
    internal Vector3 Foot => LocalCaster?.Foot ?? (independent ? anchor : SpatialActorPose.Foot(caster));
    /// <summary>当前世界发生实际接触的人物。局部编号与主世界编号可能相同，禁止跨表回退。</summary>
    internal Actor ContactPerson(long target)
    {
        if (Local == null) return World.world.units.get(target);
        return Local.Find(target) is { Alive: true } person ? person.Person : null;
    }

    /// <summary>离手后本人若已换层，只使用出手时固定的强度。</summary>
    internal Actor PresentAuthor => Local == null ? Caster : LocalCaster is { Active: true } ? LocalCaster.Person : null;

    internal float BodyHeight => LocalCaster?.Height ?? (independent ? 0 : SpatialActorPose.Height(caster));
    internal Fighter LocalCaster { get; private set; }
    internal LocalSpellModels Models { get; private set; }
    /// <summary>离手的成员可继续飞行，持有者失效时禁止继续准备。</summary>
    internal override bool CanAdvance => Local == null ? base.CanAdvance :
        !Local.Closed && (Local.Owns(LocalCaster) && LocalCaster.Alive || HasReleased);

    private CastAim originalAim;
    private bool prepaidItem;
    /// <summary>本人付费时在起手前冻结。与外物封存值分开，避免改变支付和在途存档。</summary>
    private float? fundedPower;

    /// <summary>在编排范围与前摇前记录本人的供力。器物、演武和无主法术沿用已有来源。</summary>
    private void BindPower(Actor person, string resource)
    {
        if (person == null || PowerLevel.HasValue || resource == null) return;
        FundingResource = resource;
        var owner = person.GetExtend();
        fundedPower = Ways.Power(owner, Ways.Source(resource));
        capacity = order.WorldScope != null ? 1 : BattleSpellScale.Capacity(owner, resource);
    }

    /// <summary>反射和封存优先，分段自付的后招另核本人的路数。</summary>
    internal float CasterPower => PowerLevel ?? fundedPower ?? LocalCaster?.Power ?? Caster?.GetExtend().GetPowerLevel() ?? 0;

    /// <summary>后招有独立的供力者时按自己的支付通道判定。</summary>
    internal float PowerFor(SpellInstance part)
    {
        if (PowerLevel.HasValue || part.Recipe.PaymentResource is not { } id || id == FundingResource ||
            PresentAuthor is not { } owner) return CasterPower;
        return Ways.Power(owner.GetExtend(), Ways.Source(id));
    }
    /// <summary>只有实际反回法体的施放才建表。以新阵位为键，同一施放的其他成员不继承反照标记。</summary>
    private Dictionary<int, SpellFlightArchive.Borrowed> returns;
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
    internal bool HasReleased => firstWaveReleased;
    internal bool Settled => Ended || runner.Completed && !brush.HasAftermath;

    /// <summary>受理整份编排后才扣除起手费用。所有后招继续交给同一个执行器。</summary>
    internal static WorldSpellCast StartLocal(SubWorldCombat local, Fighter actor, Transform root,
        SpellRecipe recipe, in CastAim aim, string id, SpellFieldIndex fields, bool prepaid = false,
        LocalSpellModels models = null, float? power = null, string resource = null, SpellFlightArchive.Support extra = null)
    {
        if (!local.Owns(actor) || !actor.Alive || recipe == null || !SpellPort.InScene(recipe) || !prepaid && actor.Person == null && actor.Resource < recipe.UpfrontCost)
            return null;
        var cast = new WorldSpellCast(id, null, default, 0, power, localCaster: actor)
        {
            Id = local.NextCast(), Local = local, prepaidItem = prepaid, support = extra,
            originalAim = aim, Fields = fields, Models = models ?? new(), readyGuards = new()
        };
        cast.BindPower(actor.Person, resource);
        cast.brush = cast.Own(new WorldSpellBrush(root, new Rect(0, 0, local.Grid.Width, local.Grid.Height)) { Cast = cast });
        try
        {
            if (cast.runner.Schedule(recipe, aim))
            {
                if (prepaid)
                    cast.OnReleased = _ => { if (!cast.detached) local.UsedItems++; };
                else if (actor.Person == null) actor.Resource -= recipe.UpfrontCost;
                cast.Enroll(local.Casts, local.Time);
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
        var cast = new WorldSpellCast("external", null, default, 0, null, localCaster: source)
        {
            Id = scene.NextCast(), Local = scene, Fields = scene.Casts.Fields,
            originalAim = aim, Models = models, readyGuards = new(), detached = true
        };
        cast.brush = cast.Own(new WorldSpellBrush(root, new Rect(0, 0, scene.Grid.Width, scene.Grid.Height)) { Cast = cast });
        cast.externalSource = cast.runner.ExternalSource(recipe, aim);
        cast.externalOpen = true;
        cast.Enroll(scene.Casts, scene.Time);
        return cast;
    }

    /// <summary>演武和真实内景用同一本地时钟结算伤害，施加和移除仍由各自状态实例决定。</summary>
    internal static bool TickEffects(SubWorldCombat scene, Fighter actor) =>
        Pulse(scene, actor, "burn", ElementComposition.Static.Fire) |
        Pulse(scene, actor, "poison", ElementComposition.Static.Poison);

    private static bool Pulse(SubWorldCombat scene, SubWorldCombat.Fighter actor, string key, ElementComposition element)
    {
        if (actor.Status(key) is not { Damage: > 0f } status) return false;
        while (actor.Alive && !status.Removed && status.Next <= status.Until + .0001d && status.Next <= scene.Time)
        {
            status.Next += 1;
            if (ResolveLocal(scene, actor, status.Damage, element).HealthLost > 0) status.Pulses++;
        }
        return actor.Alive && !status.Removed && status.Next <= status.Until + .0001d;
    }

    /// <summary>只在最早的碰撞被执行器确认时消耗对方屏障，空挥和被抢先截住都不扣容量。</summary>
    private bool LocalBarrier(SpellInstance part, Vector3 from, Vector3 to, float radius, out SpellContact contact, float? impact = null)
    {
        return FindSurface(Local, LocalCaster, from, to, radius, impact ?? part.ContactForce, out contact, this, part, impact.HasValue);
    }

    /// <summary>箭、器身和法体按同一顺序检查人物护面、待发拦截与场内屏障。</summary>
    internal static bool FindSurface(SubWorldCombat scene, Fighter source, Vector3 from, Vector3 to,
        float radius, float force, out SpellContact contact, WorldSpellCast incoming = null,
        SpellInstance part = null, bool direct = true)
    {
        var guard = scene.FindGuard(source, from, to, radius, force);
        bool found = guard.HasValue;
        contact = guard.GetValueOrDefault();
        foreach (var entry in scene.Casts.Active)
        {
            if (entry is not WorldSpellCast cast || cast == incoming || cast.Ended || cast.LocalCaster.Allied(source) ||
                !Against(cast, incoming, source, part, from, to, radius, force, direct, out var next) ||
                found && next.Fraction >= contact.Fraction) continue;
            contact = next;
            found = true;
        }
        return found;
    }

    private static bool Against(WorldSpellCast opponent, WorldSpellCast incoming, Fighter source, SpellInstance part,
        Vector3 from, Vector3 to, float radius, float force, bool direct, out SpellContact contact)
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
        Vector2 direction = part?.Frame.Forward ?? ((Vector2)(to - from)).normalized;
        var kind = part == null || (part.Queries & SpellEventKind.Blocked) != 0 ? SpellEventKind.Blocked : SpellEventKind.Obstacle;
        float amount = Mathf.Min(preparing ? opponent.readyGuards[barrier] : barrier.Barrier, force);
        contact = new SpellContact(at, new SpellEvent(kind, point, amount: amount, direction: direction), () =>
        {
            if (preparing)
            {
                opponent.readyGuards[barrier] -= amount;
                other.Emit(barrier, new SpellEvent(SpellEventKind.Intercepted, point, amount: amount, direction: -direction));
                return;
            }
            other.Intercept(barrier, point, force, -direction);
            if (direct || incoming == null || part == null || amount <= 0 || !barrier.Recipe.Reflects ||
                incoming.returns?.ContainsKey(part.Step.Index) == true ||
                !opponent.SendBack(incoming, part, new CastAim(point, source.Foot, -direction, source.Id))) return;
            other.Emit(barrier, new SpellEvent(SpellEventKind.Reflected, point, source.Id, amount, -direction));
        });
        return true;
    }

    /// <summary>本界只反回真正撞到的那一份。不代来人再次支付依托、布阵或连发。</summary>
    private bool SendBack(WorldSpellCast incoming, SpellInstance part, in CastAim aim)
    {
        var recipe = part.Recipe;
        if (recipe.SingleActivation || recipe.EffectCost > 0f || RequiresBody(part)) return false;
        var copy = Rebound(recipe);
        if (!runner.SendMember(copy, aim, part.Step.EffectShare, out int index)) return false;

        var root = SpellV4Catalog.RecipeFor(incoming.ability);
        int[] trail = null;
        bool known = root != null && SpellRunner.TryStageTrail(root, part, out trail);
        var provenance = new SpellFlightArchive.Borrowed
        {
            Ability = known ? incoming.ability : null,
            Slot = part.Step.FormationIndex, Trail = trail,
            Size = copy.Size, Potency = copy.Potency, Stability = copy.Stability
        };
        (returns ??= new()).Add(index, provenance);
        return true;
    }

    /// <summary>现场与恢复共用回程。轨迹取本次触点与来敌脚点，规模已在来招起手时分好。</summary>
    private static SpellRecipe Rebound(SpellRecipe recipe)
    {
        var reply = SpellRunner.SingleMember(recipe);
        reply.Count = 1;
        reply.Swarm = null;
        reply.Gathering = null;
        reply.FlightRoute = SpellFlightRoute.Native;
        reply.GuardsOpening = false;
        reply.Origin = SpellOrigins.AtSource;
        reply.Duration = .38f;
        reply.Trajectory = SpellTrajectories.ToAim(reply.Duration);
        reply.Allocated = true;
        return reply;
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

    private bool CollectSceneMotion(SpellInstance part, SpellEventKind query, SpellVolume first, SpellVolume last,
        Vector3 from, in SpellFrame next, List<SpellContact> contacts)
    {
        if (part.Recipe.NeedsWall && Local.Structure is { } wall &&
            Vector2.Distance(next.Position, wall.Foot) <= .55f && next.Position.z <= 1.35f)
        {
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, next.Position, wall.Id,
                direction: -next.Forward, subject: SpellSubject.Object)));
            return true;
        }
        if (part.Step.Shape is ISceneSweep sweep)
        {
            sweep.SweepLocal(this, part, next, contacts);
            return true;
        }
        Vector3 to = next.Position;
        if (part.Recipe.WornProtection)
        {
            if (next.Progress >= 1f && !part.HasTouched(LocalCaster.Id) && (LocalCaster.Foot - to).sqrMagnitude < .25f)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, LocalCaster.Foot, LocalCaster.Id)));
            return true;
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
                return true;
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
            return true;
        }
        if ((query & SpellEventKind.Arrived) != 0 && part.Recipe.AfterTravel <= 0 && next.Progress >= 1f && part.Frame.Progress < 1f)
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, to, direction: next.Forward)));
        return false;
    }

    /// <summary>动作统一取本场受击胶囊，后续刃面、锤头和火舌的计算共用。</summary>
    internal void CaptureBodies(Vector2 centre, float radius, HashSet<long> excluded,
        List<CombatTargeting.TargetBody> bodies, long named = 0)
    {
        if (Local == null)
        {
            var enemies = new CombatTargeting.CastEnemies(AuthorId, Side, independent ? 0 : named);
            CombatTargeting.CaptureBodies(centre, radius, enemies, excluded, bodies);
            return;
        }
        bodies.Clear();
        foreach (var target in LocalTargets(centre, radius + 1f))
            if (!excluded.Contains(target.Id)) bodies.Add(new CombatTargeting.TargetBody(target.Id, target.Height,
                ActorHitBoundary.Create(target.Foot, target.Height, target.SupportOffset)));
    }

    /// <summary>地表法体与绘制共用当地地格。空洞不可落脚，湿地与熔岩不可作为干地。</summary>
    internal bool DryFoot(Vector2 point, bool avoidBuildings)
    {
        var cell = Vector2Int.FloorToInt(point);
        if (Local == null)
        {
            var tile = World.world.GetTile(cell.x, cell.y);
            return tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false } &&
                   tile.top_type?.wall != true && Allows(tile) && (!avoidBuildings ||
                   !tile.Type.mountains && tile.top_type?.block != true && tile.building?.isAlive() != true);
        }
        if (Local.Wall(cell)) return false;
        var grid = Local.Grid;
        int index = grid.GetIndex(cell.x, cell.y);
        return !grid.GetTile(index).AirOnly && grid.GetMainType(index) is { ground: true, liquid: false, lava: false } &&
            (!avoidBuildings || !grid.GetTerrainType(index).mountains);
    }

    /// <summary>只向表面类动作提供本场能受地面作用的脚点。</summary>
    internal IEnumerable<(long Id, Vector3 Foot)> GroundTargets(Vector2 centre, float radius, bool dry, long named = 0)
    {
        foreach (var target in Opponents(centre, radius, named))
        {
            if (dry && (Local != null ? target.Foot.z > .03f || Local.Wet(Vector2Int.FloorToInt(target.Foot)) :
                target.Person.isInAir() || target.Person.isAffectedByLiquid())) continue;
            yield return (target.Id, target.Foot);
        }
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

    /// <summary>冻结该段攻击威力。离场来源和演武对象使用出手者的精通快照。</summary>
    internal GetHitEvent PrepareHit(SpellInstance part, float amount, ElementComposition element)
    {
        float damage = amount * part.Recipe.Potency * EffectScale * part.RemainingForce;
        var author = PresentAuthor;
        if (author == null && LocalCaster != null) damage *= LocalCaster.MasteryMultiplier(element);
        return CombatDamageEffects.PrepareDamage(author, damage, element, PowerFor(part), OriginFor(part));
    }

    /// <summary>直接作用沿命中点检查屏障。只在确认受阻时消耗容量。</summary>
    internal bool TryBlockImpact(SpellInstance part, Vector3 origin, Vector3 foot, float force, out Vector3 point)
    {
        if (Local == null) return FirePillarEffects.TryBlock(origin, foot, Side, AuthorId, force, out point);
        point = default;
        if (!LocalBarrier(part, origin, foot, 0f, out var contact, force)) return false;
        point = contact.Result.Point;
        contact.Confirm();
        return true;
    }

    /// <summary>同招所有部件共享，每个承受者最多一次有效偏转。</summary>
    private FortuneAction fortuneAction;

    /// <summary>同一份攻击提交到所属空间。延迟确认仍需原目标在场。</summary>
    internal void QueueHit(SpellEffectContext context, GetHitEvent damage, float scale,
        SpellEvent? recipient = null, bool report = true)
    {
        damage.Opportunity ??= fortuneAction ??= new FortuneAction();
        SpellEvent hit = recipient ?? context.Result;
        Vector2 direction = hit.DirectionOr(context.Part.Frame.Forward);
        if (Local == null)
        {
            context.AwaitImpact(confirm => CombatDamageEffects.QueueContact(damage, hit.Target, hit.Point, scale, settled =>
            {
                var actor = ContactPerson(hit.Target);
                Vector2? foot = actor?.data == null ? hit.RecipientFoot : (Vector2)SpatialActorPose.Foot(actor);
                confirm(report ? WorldSpellEffects.DamageResult(hit, direction, settled, foot) : default);
            }));
            return;
        }
        var target = Local.Find(hit.Target);
        context.AwaitImpact(confirm =>
        {
            if (!context.Part.Released && !LocalCaster.Alive || !Local.Owns(target) || !target.Alive)
            {
                return false;
            }
            using var origin = DamageResolutionContext.Enter(damage.DamageOrigin, damage.SourceScopeId);
            using var budget = new FortuneAction.Binding(damage.Opportunity);
            var settled = ResolveLocal(Local, target, damage.Damage * scale, damage.Element,
                damage.AttackerPowerLevel ?? CasterPower, hit.Point, LocalCaster);
            confirm(report ? WorldSpellEffects.DamageResult(hit, direction, settled, target.Foot) : default);
            return true;
        });
    }

    /// <summary>持械、离弦和普通近战共用实体事件。无实体的一方按本身属性结算，不能借主人的武器触发附魔。</summary>
    internal static DamageSettlement Strike(SubWorldCombat scene, Fighter source, Fighter target, float damage,
        ElementComposition element, Vector3 point)
    {
        if (!scene.Owns(source) || !scene.Owns(target) || !target.Alive || source.Allied(target) || damage <= 0f) return default;
        if (source.Person != null && target.Person != null && scene.ConfirmHit != null)
            return scene.ConfirmHit(source, target, damage, element, point, AttackType.Weapon, source.Power);
        return ResolveLocal(scene, target, damage, element, source.Principal?.Power ?? source.Power, point, source);
    }

    internal static DamageSettlement ResolveLocal(SubWorldCombat local, Fighter target, float damage,
        ElementComposition element, float? power = null, Vector3? point = null, Fighter source = null)
    {
        if (!local.Owns(target) || !target.Alive || damage <= 0f) return default;
        if (target.Person != null && local.ConfirmHit != null) return local.ConfirmHit(source ?? local.Attacker, target, damage, element, point, power: power);
        float gap = target.Power - (power ?? 0f);
        bool minimum = ActorExtend.ShouldApplyMinimumDamage(damage, gap);
        damage = ActorExtend.ReduceIncoming(damage, gap, minimum, target.Armor, ref element);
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

    /// <summary>仅演武主术订阅。反击和场景布置各有自己的施放。</summary>
    internal Action<SpellEvent> OnPrincipalEvent;
    /// <summary>实际放出后招时才把成品编号交给演武。</summary>
    internal Action<string, SpellEventKind> OnFollowRelease;

    private void ObserveLocal(SpellInstance part, in SpellEvent result)
    {
        if (!part.IsFollowUp) OnPrincipalEvent?.Invoke(result);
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
                if (gap > distance || gap == distance && best != null && other.Id >= best.Id) continue;
                best = other;
                distance = gap;
            }
            return best;
        }

    }

    internal Vector3 OrderedPoint => Local == null ? order.Position : originalAim.Target;
}
