using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>借点选的原版树根抽出一根短枝，只对首次扫中的接地敌人结算木伤。</summary>
internal sealed partial class BranchSnapCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BranchSnap", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#98bc72")
        {
            Release = Windup,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, target, part, look, _) => FindTree(input.Source, target) is { } selected
                ? new BranchSnapCast(selected, target, part.Slot.Scale, look) : null,
            Results = [SpellResultKind.Damage]
        },
    };

    /// <summary>基础法术编号、灵力消耗和最远借树距离。</summary>
    internal const string AbilityId = "basic.branch_snap";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>点选吸附距离、短枝最大臂长和原始木伤。</summary>
    internal const float PickRadius = .8f;
    private const float Reach = 2.38f, Damage = 16f;

    /// <summary>起枝、抽击、回收的时长与扫掠取样间隔，单位为世界秒。</summary>
    private const float Windup = .21f, Swing = .23f, Recover = .31f, Step = 1f / 100f;

    /// <summary>巨相枝冠回根所需的时间，短枝本体仍按原时点折回。</summary>
    private const float GrandRecover = .57f;

    /// <summary>受理时锁定的原株、原版资料、占地和世界许可。</summary>
    private readonly Building tree;
    private readonly BuildingData treeData;
    private readonly WorldTile rootTile;
    private readonly long treeId;
    private readonly ActiveAbilityTarget order;

    /// <summary>横折时缩短枝节；小于一向近侧翻，大于一向另一侧翻。</summary>
    private readonly float lengthScale, bend;
    /// <summary>巨相的尺寸与生长曲线。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>树根、固定来向、本次实际枝形和画布。</summary>
    private Vector3 rootPoint;
    private Vector2 forward, side;
    private BranchPose pose;
    private BranchSnapDrawing drawing;
    /// <summary>巨相分层画稿，普通折枝沿用原本的三节短枝。</summary>
    private BranchSnapGrandDrawing grandDrawing;

    /// <summary>前后两帧接地人物的真实身体边界及本次敌我规则。</summary>
    private Dictionary<long, AbilityCapsule> previousBodies = new(), currentBodies = new();
    private CombatTargeting.CastEnemies enemies;

    /// <summary>推进与回收时点、首次接触和队列回报状态。</summary>
    private float sampledAt, stoppedAt = -1f;
    private Vector3 contact;
    private bool released, struck, waitingForDamage, cancelled;

    /// <summary>记住受理时的原株身份，对象回收后即使原位长出新树也不能借用。</summary>
    /// <param name="tree">已经通过检查的原版树。</param>
    /// <param name="order">点选及本次任务许可。</param>
    /// <param name="fold">阵位的折向比例，一为沿原方向弹出。</param>
    /// <param name="appearance">本阵位的巨相设置。</param>
    private BranchSnapCast(Building tree, ActiveAbilityTarget order, float fold = 1f, SpellAppearance appearance = default)
    {
        this.tree = tree;
        this.order = order;
        this.appearance = appearance;
        treeData = tree.data;
        treeId = treeData.id;
        rootTile = tree.current_tile;
        lengthScale = Mathf.Min(fold, 1f / fold);
        bend = Mathf.Sign(1f - fold) * (1f - lengthScale) * 160f * Mathf.Deg2Rad;
    }

    /// <summary>供正式入口在扣费前检查是否点到可借的树。</summary>
    /// <param name="source">准备施术的人物。</param>
    /// <param name="target">点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindTree(source, target) != null;

    /// <summary>由基础法术表创建一次独立施放，并复核点选。</summary>
    /// <param name="input">共用入口提供的实际施术者。</param>
    /// <param name="target">点选请求。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        FindTree(input.Source, target) is { } selected ? new BranchSnapCast(selected, target) : null;

    /// <summary>优先取点中格上的树，再取点附近最近的合格原株。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选坐标和世界许可。</param>
    private static Building FindTree(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return null;
        Vector2 point = target.Position;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile picked = WallSparkContact.TileAt(map, point);
        if (picked == null || target.WorldScope?.Allows(AbilityId, picked) == false) return null;
        if (CanBorrow(source, picked.building, target.WorldScope)) return picked.building;

        Building nearest = null;
        float best = PickRadius * PickRadius;
        for (int row = Mathf.FloorToInt(point.y - PickRadius); row <= Mathf.FloorToInt(point.y + PickRadius); row++)
        for (int column = Mathf.FloorToInt(point.x - PickRadius); column <= Mathf.FloorToInt(point.x + PickRadius); column++)
        {
            Building candidate = map.GetTile(column, row)?.building;
            if (!CanBorrow(source, candidate, target.WorldScope)) continue;
            float distance = ((Vector2)candidate.current_tile.posV3 - point).sqrMagnitude;
            if (distance > best || distance == best && nearest != null && candidate.id >= nearest.id) continue;
            nearest = candidate;
            best = distance;
        }
        return nearest;
    }

    /// <summary>只借仍占据原根格且处于正常生长状态的原版树。</summary>
    /// <param name="candidate">原版地图上读到的建筑对象。</param>
    private static bool IsTree(Building candidate) =>
        candidate?.data != null && !candidate.isRekt() && candidate.isAlive() && candidate.isNormal() &&
        !candidate.chopped && candidate.getHealth() > 0 && candidate.current_tile?.building == candidate &&
        candidate.asset is { building_type: BuildingType.Building_Tree, main_path: "buildings/trees/" };

    /// <summary>根格仍在合法距离内，且有明确的施术来向。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="candidate">准备借用的树。</param>
    /// <param name="scope">本次可作用的地块。</param>
    private static bool CanBorrow(Actor source, Building candidate, ConstructionWorldScope scope) =>
        IsTree(candidate) && InRange(source, candidate.current_tile.posV3) &&
        scope?.Allows(AbilityId, candidate.current_tile) != false;

    /// <summary>检查施术者脚点到树根的距离。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">原版树根坐标。</param>
    private static bool InRange(Actor source, Vector2 point) =>
        (point - (Vector2)SpatialActorPose.Foot(source)).sqrMagnitude is > .0001f and <= Range * Range;

    /// <summary>从原版根位起枝，方向由施术者脚点穿过树根。</summary>
    /// <param name="input">正式入口交付的敌我信息。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        rootPoint = rootTile.posV3;
        forward = ((Vector2)(rootPoint - SpatialActorPose.Foot(Source))).normalized;
        side = new Vector2(-forward.y, forward.x);
        if (side.y > 0f) side = -side;
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .05f) Source.setFlip(forward.x > 0f);
        float along = Mathf.Cos(bend), across = Mathf.Sin(bend);
        (forward, side) = (forward * along + side * across, side * along - forward * across);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        pose = Sample(0f);
        drawing = Own(new BranchSnapDrawing(Root, rootPoint));
        if (appearance.Target > 1f)
            grandDrawing = Own(new BranchSnapGrandDrawing(Root, rootPoint));
        Report("折枝起根", rootPoint, 0f, forward, treeId, kind: EffectEventKind.Preparing);
        DrawBranch(0f, -1f);
    }

    /// <summary>先确认借树仍有效，再推进枝形和接触，最后从实际停点回收。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stoppedAt < 0f && elapsed > sampledAt)
        {
            Vector3 from = SpatialActorPose.Foot(Source);
            from.z = 0f;
            if (tree.data != treeData || treeData.id != treeId || tree.current_tile != rootTile || !IsTree(tree))
                Stop("折枝失株空收", elapsed, rootPoint, EffectEventKind.Interrupted);
            else if (!InRange(Source, rootPoint) || order.WorldScope?.IsValid() == false)
                Stop("折枝离根空收", elapsed, rootPoint, EffectEventKind.Interrupted);
            else if (TryTerrain(new AbilityCapsule(0, from, from, 0f, null),
                         new AbilityCapsule(0, rootPoint, rootPoint, 0f, null), out _, out Vector3 wall))
                Stop("折枝借树受阻", elapsed, wall, EffectEventKind.Clash);
            else
                Sweep(elapsed);
        }

        float foldAge = stoppedAt < 0f ? -1f : elapsed - stoppedAt;
        if (foldAge >= (grandDrawing == null ? Recover : GrandRecover) && !waitingForDamage)
        {
            Report("折枝收尽", rootPoint, elapsed, -forward, treeId, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        DrawBranch(stoppedAt < 0f ? elapsed : stoppedAt, foldAge);
    }

    /// <summary>在同一枝形和时钟上绘制实际短枝及它上方的巨相。</summary>
    /// <param name="at">实际枝形推进到的时点。</param>
    /// <param name="foldAge">收势年龄，负数表示仍在抽击。</param>
    private void DrawBranch(float at, float foldAge)
    {
        drawing.Draw(pose, at, foldAge, struck, contact);
        grandDrawing?.Draw(pose, at, foldAge * (Recover / GrandRecover),
            appearance.At(at, appearance.Seconds), struck, contact);
    }

    /// <summary>用两帧人物脚位与逐节枝形求首次接触。同一拍墙优先，敌人同点按编号取首名。</summary>
    /// <param name="elapsed">原版这一帧的施放年龄。</param>
    private void Sweep(float elapsed)
    {
        currentBodies.Clear();
        foreach (Actor actor in CombatTargeting.EnemiesAround(rootPoint, Reach * lengthScale + 1.5f, enemies))
        {
            if (!WallSparkContact.IsGrounded(Map, actor) || order.WorldScope?.Allows(AbilityId, actor.current_tile) == false) continue;
            currentBodies[actor.id] = ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);
        }

        float limit = Mathf.Min(elapsed, Windup + Swing);
        for (float from = sampledAt; from < limit;)
        {
            float to = Mathf.Min(limit, from + Step);
            bool striking = from >= Windup;
            if (!striking) to = Mathf.Min(to, Windup);
            if (striking && !released)
            {
                released = true;
                Report("折枝弹节", pose.Tip, from, forward, treeId, kind: EffectEventKind.Released, height: pose.Tip.z);
            }

            BranchPose next = Sample(to);
            Touch first = FirstTouch(next, striking, Mathf.InverseLerp(sampledAt, elapsed, from),
                Mathf.InverseLerp(sampledAt, elapsed, to));
            if (first.Segment != 0)
            {
                float at = Mathf.Lerp(from, to, first.Fraction);
                pose = pose.At(next, first.Fraction);
                if (first.Target == 0)
                {
                    pose = pose.Clip(first.Segment, first.Point);
                    Stop("折枝扫到墙", at, first.Point, EffectEventKind.Clash);
                }
                else
                    Hit(first, at);
                return;
            }
            pose = next;
            from = to;
        }

        (previousBodies, currentBodies) = (currentBodies, previousBodies);
        sampledAt = limit;
        if (limit >= Windup + Swing)
            Stop("折枝扫空", limit, pose.Tip, EffectEventKind.WorldResult);
    }

    /// <summary>对唯一触点提交原版受击，回收阶段只读确认过的结果。</summary>
    /// <param name="touch">首名敌人及实际接触表面。</param>
    /// <param name="at">接触时的施放年龄。</param>
    private void Hit(in Touch touch, float at)
    {
        struck = true;
        contact = touch.Point;
        stoppedAt = at;
        long target = touch.Target;
        Report("折枝触敌", contact, at, forward, target, kind: EffectEventKind.Contact, height: contact.z);
        GetHitEvent hit = CombatDamageEffects.PrepareDamage(Source, Damage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);
        waitingForDamage = CombatDamageEffects.QueueContact(hit, target, contact, 1f, result => Resolve(target, at, result));
    }

    /// <summary>将真实扣血或护盾吸收记入同一次实录。</summary>
    /// <param name="target">首名接触敌人的编号。</param>
    /// <param name="at">接触时的施放年龄。</param>
    /// <param name="result">标准伤害结算回执。</param>
    private void Resolve(long target, float at, DamageSettlement result)
    {
        waitingForDamage = false;
        if (cancelled || Map != World.world) return;
        if (result.HealthLost > 0)
        {
            ReportResult(SpellResultKind.Damage, contact, forward, target, result.HealthLost, height: contact.z);
            Report("折枝受伤", contact, at, forward, target, result.HealthLost, result.ShieldAbsorbed,
                EffectEventKind.Damage, height: contact.z);
        }
        else if (result.ShieldAbsorbed > 0f)
            Report("折枝护盾吸收", contact, at, forward, target, shield: result.ShieldAbsorbed,
                kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: contact.z);
    }

    /// <summary>关闭有效扫掠，从上一实际枝形开始回收。</summary>
    /// <param name="phase">实录可见的停手原因。</param>
    /// <param name="at">停手时的施放年龄。</param>
    /// <param name="point">对应的树根、挡面或枝梢。</param>
    /// <param name="kind">事件种类。</param>
    private void Stop(string phase, float at, Vector3 point, EffectEventKind kind)
    {
        stoppedAt = at;
        Report(phase, point, at, forward, treeId, kind: kind, height: point.z);
    }

    /// <summary>中断或换世界时由共用入口回收画布。</summary>
    protected override void OnCancel() => cancelled = true;
}
