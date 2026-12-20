using System;
using System.Collections.Generic;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>将当前时刻已经成立的独立接触留在所在世界。只保留相同起点的候选，确认仍由原入口执行。</summary>
public sealed partial class ConstructedAbilityService
{
    private readonly ContactTimeline timeline = Visuals.PixelFx.PixelWorldCast.Main.Timeline;
    private readonly List<ContactChoice> simultaneous = new();
    private readonly HashSet<long> claimedActors = new();
    private ContactChoice? synchronizeAt;
    private int consideredCasts;
    private bool collectSimultaneous;
    private double predictionStart;
    private float predictionSeconds;

    /// <summary>同一世界每次重算重新取得候选。材料和携带会在确认中改变其它作用域。</summary>
    private void OpenInterval(double clock, float seconds)
    {
        predictionStart = clock;
        predictionSeconds = seconds;
        simultaneous.Clear();
        synchronizeAt = null;
        consideredCasts = casts.Count;
        collectSimultaneous = active.Count > 1 && !HasBodyFlights && !hasBodyGuardShapes &&
            WorldMaterialService.Count == 0 && !terrainNeedsRefresh && !hasImages;
    }

    /// <summary>只合并已经位于共同起点的普通接触。进入新的阶段、反射、地块及承力面按原规则逐笔协调。</summary>
    private void ObserveCandidate(in ContactChoice hit)
    {
        if (hit.Fraction != 0f) return;
        FrameWorkTrace.Count("front.zero");
        if (!collectSimultaneous) return;
        var running = hit.Left.Running;
        if (hit.Actor.Id == 0 || hit.BodyRelation >= 0 || hit.Right.HasValue || !hit.BellWard.IsNull ||
            hit.Environment.HasValue || hit.WorldRecord != 0 || hit.LeftRayLength >= 0f || hit.FrostBinding != null ||
            running == null || running.HasTransfers || running.Connection != null || running.WeaponConstraint != null ||
            running.WorldScope != null || running.SpellResult != null || running.Cast.HasActionEvents ||
            running.Cast.Plan.HasWorldEffects || running.Cast.Plan.HasWorldContactEvents || running.Cast.Plan.HasReentry ||
            running.Cast.Plan.FormCount != 0 || running.Cast.Plan.Body?.Strike == null ||
            running.Cast.Plan.Body.Construction.HasControlRelations || running.Cast.Plan.UsesHeldWeapon ||
            running.SpatialSourceId != running.SourceId || running.TargetId != hit.Actor.Id)
        {
            FrameWorkTrace.Count(running?.Cast.HasActionEvents == true ? "front.events" :
                running?.Cast.Plan.HasWorldEffects == true ? "front.terrain" : "front.dependency");
            // 共享资源只拦住原顺序中从这次作用开始的提交，排在它之前的独立接触仍然有效。
            // 射线还要经过二次选点，不能提前得知它的真实排序。
            if (hit.LeftRayLength >= 0f || hit.RightRayLength >= 0f) collectSimultaneous = false;
            else if (!synchronizeAt.HasValue || ContactChoice.Compare(hit, synchronizeAt.Value) < 0) synchronizeAt = hit;
            return;
        }
        simultaneous.Add(hit);
        FrameWorkTrace.Count("front.ready");
    }

    /// <summary>只更新了该笔受击者属性时仍可继续。位移、换身和新对象要求重取附近候选。</summary>
    private bool ChangedOutsideContact()
    {
        foreach (var (id, actor) in changedActors)
        {
            if (!claimedActors.Contains(id) || !actorIndices.TryGetValue(id, out int index)) return true;
            ActorMotion motion = actors[index];
            if (!motion.MatchesAppearance(actor) || !motion.To.Equals(PhysicsFoot(actor))) return true;
        }
        return false;
    }

    /// <summary>一笔命中只能写自己的两个人，重合部分从第一笔冲突起交还原求解。均为分数严格为零的接触。</summary>
    private void ConfirmIndependent(in ContactChoice first, long generation)
    {
        if (!collectSimultaneous || simultaneous.Count < 2 || first.Fraction != 0f || generation != worldGeneration) return;
        if (synchronizeAt is { } boundary && ContactChoice.Compare(first, boundary) >= 0) return;
        simultaneous.Sort(static (x, y) => ContactChoice.Compare(x, y));
        if (ContactChoice.Compare(first, simultaneous[0]) != 0) return;
        // 同优先级的多个形状保持原始发现顺序。排序无法证明相互独立时交还首笔入口。
        for (int i = 1; i < simultaneous.Count; i++)
            if (ContactChoice.Compare(simultaneous[i - 1], simultaneous[i]) == 0) return;
        FrameWorkTrace.Count("front.batches");
        claimedActors.Clear();
        claimedActors.Add(first.Left.Running.SourceId);
        claimedActors.Add(first.Actor.Id);
        int committed = 0;
        for (int i = 1; i < simultaneous.Count; i++)
        {
            if (generation != worldGeneration || casts.Count != consideredCasts || terrainNeedsRefresh ||
                WorldMaterialService.Count != 0 || HasBodyFlights || ChangedOutsideContact())
            {
                FrameWorkTrace.Count("front.invalidate");
                break;
            }
            var candidate = simultaneous[i];
            if (synchronizeAt is { } limit && ContactChoice.Compare(candidate, limit) >= 0) break;
            var item = candidate.Left.Running;
            ValidateSource(item);
            if (generation != worldGeneration || !claimedActors.Add(item.SourceId) || !claimedActors.Add(candidate.Actor.Id) ||
                item.Replaced || !item.BodyControlled || item.Cast.Finished || !item.Cast.ControlsBody ||
                item.Source?.data?.id != item.SourceId || !item.Source.isAlive() || !item.Source.hasHealth() ||
                candidate.Actor.Actor.data?.id != candidate.Actor.Id || candidate.Actor.Actor.isRekt() ||
                !candidate.Actor.Actor.hasHealth() || item.Cast.BodyStage != item.Cast.PreviousBodyStage ||
                !item.Owner(-1).Matches(item.Cast.Impact(-1).Targets, candidate.Actor.Actor)) break;
            // 真实伤害可以触发世界事件，下一笔必须重新检查。发生任何外部写入时退回正常预测。
            Resolve(candidate);
            if (generation != worldGeneration) return;
            committed++;
        }
        if (committed != 0) FrameWorkTrace.Count("front.reused", committed);
    }
}
