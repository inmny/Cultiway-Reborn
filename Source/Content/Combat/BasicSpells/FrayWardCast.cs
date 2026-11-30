using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>破线碰到点选敌人的身体时，只拆掉受理时锁定的一份护身。</summary>
internal sealed class FrayWardCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrayWard", "element_root/entropy",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#c396ed")
        {
            Release = Gather,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.StatusCleared],
            Create = (input, aim, part, look, _) => Create(input, aim, part.Slot.Primary, look),
        },
    };

    /// <summary>集中登记使用的编号、灵力消耗与点选距离。</summary>
    internal const string AbilityId = "basic.fray_ward";
    internal const float Cost = 4f, Range = 3.5f;

    /// <summary>聚丝、送出和拆片的世界秒数，以及线头的实际长度与半宽。</summary>
    internal const float Gather = .10f, Travel = .29f, Recoil = .22f, EdgeLength = .22f, EdgeRadius = .048f;

    /// <summary>巨相的断丝收尾留出时间，方便从固定远景看清两道裂片。</summary>
    internal const float GrandRecoil = .95f;

    /// <summary>受理时选中的原版人物和护身实例。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData identity;
    private readonly long recipientId;
    private readonly GuardSnapshot guard;

    /// <summary>主阵位能将拆下的护身余劲结在自己身上。</summary>
    private readonly bool braid;

    /// <summary>只供画法使用的放大和生长参数。</summary>
    private readonly SpellAppearance look;

    /// <summary>固定出手点和瞄点、当前线头、来向，以及目标上一拍的身体边界。</summary>
    private Vector3 origin, aim, tip;
    private Vector2 axis;
    private AbilityCapsule previousBody;

    /// <summary>原版人物抖动对画面的偏移，只供作画使用。</summary>
    private Vector2 handOffset, paintOffset, previousBodyOffset;

    /// <summary>已经走过的实际时间、飞行进度和收势时间。</summary>
    private float time, travel, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>只在确实解除护身时展开碰触处的两道短折痕。</summary>
    private bool removed;
    private FrayWardDrawing drawing;

    /// <summary>确实结甲后才建立的掌前折丝画层。</summary>
    private FrayWardDrawing braidDrawing;

    /// <summary>巨相在原线之外绘制竖起的厚丝，以及实际走线的地面投影。</summary>
    private FrayWardGrandDrawing grandDrawing;

    /// <summary>巨相的断丝可多留几拍，照常按原判定时点拆甲。</summary>
    private float Recovery => grandDrawing == null ? Recoil : GrandRecoil;

    /// <summary>记下受理时有效的护身和持有人。</summary>
    /// <param name="order">这次点选及其许可。</param>
    /// <param name="recipient">选中的活敌人。</param>
    /// <param name="guard">选中的有效护身。</param>
    /// <param name="braid">是否允许拆成功后结甲。</param>
    /// <param name="look">本阵位的放大和生长参数。</param>
    private FrayWardCast(in ActiveAbilityTarget order, Actor recipient, Entity guard, bool braid, SpellAppearance look)
    {
        this.order = order;
        this.recipient = recipient;
        this.guard = new GuardSnapshot(guard);
        this.braid = braid;
        this.look = look;
        identity = recipient.data;
        recipientId = identity.id;
    }

    /// <summary>供集中登记在支付前检查点选条件。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="target">点选对象与任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => !SelectGuard(source, target).IsNull;

    /// <summary>受理时固定实际要拆除的那一份护身。</summary>
    /// <param name="input">共用入口提供的实际施术者。</param>
    /// <param name="target">已经点选的人物及本次世界许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, false, default);

    /// <summary>阵法阵位可附带结甲，用同样的选敌和护身检查。</summary>
    /// <param name="input">共用入口提供的实际施术者。</param>
    /// <param name="target">已经点选的人物及本次世界许可。</param>
    /// <param name="braid">是否允许拆成功后结甲。</param>
    /// <param name="look">本阵位的放大和生长参数。</param>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, bool braid, SpellAppearance look)
    {
        Entity selected = SelectGuard(input.Source, target);
        return selected.IsNull ? null : new FrayWardCast(target, (Actor)target.Object, selected, braid, look);
    }

    /// <summary>从原有状态顺序中选第一份仍在提供护甲的护身。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="target">点选对象与世界许可。</param>
    internal static Entity SelectGuard(Actor source, in ActiveAbilityTarget target)
    {
        if (target.Object is not Actor actor || !CanReach(source, actor, target)) return default;
        foreach (var relation in actor.GetExtend().E.GetRelations<StatusRelation>())
            if (IsActiveGuard(relation.status) && ArmorOf(relation.status) > 0f)
                return relation.status;
        return default;
    }

    /// <summary>人物必须可攻击，且当前脚位仍在本次射程和许可内。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">点选的人物。</param>
    /// <param name="target">本次使用的敌我关系与地图边界。</param>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && actor.data != null && actor.hasHealth() &&
        SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        actor.current_tile is { } tile && (target.WorldScope is not { } scope ||
            scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>判断该实体仍是未到期、未回收的一份护身。</summary>
    /// <param name="status">待核对的原状态实体。</param>
    private static bool IsActiveGuard(Entity status) =>
        !status.IsNull && !status.Tags.Has<TagRecycle>() &&
        status.GetComponent<StatusComponent>().Type == StatusEffects.GuardBlessing &&
        status.GetComponent<AliveTimer>().value < status.GetComponent<AliveTimeLimit>().value;

    /// <summary>按人物合并属性时使用的来源读取实际护甲加值。</summary>
    /// <param name="status">已经确认类型的护身实体。</param>
    private static float ArmorOf(Entity status)
    {
        if (status.TryGetComponent(out StatusOverwriteStats overwrite))
            return overwrite.stats?[S.armor] ?? 0f;
        float multiplier = status.TryGetComponent(out StatusStatsMultiplier value) ? value.Value : 1f;
        return (StatusEffects.GuardBlessing.stats?[S.armor] ?? 0f) * multiplier;
    }

    /// <summary>读取共用祝福机制留下的强度。</summary>
    /// <param name="status">已经确认类型的护身实体。</param>
    private static float PotencyOf(Entity status) =>
        status.TryGetComponent(out StatusPotency potency) ? potency.Value : 0f;

    /// <summary>建好画层，从掌前开始聚起短线。</summary>
    /// <param name="input">受理时的共用世界数据。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        axis = input.Right ? Vector2.right : Vector2.left;
        Aim();
        drawing = Own(new FrayWardDrawing(Root));
        if (look.Target > 1f)
            grandDrawing = Own(new FrayWardGrandDrawing(Root));
        Note("乱线聚丝", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先核对原目标和原护身，再推进实线，最后回收折痕。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float step = elapsed - time;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
                Stop("乱线许可终止", EffectEventKind.Interrupted);
            else if (recipient.data != identity || identity.id != recipientId || !CanReach(Source, recipient, order))
                Stop("乱线失去目标", EffectEventKind.Interrupted);
            else if (guard.InvalidReason(recipient) is { } reason)
            {
                Note(reason, EffectEventKind.Interrupted);
                Stop("乱线护身已失效", EffectEventKind.Interrupted);
            }
            else if (releasedAt < 0f)
            {
                Aim();
                if (time >= Gather)
                {
                    releasedAt = time;
                    Note("乱线出手", EffectEventKind.Released);
                }
            }
            else Sweep(step);
        }

        if (resolvedAt >= 0f && time - resolvedAt >= Recovery)
        {
            Note("乱线收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>从原版的掌前向对方下身取瞄点，出手以后保留这一条路线。</summary>
    private void Aim()
    {
        Vector3 foot = SpatialActorPose.Foot(recipient);
        float height = SpatialActorPose.Height(recipient);
        Vector2 offset = (Vector2)(foot - SpatialActorPose.Foot(Source));
        if (offset.sqrMagnitude > .0001f) axis = offset.normalized;
        origin = tip = SpatialActorPose.Hand(Source, axis, Mathf.Min(.32f, offset.magnitude * .25f));
        aim = foot + Vector3.forward * (height * .43f);
        previousBody = ActorHitBoundary.Create(foot, height, Vector3.zero);
        previousBodyOffset = recipient.move_jump_offset + recipient.shake_offset;
        handOffset = paintOffset = Source.move_jump_offset + Source.shake_offset;
    }

    internal sealed class GuardSnapshot(Entity guard)
    {
        private readonly StatusComponent initial = guard.GetComponent<StatusComponent>();
        private readonly float duration = guard.GetComponent<AliveTimeLimit>().value;
        private readonly float potency = PotencyOf(guard);
        private float seenAge = guard.GetComponent<AliveTimer>().value;

        internal float Armor { get; } = ArmorOf(guard);
        internal float Remaining => duration - seenAge;

        internal string InvalidReason(Actor recipient)
        {
            if (!IsActiveGuard(guard)) return "乱线原护身已到期或回收";
            var header = guard.GetComponent<StatusComponent>();
            float age = guard.GetComponent<AliveTimer>().value;
            if (age < seenAge || guard.GetComponent<AliveTimeLimit>().value != duration)
                return "乱线原护身计时已改动";
            if (header.Source != initial.Source || header.SourceActorId != initial.SourceActorId ||
                header.SourcePowerLevel != initial.SourcePowerLevel)
                return "乱线原护身来源已改动";
            if (ArmorOf(guard) != Armor || PotencyOf(guard) != potency)
                return "乱线原护身数值已改动";
            seenAge = age;
            foreach (var relation in recipient.GetExtend().E.GetRelations<StatusRelation>())
                if (relation.status == guard) return null;
            return "乱线原护身已离开目标";
        }

        internal bool Remove(Actor recipient)
        {
            if (InvalidReason(recipient) != null) return false;
            recipient.GetExtend().RemoveSharedStatus(guard);
            if (guard.GetIncomingLinks<StatusRelation>().Count == 0)
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(guard.Id);
            return true;
        }
    }

    /// <summary>用当帧实线与目标移动后的身体做连续碰触，先到的挡面优先。</summary>
    /// <param name="step">与上一个世界画面之间经过的秒数。</param>
    private void Sweep(float step)
    {
        float nextTravel = Mathf.Clamp01((time - releasedAt) / Travel);
        Vector3 nextTip = Vector3.Lerp(origin, aim, nextTravel);
        var body = ActorHitBoundary.Create(SpatialActorPose.Foot(recipient), SpatialActorPose.Height(recipient), Vector3.zero);
        float frame = Mathf.Clamp01((nextTravel - travel) * Travel / step);
        body = previousBody.At(body, frame);
        Vector2 bodyOffset = Vector2.Lerp(previousBodyOffset, recipient.move_jump_offset + recipient.shake_offset, frame);
        AbilityCapsule from = EdgeAt(origin, tip, 1f), to = EdgeAt(origin, nextTip, 1f);
        float blocked = FirstBlock(Map, order.WorldScope, order.AttackKingdom ?? Source.kingdom, Source.id,
            from, to, out Vector3 wall, out string reason);
        if (AbilityPairSweep.FindWithin(from, to, previousBody, body, 0f, 1f, blocked,
                out float hit, out Vector3 touch, out _))
        {
            tip = touch;
            paintOffset = Vector2.Lerp(previousBodyOffset, bodyOffset, hit);
            RemoveGuard();
            return;
        }

        if (blocked <= 1f)
        {
            tip = wall;
            paintOffset = Vector2.zero;
            Stop(reason, EffectEventKind.Clash);
            return;
        }

        tip = nextTip;
        travel = nextTravel;
        previousBody = body;
        previousBodyOffset = bodyOffset;
        paintOffset = Vector2.Lerp(handOffset, bodyOffset, travel);
        if (travel >= 1f) Stop("乱线空收", EffectEventKind.Recovering);
    }

    /// <summary>前端短线带着真实宽度向前，尾端不越过实际出手点。</summary>
    /// <param name="head">该拍真实线头的位置。</param>
    internal static AbilityCapsule EdgeAt(Vector3 origin, Vector3 head, float scale)
    {
        Vector3 span = head - origin;
        Vector3 heel = head - span.normalized * Mathf.Min(EdgeLength * scale, span.magnitude);
        return new AbilityCapsule(0, heel, head, EdgeRadius * scale, null);
    }

    /// <summary>比较原版硬墙、任务边界和真实屏障，取当拍的第一个挡面。</summary>
    /// <param name="from">上一拍已经走到的线段。</param>
    /// <param name="to">这一拍预计到达的线段。</param>
    /// <param name="point">先碰到的表面位置。</param>
    /// <param name="reason">实录中的真实阻挡原因。</param>
    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long source,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason)
    {
        Bounds sweep = AbilityContactIndex.Swept(from, to);
        float first = float.PositiveInfinity;
        point = default;
        reason = null;
        for (int row = Mathf.CeilToInt(sweep.min.y) - 1; row <= Mathf.FloorToInt(sweep.max.y); row++)
        for (int column = Mathf.CeilToInt(sweep.min.x) - 1; column <= Mathf.FloorToInt(sweep.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool wall = tile?.Type is not { block: false, wall: false } || tile.top_type?.wall == true;
            if (!wall && scope?.Allows(AbilityId, tile) != false) continue;
            Vector3 centre = new(column + .5f, row + .5f, sweep.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, sweep.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out Vector3 surface, out _) ||
                at >= first) continue;
            first = at;
            point = new Vector3(Mathf.Clamp(surface.x, column, column + 1f),
                Mathf.Clamp(surface.y, row, row + 1f), surface.z);
            reason = wall ? "乱线墙挡" : "乱线止界";
        }

        if (ConstructedAbilityService.TryClipDampenRay(from, to, kingdom, source,
                out float barrierAt, out Vector3 barrier) && barrierAt < first)
        {
            point = barrier;
            reason = "乱线屏障挡";
            return barrierAt;
        }
        return first;
    }

    /// <summary>在实际触点解除一条状态关系，仍有其他持有人的实体继续留存。</summary>
    private void RemoveGuard()
    {
        Note("乱线触身", EffectEventKind.Contact);
        removed = guard.Remove(recipient);
        if (!removed)
        {
            Stop("乱线护身已失效", EffectEventKind.Interrupted);
            return;
        }
        Stop("乱线解除护身", EffectEventKind.WorldResult, guard.Armor);
        ReportResult(SpellResultKind.StatusCleared, tip, axis, recipientId, guard.Armor, height: tip.z);
        if (braid) BraidGuard();
    }

    /// <summary>在许可内以原护身剩余时间为限，为无护身的施术者结一份薄甲。</summary>
    private void BraidGuard()
    {
        if (Source.current_tile is not { } tile || order.WorldScope?.Allows(AbilityId, tile) == false ||
            CombatStatusEffects.GetStatusRemaining(Source, StatusEffects.GuardBlessing) > 0f)
            return;

        float armor = Mathf.Min(8f, guard.Armor * .5f);
        float duration = Mathf.Min(2f, guard.Remaining);
        // 已确认施术者没有有效护身。单独交给新状态自己的属性表，防止改到别人的护身。
        Entity braided = CombatStatusEffects.ApplyContactStatus(Source, StatusEffects.GuardBlessing, duration,
            Source, Source.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Stack,
            new BaseStats { [S.armor] = armor });
        if (braided.IsNull) return;
        braided.GetComponent<StatusPotency>().Value = armor;

        braidDrawing = Own(new FrayWardDrawing(Root));
        Vector3 hand = SpatialActorPose.Hand(Source, axis, .18f);
        Report("乱线收丝结甲", hand, time, axis, Source.id, kind: EffectEventKind.WorldResult,
            strength: armor, height: hand.z);
    }

    /// <summary>从已到达的实际位置收势并记下原因。</summary>
    /// <param name="phase">这次收势的实录事件。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="strength">成功时解除的护甲加值。</param>
    private void Stop(string phase, EffectEventKind kind, float strength = 0f)
    {
        resolvedAt = time;
        Note(phase, kind, strength);
    }

    /// <summary>画法读取实际线头、原版投影和已经确认的结果。</summary>
    private void Draw()
    {
        Vector3 movement = aim - origin;
        Vector2 direction = (Vector2)movement + Vector2.up * movement.z;
        float poseTime = resolvedAt < 0f ? time : resolvedAt;
        float after = resolvedAt < 0f ? 0f : (time - resolvedAt) / Recovery;
        drawing.Draw(tip, paintOffset, direction.sqrMagnitude > .0001f ? direction.normalized : axis,
            Mathf.Clamp01(poseTime / Gather), releasedAt < 0f ? 0f : poseTime - releasedAt,
            after, removed);
        grandDrawing?.Draw(origin, tip, axis, look.At(poseTime, look.Seconds), after, removed,
            resolvedAt >= 0f);
        braidDrawing?.DrawBraid(SpatialActorPose.Hand(Source, axis, .18f),
            Source.move_jump_offset + Source.shake_offset, axis, Mathf.Clamp01((time - resolvedAt) / Recoil));
    }

    /// <summary>原世界内被取消时记录实际退出点，由共用入口回收画布。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Note("乱线中止", EffectEventKind.Interrupted);
    }

    /// <summary>把这次实机结果同实际位置、高度与原版目标一并交给反馈和实录。</summary>
    /// <param name="phase">事件名。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="strength">实际解除的护甲加值。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, tip, time, axis, recipientId, kind: kind, strength: strength, height: tip.z);
}
