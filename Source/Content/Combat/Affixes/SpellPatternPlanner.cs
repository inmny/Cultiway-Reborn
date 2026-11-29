using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.Affixes.SpellPatternCatalog;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>为正式施放和预览筛选阵位，安排时点，并计算总花费。</summary>
internal static class SpellPatternPlanner
{
    /// <summary>按正式施放规则预览配方，不结算耗费，也不创建施放。</summary>
    internal static SpellPatternPreview Preview(ActorExtend caster, SpellPattern recipe, in ActiveAbilityTarget target)
    {
        string error = Validate(recipe);
        if (error != null) return new([], 0f, error, []);
        if (caster?.Base?.data == null || !caster.Base.isAlive()) return new([], 0f, "需要选择施术者。", []);
        SpellPatternPlan plan = Plan(caster, recipe, target);
        if (plan == null) return new([], 0f, "当前瞄准没有有效阵位，或路线不通。", []);

        bool wall = recipe.Spell == StoneWallCast.AbilityId;
        float halfLength = wall ? StoneWallCast.HalfLength : plan.Carrier.Pattern?.HalfLength ?? 0f;
        float halfWidth = wall ? StoneWallCast.HalfWidth : plan.Carrier.Pattern?.HalfWidth ?? 0f;
        var warnings = new List<string>();
        if (recipe.Triggers is { Length: > 0 })
            warnings.Add("后续落点由实际触发位置决定，费用含接续额度。");
        if (plan.Placed < recipe.Count) warnings.Add($"场地或目标限制，{recipe.Count - plan.Placed} 个阵位空缺。");
        if (plan.Parts.Length < plan.Placed) warnings.Add($"集火合为 {plan.Parts.Length} 次作用。");
        if (plan.Sequential && recipe.Count > 1)
            warnings.Add("下一拍等上一拍收势后再起手。");
        var positions = plan.Parts.Select(part =>
        {
            SpellPatternSlot slot = part.Slot;
            Vector2 centre = part.Selected == 0 ? slot.Point : caster.Base.current_position;
            if (part.Selected != 0 && World.world.units.get(part.Selected) is { } recipient)
                centre = recipient.current_position;
            Vector2 origin = plan.Carrier.District
                ? DistrictSpellCast.LaunchPoint(recipe, plan.Origin, plan.Forward, slot)
                : recipe.Delivery == SpellPatternDelivery.Route
                    ? slot.Index > 0 ? plan.Parts[slot.Index - 1].Slot.Point : plan.Origin
                    : centre;
            return new SpellPatternPreviewSlot(slot.Index + 1, centre, part.Normal, part.Selected,
                plan.TimeAt(slot, SpellPatternPhase.Release), plan.TimeAt(slot, SpellPatternPhase.Effect),
                halfLength * slot.Scale, halfWidth * slot.Scale,
                plan.Carrier.Radius * slot.Scale, slot.Primary, slot.Power, origin);
        }).ToArray();
        if (halfLength > 0f && positions.Where((first, index) => positions.Skip(index + 1)
                .Any(second => WallsOverlap(first, second))).Any())
            warnings.Add("部分墙段相叠，会形成连续屏障。");
        return new(positions, plan.Cost, null, warnings.ToArray());
    }

    /// <summary>平行墙按实体边界提示重叠，别把两个很近的墙心误当作分立墙。</summary>
    private static bool WallsOverlap(SpellPatternPreviewSlot first, SpellPatternPreviewSlot second)
    {
        if (Mathf.Abs(Vector2.Dot(first.Normal, second.Normal)) < .999f) return false;
        Vector2 delta = first.Point - second.Point;
        return Mathf.Abs(Vector2.Dot(delta, first.Normal)) < first.HalfWidth + second.HalfWidth &&
            Mathf.Abs(delta.x * first.Normal.y - delta.y * first.Normal.x) < first.HalfLength + second.HalfLength;
    }

    /// <summary>从基础术的选取条件筛出实际位置，确定费用和彼此独立的开场顺序。</summary>
    internal static SpellPatternPlan Plan(ActorExtend caster, SpellPattern recipe, in ActiveAbilityTarget target,
        Vector2? castOrigin = null, Vector2? direction = null)
    {
        Carrier carrier = GetCarrier(recipe.Spell);
        if (!recipe.Transfer && carrier.Definition?.Ready?.Invoke(caster.Base) == false) return null;
        bool self = IsSelf(recipe);
        if (self && carrier.Definition?.TargetMode == ActiveAbilityTargetMode.Self &&
            target.Object != null && target.Object != caster.Base) return null;
        bool district = carrier.District;
        Vector2 origin = castOrigin ?? (Vector2)caster.Base.current_position;
        bool selectsActors = carrier.SelectsActors(recipe);
        Vector2 anchor = self ? origin : (selectsActors || recipe.Transfer) && target.Object is Actor anchorActor
            ? anchorActor.current_position : (Vector2)target.Position;
        bool route = recipe.Delivery == SpellPatternDelivery.Route;
        float reach = Reach(recipe);
        if (Tile(anchor) is not { } anchorTile || target.WorldScope?.IsValid() == false) return null;
        bool tileCentre = carrier.Pattern?.TileCentre == true;
        if (tileCentre) anchor = anchorTile.posV3;
        if (!(Vector2.SqrMagnitude(anchor - origin) <= reach * reach)) return null;

        Vector2 forward = direction ?? (anchor - origin).normalized;
        if (forward == Vector2.zero) forward = caster.Base.flip ? Vector2.right : Vector2.left;
        SpellPatternSlot[] slots = recipe.Arrange(origin, anchor, forward, self);
        var parts = new List<SpellPatternPart>(slots.Length);
        var assigned = new HashSet<long>();
        var visited = new HashSet<WorldTile>();
        Vector2 previous = origin;
        foreach (SpellPatternSlot arranged in slots)
        {
            Vector2 normal = Normal(slots, arranged.Index, forward, recipe.Layout);
            WorldTile tile = Tile(arranged.Point);
            if (tile == null || target.WorldScope?.Allows(recipe.Spell, tile) == false)
            {
                if (route) return null;
                continue;
            }
            SpellPatternSlot slot = tileCentre
                ? new(arranged.Index, tile.posV3, arranged.Delay, arranged.Scale, arranged.Power, arranged.Primary)
                : arranged;

            Actor selected = null;
            var aim = SpellPatternPart.Aim(target, slot.Point, selected, slot.Power);
            switch (recipe.Spell)
            {
                case Rain:
                    if ((slot.Point - anchor).sqrMagnitude > 26f * 26f ||
                        Tile(slot.Point - forward * 6f) == null) continue;
                    break;
                case StoneWallCast.AbilityId when !selectsActors:
                    if (!StoneWallCast.CanPlace(caster.Base, aim, normal, slot.Scale)) continue;
                    break;
                case DistrictSpellCast.Lightning when selectsActors:
                    selected = LightningCast.SelectDistrictTarget(caster.Base, recipe, target, slot.Point, reach, assigned);
                    if (selected == null) continue;
                    slot = new SpellPatternSlot(slot.Index, selected.current_position, slot.Delay,
                        slot.Scale, slot.Power, slot.Primary);
                    if (!DistrictSpellCast.CanPlace(recipe, origin, forward, slot, target)) continue;
                    if (recipe.Selection == SpellPatternSelection.Distinct) assigned.Add(selected.id);
                    break;
                case LightningLinkCast.AbilityId:
                case StoneSkinCast.AbilityId:
                    selected = self ? caster.Base : FindTarget(caster.Base, recipe, target, slot.Point, assigned);
                    if (selected == null || self && recipe.Status == SpellPatternStatus.Keep && !StoneSkinCast.CanStart(selected))
                        continue;
                    if (recipe.Selection == SpellPatternSelection.Distinct) assigned.Add(selected.id);
                    break;
                case WindStep:
                    if (!WindStepCast.CanTraverse(caster.Base, previous, aim, WindStep)) return null;
                    previous = slot.Point;
                    break;
                case var _ when route && carrier.Pattern?.CanTraversePart is { } traversePart:
                    if (!traversePart(caster.Base, previous, aim, slot.Index)) return null;
                    previous = slot.Point;
                    break;
                case var _ when carrier.Pattern?.CanTraverse is { } traverse:
                    if (!traverse(caster.Base, previous, aim)) return null;
                    previous = slot.Point;
                    break;
                case var _ when selectsActors || recipe.Transfer && carrier.Pattern?.CanTransfer != null:
                    selected = FindDefinedTarget(caster.Base, carrier.Definition, recipe, target, slot, normal, assigned);
                    if (selected == null) continue;
                    if (recipe.Selection == SpellPatternSelection.Distinct) assigned.Add(selected.id);
                    break;
                case var _ when carrier.Definition is { } definition:
                    if ((slot.Point - origin).sqrMagnitude > reach * reach ||
                        !CanPlace(definition, caster.Base, aim, normal) ||
                        carrier.DistinctTiles && !visited.Add(tile)) continue;
                    if (self) selected = caster.Base;
                    break;
                default:
                    if (district ? !DistrictSpellCast.CanPlace(recipe, origin, forward, slot, target) :
                        (slot.Point - origin).sqrMagnitude > reach * reach ||
                        carrier.CanPlace?.Invoke(caster.Base, aim) == false || carrier.DistinctTiles && !visited.Add(tile))
                        continue;
                    break;
            }
            parts.Add(new SpellPatternPart(slot, normal, selected?.id ?? 0L));
        }

        if (parts.Count == 0) return null;
        float partCost = parts.Sum(part => carrier.Cost * part.Slot.Scale * part.Slot.Power + ExtraCost(recipe));
        float reserve = castOrigin.HasValue ? 0f : ReserveForTriggers(recipe);
        float upfrontReserve = castOrigin.HasValue ? 0f : ReserveForTriggers(recipe, upfront: true);
        var ordered = parts.OrderBy(part => part.Slot.Delay).ThenBy(part => part.Slot.Index);
        SpellPatternPart[] scheduled = recipe.Overlap == SpellPatternOverlap.Merge
            ? ordered.GroupBy(part => part.Selected).Select(group => group.First().WithPower(group.Sum(part => part.Slot.Power))).ToArray()
            : ordered.ToArray();
        var order = recipe.Triggers is { Length: > 0 } && target.AttackKingdom == null
            ? new ActiveAbilityTarget(target.Object, target.Position, target.SelectionArea, target.ExplicitTargets,
                caster.Base.kingdom, target.RuntimeData, target.WorldScope) : target;
        return new SpellPatternPlan(caster, recipe, order, origin, anchor, forward, scheduled, carrier,
            partCost + reserve, carrier.PaysOnEffect ? upfrontReserve : partCost + upfrontReserve,
            parts.Count, castOrigin.HasValue);
    }

    /// <summary>以触发位置重新安排后续，但沿用主招来源、阵营和世界范围。</summary>
    internal static SpellPatternPlan PlanReaction(SpellPatternPlan parent, SpellTrigger rule, Vector2 origin,
        Vector2 direction, SpellResult result)
    {
        SpellPattern recipe = GetRecipe(rule.Recipe);
        var tile = Tile(origin);
        if (!DistrictSpellCast.OpenGround(tile) || parent.Target.WorldScope?.Allows(recipe.Spell, tile) == false)
            return null;
        var runtime = parent.Target.RuntimeData;
        runtime.DamageOrigin = DamageOrigin.Reaction;
        var aim = new ActiveAbilityTarget(null, origin + direction * rule.Advance, attackKingdom: parent.Target.AttackKingdom,
            runtimeData: runtime, worldScope: parent.Target.WorldScope);
        var plan = Plan(parent.Caster, recipe, aim, origin, direction);
        if (plan == null) return null;
        if (rule.FollowFront) plan.FrontContact = result.FrontContact;
        if (rule.Origin == SpellTriggerOrigin.DryBank) plan.BankApproach = result.Point;
        return plan;
    }

    private static float ExtraCost(SpellPattern recipe) =>
        (recipe.GroundHazard?.Cost ??
            (recipe.Followup == SpellPatternFollowup.WindTrace ||
             recipe.Followup == SpellPatternFollowup.Jump && recipe.Spell != LightningLinkCast.AbilityId ? 2f : 0f)) +
        (recipe.ScorchOnHit ? 2f : 0f);

    internal static float ReserveForTriggers(SpellPattern recipe, bool upfront = false) => recipe.Triggers?.Sum(rule =>
    {
        if (upfront && rule.PayOnStart) return 0f;
        var child = GetRecipe(rule.Recipe);
        int primary = child.Primary?.Length ?? 0;
        return rule.Limit * (GetCarrier(child.Spell).Cost * child.Scale *
            (child.Count - primary + primary * child.PrimaryScale * child.PrimaryPower) +
            child.Count * ExtraCost(child) + ReserveForTriggers(child, upfront));
    }) ?? 0f;

    internal static float Reach(SpellPattern recipe)
    {
        Carrier carrier = GetCarrier(recipe.Spell);
        if (recipe.Transfer && carrier.Pattern?.CanTransfer != null) return carrier.Pattern.TransferReach;
        return carrier.Reach * (recipe.Delivery == SpellPatternDelivery.Route ? recipe.Count : 1f);
    }

    internal static bool IsSelf(SpellPattern recipe) =>
        recipe.Front == SpellPatternFront.Radial && recipe.Origin == SpellPatternOrigin.Caster ||
        !recipe.Transfer && (recipe.Spell == StoneSkinCast.AbilityId ||
            GetCarrier(recipe.Spell).Definition?.TargetMode == ActiveAbilityTargetMode.Self);

    /// <summary>编排能提供独立方向，特殊地形仍走原术的判断。</summary>
    internal static bool CanPlace(BasicSpellDefinition definition, Actor caster, ActiveAbilityTarget aim, Vector2 normal) =>
        definition.CanPrepareTarget(caster, aim.Object, aim.AttackKingdom) &&
        definition.CanAim(caster, aim, definition.Pattern.CanPlace is { } canPlace ? () => canPlace(caster, aim, normal) : null);

    /// <summary>从阵位附近取原术能选的最近对象，依次提交给预览和实际施放。</summary>
    private static Actor FindDefinedTarget(Actor source, BasicSpellDefinition definition, SpellPattern recipe,
        ActiveAbilityTarget target, SpellPatternSlot slot, Vector2 normal, HashSet<long> assigned)
    {
        float radius = recipe.TargetRadius > 0f ? recipe.TargetRadius : 3f;
        return CombatTargeting.CandidateChunks(slot.Point, radius)
            .Where(actor => actor?.isAlive() == true && !assigned.Contains(actor.id) &&
                ((Vector2)actor.current_position - slot.Point).sqrMagnitude <= radius * radius &&
                actor.current_tile != null && target.WorldScope?.Allows(recipe.Spell, actor.current_tile) != false &&
                CanSelectDefinedTarget(source, definition, recipe, target, actor, slot, normal))
            .OrderBy(actor => ((Vector2)actor.current_position - slot.Point).sqrMagnitude)
            .ThenBy(actor => actor.id)
            .FirstOrDefault();
    }

    private static bool CanSelectDefinedTarget(Actor source, BasicSpellDefinition definition, SpellPattern recipe,
        ActiveAbilityTarget target, Actor actor, SpellPatternSlot slot, Vector2 normal)
    {
        if (definition.Pattern.CanSelectActor?.Invoke(actor) == false ||
            !recipe.Transfer && definition.Pattern.AimAtEnemies &&
            !SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom)) return false;
        Actor recipient = !recipe.Transfer && definition.TargetMode == ActiveAbilityTargetMode.Point ? null : actor;
        var aim = SpellPatternPart.Aim(target, actor.current_position, recipient, slot.Power);
        return recipe.Transfer ? definition.Pattern.CanTransfer(source, actor, aim) :
            CanPlace(definition, source, aim, normal);
    }

    private static Actor FindTarget(Actor source, SpellPattern recipe, ActiveAbilityTarget target, Vector2 point, HashSet<long> assigned)
    {
        float radius = recipe.TargetRadius > 0f ? recipe.TargetRadius : 3f;
        float reach = GetCarrier(recipe.Spell).Reach;
        IEnumerable<Actor> candidates;
        if (recipe.Transfer)
        {
            var allies = new List<Actor>();
            CombatTargeting.ForEachActor(source, point, radius, CombatTargeting.TargetDisposition.Friendly, allies.Add);
            candidates = allies.Where(actor => StoneSkinCast.CanTransfer(source, actor) &&
                (recipe.Status == SpellPatternStatus.Extend || StoneSkinCast.CanStart(actor)));
        }
        else
        {
            var enemies = new CombatTargeting.CastEnemies(source.id, target.AttackKingdom ?? source.kingdom);
            candidates = CombatTargeting.EnemiesAround(point, radius, enemies);
        }
        return candidates
            .Where(actor => !assigned.Contains(actor.id) &&
                (actor.current_position - source.current_position).sqrMagnitude <= reach * reach &&
                actor.current_tile != null && target.WorldScope?.Allows(recipe.Spell, actor.current_tile) != false)
            .OrderBy(actor => (actor.current_position - point).sqrMagnitude)
            .ThenBy(actor => actor.id).FirstOrDefault();
    }

    internal static WorldTile Tile(Vector2 point) =>
        point.x >= 0f && point.y >= 0f && point.x < MapBox.width && point.y < MapBox.height
            ? World.world?.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))
            : null;

    /// <summary>墙的正面垂直于相邻走势，格阵中的墙段共用瞄准方向。</summary>
    private static Vector2 Normal(SpellPatternSlot[] slots, int at, Vector2 forward, SpellPatternLayout layout)
    {
        if (slots.Length < 2 || layout == SpellPatternLayout.Grid) return forward;
        int previous = at == 0 ? (layout == SpellPatternLayout.Ring ? slots.Length - 1 : 0) : at - 1;
        int next = at == slots.Length - 1 ? (layout == SpellPatternLayout.Ring ? 0 : at) : at + 1;
        Vector2 tangent = (slots[next].Point - slots[previous].Point).normalized;
        if (tangent == Vector2.zero) return forward;
        Vector2 normal = new(tangent.y, -tangent.x);
        return Vector2.Dot(normal, forward) < 0f ? -normal : normal;
    }
}

/// <summary>一次正式施放已经受理的位置、配置及原版任务许可。</summary>
internal sealed class SpellPatternPlan(ActorExtend caster, SpellPattern recipe, ActiveAbilityTarget target,
    Vector2 origin, Vector2 anchor, Vector2 forward, SpellPatternPart[] parts,
    Carrier carrier, float cost, float upfrontCost, int placed, bool remote)
{
    internal const float DistrictPreludeTime = .78f;
    internal readonly ActorExtend Caster = caster;
    internal readonly SpellPattern Recipe = recipe;
    internal readonly ActiveAbilityTarget Target = target;
    internal readonly Vector2 Origin = origin;
    internal readonly Vector2 Anchor = anchor;
    internal readonly Vector2 Forward = forward;
    internal readonly SpellPatternPart[] Parts = parts;
    internal readonly Carrier Carrier = carrier;
    internal readonly float Cost = cost;
    /// <summary>必须在受理时扣除的费用，当拍结算的原术费用另外处理。</summary>
    internal readonly float UpfrontCost = upfrontCost;
    internal readonly int Placed = placed;
    /// <summary>从已确认的世界结果发端，可以离开施术者所在格。</summary>
    internal readonly bool Remote = remote;
    internal Func<Vector2, SpellFrontContact> FrontContact;
    internal Vector2? BankApproach;

    /// <summary>位移和共用一段人物动作的法术必须按实际收势推进。</summary>
    internal bool Sequential => Recipe.Delivery == SpellPatternDelivery.Route ||
        !Recipe.Transfer && Carrier.Pattern is { RepeatSelf: true } || Carrier.Pattern is { Sequential: true };

    /// <summary>各阵位起手时间。两次续步之间的停顿另由实际收步控制。</summary>
    internal float StartAt(SpellPatternSlot slot) => slot.Delay + (Carrier.District
        ? (Recipe.Prelude ? DistrictPreludeTime : .08f)
        : (Recipe.Prelude ? SpellPatternCast.PreludeTime : 0f));

    /// <summary>承接现成火沿时保留短促的柱脚预警。</summary>
    internal float PillarWarning => Remote && !Recipe.Prelude ? .12f : FirePillarCast.WarningTime;

    /// <summary>火雨主陨飞得更久，按落地排序时先放出主陨。</summary>
    internal static float RainFlight(SpellPatternSlot slot) => slot.Primary ? 1.02f : .82f;

    /// <summary>火雨、固定时点和临场条件都用同一份配方给出预览时间。</summary>
    internal float? TimeAt(SpellPatternSlot slot, SpellPatternPhase phase)
    {
        if (Carrier.District) return DistrictSpellCast.PreviewTime(this, slot, phase);
        if (Sequential)
            return slot.Index == Parts[0].Slot.Index
                ? Carrier.Anchor(phase) + (Recipe.Prelude ? SpellPatternCast.PreludeTime : 0f)
                : null;
        if (Recipe.Spell != "fireball.rain") return StartAt(slot) + Carrier.Anchor(phase);
        float flight = RainFlight(slot);
        float release = (Recipe.Prelude ? 1.05f : .53f) + slot.Delay +
            (Recipe.Phase == SpellPatternPhase.Release ? 0f : 1.02f - flight);
        return phase == SpellPatternPhase.Release ? release : release + flight;
    }
}

/// <summary>当前瞄准下的有效阵位、预计费用、错误和可能影响读感的提示。</summary>
public sealed class SpellPatternPreview(SpellPatternPreviewSlot[] slots, float cost, string error, string[] warnings)
{
    public readonly SpellPatternPreviewSlot[] Slots = slots;
    public readonly float Cost = cost;
    public readonly string Error = error;
    public readonly string[] Warnings = warnings;
}

/// <summary>一个有效阵位的实际受术人、可预测时点和作用边界。</summary>
public readonly struct SpellPatternPreviewSlot(int index, Vector2 point, Vector2 normal, long target,
    float? releaseAt, float? effectAt, float halfLength, float halfWidth, float radius, bool primary, float power,
    Vector2 origin)
{
    public readonly int Index = index;
    public readonly Vector2 Point = point, Normal = normal, Origin = origin;
    public readonly long Target = target;
    public readonly float? ReleaseAt = releaseAt, EffectAt = effectAt;
    public readonly float HalfLength = halfLength, HalfWidth = halfWidth, Radius = radius, Power = power;
    public readonly bool Primary = primary;
}

/// <summary>阵中一个位置及其对应的人物和实体朝向。</summary>
internal readonly struct SpellPatternPart(SpellPatternSlot slot, Vector2 normal, long selected)
{
    internal readonly SpellPatternSlot Slot = slot;
    internal readonly Vector2 Normal = normal;
    internal readonly long Selected = selected;

    /// <summary>保留最早的阵位，把同一目标的作用量聚成一次。</summary>
    internal SpellPatternPart WithPower(float power) =>
        new(new SpellPatternSlot(Slot.Index, Slot.Point, Slot.Delay, Slot.Scale, power, Slot.Primary), Normal, Selected);

    /// <summary>选取点、效果倍率和世界许可一起交给原基础术。</summary>
    internal static ActiveAbilityTarget Aim(ActiveAbilityTarget original, Vector2 point, Actor actor, float power)
    {
        var runtime = original.RuntimeData;
        runtime.EffectScale = runtime.ResolveEffectScale() * power;
        return new ActiveAbilityTarget(actor, point, attackKingdom: original.AttackKingdom,
            runtimeData: runtime, worldScope: original.WorldScope);
    }
}
