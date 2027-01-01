using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat.SkillV4;

internal enum FollowPoint { Result, Ground, Caster, OriginalAim, Target, Forward, ParentAim, Post, Recipient }
internal enum FollowDirection { Result, Reverse, ToAim, PreviousForward }
internal enum FollowTarget { None, ResultObject, OriginalTarget, Caster, NearestFriend, NearestEnemy }

/// <summary>声明本形体可在真实触点独立生效，即使原本是自身术、落击或一次性术。</summary>
internal interface IWorldSpellContactFollow { }

/// <summary>仍使用自己的扫掠或动画，但可以从实际触点按给定方向离手。</summary>
internal interface IWorldSpellDirectionalFollow { }

/// <summary>跟随实际施术者的动作，即使这次由先前效果触发。</summary>
internal interface IWorldSpellSelfFollow { }

/// <summary>在受理时固定本份的特殊目标，随后按同一个实际目标结算。</summary>
internal interface IWorldSpellResolvedAim
{
    SpellShape ResolveAim(Actor caster, in ActiveAbilityTarget order, out Vector3 point);
}

internal sealed class SpellV4Follow
{
    public string Spell { get; set; }
    public SpellEventKind On { get; set; }
    public SpellRepeat Repeat { get; set; } = SpellRepeat.OncePerPart;
    public FollowPoint Origin { get; set; }
    public FollowPoint Aim { get; set; }
    public FollowDirection Direction { get; set; }
    public FollowTarget Target { get; set; }
    public FollowPoint? Fallback { get; set; }
    public float Distance { get; set; } = 5f;
    public float Offset { get; set; }
    public float Delay { get; set; }
    public float Cooldown { get; set; }
    public bool Decorate { get; set; } = true;
    public string TileOperation { get; set; }
    /// <summary>依靠实际方向起术的后招必须收到方向。</summary>
    internal bool RequireDirection;
    /// <summary>本人动作和指定受术者继续走原术的瞄准规则。</summary>
    internal bool CheckAim;

    internal static SpellV4Follow AtGround(string spell, SpellEventKind on) =>
        new() { Spell = spell, On = on, Origin = FollowPoint.Ground, Aim = FollowPoint.Ground,
            Direction = FollowDirection.PreviousForward };

    /// <summary>把已检查的事件和后招装进同一次施放。</summary>
    internal SpellAffix Build(SpellRecipe recipe, BasicSpellDefinition definition, bool oncePerCast = false,
        bool finalRoutePart = false, Func<SkillCastPayment> beginPayment = null, bool payOnSchedule = false,
        string resource = null, SpellDamageFrequency frequency = SpellDamageFrequency.Legacy)
    {
        if (!Finite(Distance) || Distance < 0f || !Finite(Offset) || !Finite(Delay) || Delay < 0f ||
            !Finite(Cooldown) || Cooldown < 0f)
            throw new ArgumentException("接续的距离、偏移或时间无效");
        if (definition.TargetMode == ActiveAbilityTargetMode.Object && Target == FollowTarget.None)
            throw new ArgumentException($"后招「{definition.Id}」需要选择对象");
        if (TileOperation != null) TileOperationV4.Get(TileOperation);

        bool commitOnSchedule = oncePerCast && !finalRoutePart && Delay == 0f;
        return new SpellAffix
        {
            AddEffects = [new EffectRule(On, effect =>
            {
                if (finalRoutePart && effect.Part.Step.FormationIndex + 1 < effect.Part.Recipe.Count) return;
                if (Delay > 0f)
                {
                    var hits = recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites ? effect.GroundHits() : null;
                    effect.Delay(Delay, continued => TryCast(continued, recipe, definition, beginPayment, hits, payOnSchedule, resource));
                }
                else TryCast(effect, recipe, definition, beginPayment, payOnSchedule: payOnSchedule, resource: resource);
            }, finalRoutePart ? SpellRepeat.OncePerPart : oncePerCast ? SpellRepeat.OncePerCast : Repeat,
                cooldown: Cooldown, matches: frequency != SpellDamageFrequency.Legacy ? SpellDamageGate.IsDamage : TileOperation == null ? null :
                result => result.Tiles?.Any(tile => tile.Operation == TileOperation) == true,
                decorations: Decorate ? SpellV4Decorations.ForFollow(recipe) : null)
            {
                Continuation = recipe,
                AtGround = Aim == FollowPoint.Ground,
                DamageFrequency = frequency,
                UsesFormationGround = commitOnSchedule && NeedsGround(recipe),
                TryApplyOnce = commitOnSchedule ? effect => TryCast(effect, recipe, definition, beginPayment, payOnSchedule: payOnSchedule, resource: resource) : null,
            }],
        };
    }

    /// <summary>接续必须等前招的落区或实际脚点收齐。</summary>
    internal bool NeedsGround(SpellRecipe recipe) =>
        recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites ||
        recipe.Source?.Kind != SpellSourceKind.Imprint && Origin == FollowPoint.Ground && Aim == FollowPoint.Ground && Offset == 0f &&
        recipe.Shape is GroundAreaV4.AreaShape or IWorldSpellGroundBurst;

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    /// <summary>根据结果安排成品的实际位置，排程成立后确认费用。</summary>
    internal bool TryCast(SpellEffectContext effect, SpellRecipe recipe, BasicSpellDefinition definition,
        Func<SkillCastPayment> beginPayment, IReadOnlyList<Vector2> hits = null, bool payOnSchedule = false,
        string resource = null, Action<SpellEvent> onReleased = null)
    {
        var world = (WorldSpellCast)effect.World;
        if ((Origin == FollowPoint.Recipient || Aim == FollowPoint.Recipient) && !effect.Result.RecipientFoot.HasValue)
            return false;
        if (RequireDirection && effect.Result.Direction.sqrMagnitude <= 1e-6f) return false;
        if (recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites && effect.Result.Ground == null) return false;
        // 阵脚先验断边，再从那一根旗的脚点找人。主界与洞天使用相同的寻找半径。
        Vector3 post = default;
        if (Origin == FollowPoint.Post && !world.Post(effect.Part, out post)) return false;
        SpellEvent query = Origin == FollowPoint.Post ? new SpellEvent(effect.Result.Kind, post) : effect.Result;
        BaseSimObject target = world.Local == null ? Select(world, query, definition) : null;
        var localTarget = world.Local == null ? null : world.SelectLocal(this, query, definition);
        Vector3? foot = localTarget?.Foot ?? (target is Actor actor ? SpatialActorPose.Foot(actor) :
            target != null ? (Vector3?)target.current_position : null);
        if (!foot.HasValue && (definition.TargetMode == ActiveAbilityTargetMode.Object ||
            Target != FollowTarget.None && !Fallback.HasValue))
        {
            world.ReportFollowRejection(effect, definition.Id, "缺少合格目标", missingTarget: true);
            return false;
        }

        Vector2 direction = Direction == FollowDirection.PreviousForward ? effect.Part.Frame.Forward :
            effect.Result.DirectionOr(effect.Part.Frame.Forward);
        if (Direction == FollowDirection.Reverse) direction = -direction;
        FollowPoint originRule = !foot.HasValue && Origin == FollowPoint.Target ? Fallback ?? Origin : Origin;
        FollowPoint aimRule = !foot.HasValue && Aim == FollowPoint.Target ? Fallback ?? Aim : Aim;
        Vector3 origin = Point(originRule, effect, world, foot, direction, effect.Result.Point);
        if (originRule == FollowPoint.Post) origin = post;
        if (originRule == FollowPoint.Recipient && !GroundCoverageV4.Clear(world, effect.Result.Point, origin, direct:true))
        {
            world.ReportFollowRejection(effect, definition.Id, "触点与脚点之间已有阻隔");
            return false;
        }
        if (CheckAim && aimRule == FollowPoint.Target && foot.HasValue &&
            !definition.WithinRange(origin,foot.Value))
        {
            world.ReportFollowRejection(effect,definition.Id,"受术者已在后招射程之外");
            return false;
        }
        Vector3 aim = Point(aimRule, effect, world, foot, direction, origin);
        // 自己量出的满程点写回地图坐标时可能向外舍入。只把这种方向点向内挪一个坐标精度，
        // 不改实际目标、玩家点选、越程编排或地图边界的准入。
        if (CheckAim && originRule == FollowPoint.Caster && aimRule == FollowPoint.Forward &&
            Distance <= definition.Range && !definition.WithinRange(origin, aim))
        {
            const float precision = 1f / (1 << 23);
            float margin = (Mathf.Abs(origin.x) + Mathf.Abs(origin.y) + 2f * Distance) * precision;
            aim = origin + (Vector3)(direction * Mathf.Max(0f,Distance - margin));
        }
        recipe = world.Allocate(recipe, effect.Part.Depth + 1);
        string permission = definition.PermissionId ?? definition.Id;
        if ((recipe.Source?.Kind != SpellSourceKind.Imprint || recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites) &&
            originRule == FollowPoint.Ground && aimRule == FollowPoint.Ground && Offset == 0f &&
            effect.Result.Ground is { } coverage)
        {
            if (GroundAreaV4.Inherit(recipe, coverage) is { } inherited)
            {
                recipe = inherited;
                origin = aim = coverage.Source;
                direction = coverage.Volume.Forward;
            }
            else if (GroundBurstV4.UsesFootprint(recipe, coverage))
            {
                direction = coverage.Volume.Forward;
                if (recipe.Arrangement?.GroundPattern == SpellGroundPattern.HitSites) hits ??= effect.GroundHits();
                if (!GroundBurstV4.TryFit(world, coverage, direction, permission, hits, ref recipe, out Vector2 centre))
                {
                    world.ReportFollowRejection(effect, definition.Id, "落区内没有可用阵位");
                    return false;
                }
                origin = aim = centre;
            }
        }
        if (world.Local == null && recipe.Shape is IWorldSpellRoute route && CheckAim &&
            !route.CanTraverse(world.Caster, origin, new ActiveAbilityTarget(null, aim,
                attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope), permission)) return false;
        if (Direction == FollowDirection.ToAim && ((Vector2)(aim - origin)).sqrMagnitude > 1e-6f)
            direction = ((Vector2)(aim - origin)).normalized;
        origin += (Vector3)(direction * Offset);
        BaseSimObject selected = definition.TargetMode == ActiveAbilityTargetMode.Point ? null : target;
        var order = new ActiveAbilityTarget(selected, aim, attackKingdom: world.AttackKingdom,
            runtimeData: world.Order.RuntimeData, worldScope: world.Order.WorldScope);
        Actor readinessActor = definition.TargetMode == ActiveAbilityTargetMode.Self && target is Actor recipient
            ? recipient : world.Caster;
        if (world.Local == null)
        {
            if (!world.AlreadyOffered(recipe) && definition.Ready?.Invoke(readinessActor) == false)
            {
                world.ReportFollowRejection(effect, definition.Id, "后招所需条件已失");
                return false;
            }
            if (CheckAim ? !definition.CanAim(world.Caster, order) :
                definition.TargetMode != ActiveAbilityTargetMode.Point && definition.AimRule?.Invoke(world.Caster, order) == false)
            {
                world.ReportFollowRejection(effect, definition.Id, "后招无法瞄准");
                return false;
            }
        }
        if (!world.Allows(origin, permission) || !world.Allows(aim, permission))
        {
            world.ReportFollowRejection(effect, definition.Id, "起手或落点已出界");
            return false;
        }
        if (world.Local == null && recipe.Shape is IWorldSpellResolvedAim resolver)
        {
            var resolved = resolver.ResolveAim(world.Caster, order, out Vector3 point);
            if (resolved == null) return false;
            origin = aim = point;
            recipe = recipe.Copy(resolved);
        }
        resource ??= world.ResourceFor(effect.Part);
        // 预付、物件和人物的后招共用一次排程。只有无身份替身从演武账户取值。
        var buyer = world.PresentAuthor;
        bool isolated = world.LocalCaster is { Person: null };
        float cost = payOnSchedule || beginPayment != null ? recipe.UpfrontCost : 0f;
        bool sealedSpell = world.SealedBalance.HasValue;
        if (sealedSpell && cost > world.SealedBalance.Value + .0001f)
        {
            world.ReportFollowRejection(effect, definition.Id, "封存余额不足");
            return false;
        }
        if (isolated || sealedSpell) beginPayment = null;
        else if (payOnSchedule && cost > 0 && buyer != null)
            beginPayment = () => Skills.ConstructionResources.TryBegin(buyer.GetExtend(), resource, cost);
        if (!sealedSpell && cost > 0 && (isolated ? world.LocalCaster.Resource < cost : buyer == null))
        {
            world.ReportFollowRejection(effect, definition.Id, "载体失效或资源不足");
            return false;
        }
        using var payment = beginPayment?.Invoke();
        if (beginPayment != null && payment == null)
        {
            world.ReportFollowRejection(effect, definition.Id, "资源预留失败");
            return false;
        }
        recipe = recipe.Copy();
        recipe.FollowPermission = permission;
        recipe.PaymentResource = resource;
        long identity = definition.TargetMode == ActiveAbilityTargetMode.Point ? 0 : localTarget?.Id ?? selected?.getID() ?? 0;
        if (world.OnFollowRelease is { } observe)
        {
            var reason = effect.Result.Kind;
            onReleased += _ => observe(definition.Id, reason);
        }
        if (!effect.Spawn(recipe, new CastAim(origin, aim, direction, identity), onReleased))
        {
            world.ReportFollowRejection(effect, definition.Id, "阵位或接续额度不合格");
            return false;
        }
        payment?.Commit();
        if (sealedSpell) world.SpendSealed(cost);
        else if (isolated) world.LocalCaster.Resource -= cost;
        world.ReportFollowAccepted(effect, definition.Id, recipe, origin, direction);
        return true;
    }

    private Vector3 Point(FollowPoint point, SpellEffectContext effect, WorldSpellCast world,
        Vector3? foot, Vector2 direction, Vector3 origin) => point switch
    {
        // 取确认事件中的脚点。伤后移步仍能避开，不能在迟发时重新追踪人物。
        FollowPoint.Recipient => effect.Result.RecipientFoot.Value,
        FollowPoint.Ground => (Vector2)effect.Result.Point,
        FollowPoint.Caster => world.Foot,
        FollowPoint.OriginalAim => world.OrderedPoint,
        FollowPoint.ParentAim => effect.Part.Step.Aim,
        FollowPoint.Target when foot.HasValue => foot.Value,
        FollowPoint.Forward => origin + (Vector3)(direction * Distance),
        _ => effect.Result.Point,
    };

    private BaseSimObject Select(WorldSpellCast world, SpellEvent result, BasicSpellDefinition definition)
    {
        if (Target == FollowTarget.None)
            return definition.TargetMode == ActiveAbilityTargetMode.Self ? world.Caster : null;
        if (Target == FollowTarget.Caster) return Accepts(world.Caster) ? world.Caster : null;
        if (Target == FollowTarget.OriginalTarget) return Accepts(world.Order.Object) ? world.Order.Object : null;
        if (Target == FollowTarget.ResultObject)
        {
            BaseSimObject found = result.Subject switch
            {
                SpellSubject.Actor => World.world.units.get(result.Target),
                SpellSubject.Object => World.world.buildings.get(result.Target),
                _ => null,
            };
            return Accepts(found) ? found : null;
        }

        bool friendly = Target == FollowTarget.NearestFriend;
        Actor chosen = null;
        float nearest = Distance * Distance;
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom);
        foreach (Actor actor in CombatTargeting.CandidateChunks(result.Point, Distance))
        {
            if (!Accepts(actor)) continue;
            bool matches = friendly ? actor == world.Caster ||
                SkillTargetRelationResolver.IsFriendly(world.Caster, actor, world.AttackKingdom) : enemies.Matches(actor);
            if (!matches) continue;
            float distance = (actor.current_position - (Vector2)result.Point).sqrMagnitude;
            if (distance > nearest || distance == nearest && chosen != null && actor.id >= chosen.id) continue;
            nearest = distance;
            chosen = actor;
        }
        return chosen;

        bool Accepts(BaseSimObject candidate) => candidate != null &&
            (candidate is not Actor actor || actor.data != null && actor.isAlive() && !actor.isRekt()) &&
            world.Allows(candidate.current_position) &&
            (definition.TargetMode == ActiveAbilityTargetMode.Point ||
             (definition.TargetMode == ActiveAbilityTargetMode.Self
                 ? candidate is Actor recipient && (recipient == world.Caster ||
                     SkillTargetRelationResolver.IsFriendly(world.Caster, recipient, world.AttackKingdom))
                 : definition.CanPrepareTarget(world.Caster, candidate, world.AttackKingdom)));
    }
}
