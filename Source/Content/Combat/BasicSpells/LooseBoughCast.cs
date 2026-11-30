using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>低位送出一片风刃，触及点选友方的脚才解除受理时选中的一份束缚。</summary>
/// <param name="order">已通过受理检查的点选请求。</param>
/// <param name="recipient">点选的活友方人物。</param>
/// <param name="binding">受理时已经生效的那份束缚。</param>
/// <param name="helpRetreat">解缚成功后是否提供短时疾行。</param>
/// <param name="appearance">薄叶巨相的外观与生长速度。</param>
internal sealed class LooseBoughCast(ActiveAbilityTarget order, Actor recipient, Entity binding,
    bool helpRetreat = false, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LooseBough", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#ffe1a0")
        {
            Release = GatherTime,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.StatusCleared],
            Create = (input, target, part, look, _) => TrySelect(input.Source, target, out Entity active)
                ? new LooseBoughCast(target, (Actor)target.Object, active, part.Slot.Primary && part.Slot.Power >= 2f, look)
                : null,
        },
    };

    /// <summary>共用施放表与观察记录使用的能力编号。</summary>
    internal const string AbilityId = "basic.loose_bough";

    /// <summary>一次施放的灵力消耗和点选距离。</summary>
    internal const float Cost = 3f, Range = 4f;

    /// <summary>聚叶、飞行、成功余势和空收的世界秒数。</summary>
    internal const float GatherTime = .13f, TravelTime = .28f, OpenTime = .37f, EmptyTime = .14f;

    /// <summary>刃尖须进入实际脚点附近的这段距离。</summary>
    internal const float FootReach = .12f;

    /// <summary>脱困疾行的持续秒数和速度增幅。</summary>
    private const float RetreatTime = 1.4f, RetreatSpeed = .20f;

    /// <summary>受理时的人物身份，以免原版人物对象回收后改中他人。</summary>
    private readonly ActorData recipientData = recipient.data;
    private readonly long recipientId = recipient.data.id;

    /// <summary>出手脚位、固定瞄点、上一帧脚点以及当前刃尖或已确认触点。</summary>
    private Vector3 origin, aim, previousFoot, head;

    /// <summary>当前行进方向，用于薄叶和接触展开。</summary>
    private Vector2 forward;

    /// <summary>实际经过时间、出手与结算时点，以及结算移除的份数。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;
    private int removed;

    /// <summary>实际给友人施加了疾行才绘制送风余势。</summary>
    private bool retreatGranted;
    private LooseBoughDrawing drawing;

    /// <summary>供共用入口在支付前核对点选对象、关系、射程和有效束缚。</summary>
    /// <param name="source">准备施法的人物。</param>
    /// <param name="target">点选对象以及本次作用区域。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TrySelect(source, target, out _);

    /// <summary>受理时锁定现有的一份束缚，供接触时核对。</summary>
    /// <param name="input">共用施放入口提供的实际来源。</param>
    /// <param name="target">本次点选请求。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        TrySelect(input.Source, target, out Entity active) ? new LooseBoughCast(target, (Actor)target.Object, active) : null;

    /// <summary>只选取可触及且仍持有有效束缚的人物。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="active">实际选中的束缚。</param>
    internal static bool TrySelect(Actor source, in ActiveAbilityTarget target, out Entity active)
    {
        active = default;
        return target.Object is Actor receiver && CanReach(source, receiver, target) &&
            StatusEffects.Bound != null && CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Bound, out active);
    }

    /// <summary>检查当前关系、距离和脚下地面是否仍允许低位接触。</summary>
    /// <param name="source">本次施术者。</param>
    /// <param name="receiver">实际受术者。</param>
    /// <param name="target">本次使用的阵营和区域许可。</param>
    internal static bool CanReach(Actor source, Actor receiver, in ActiveAbilityTarget target) =>
        source?.data != null && !source.isRekt() && source.isAlive() &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, receiver, target.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        !receiver.isInAir() && !receiver.isFlying() && receiver.position_height <= .03f &&
        !receiver.isInsideSomething() && !receiver.isAffectedByLiquid() && receiver.asset?.is_boat == false &&
        receiver.current_tile is { Type: { ground: true, liquid: false, block: false, wall: false } } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>从两名人物的真实脚位开始聚叶，沿用原版整身绘制。</summary>
    /// <param name="input">已受理的施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        forward = input.Right ? Vector2.right : Vector2.left;
        AimFromFeet();
        drawing = Own(new LooseBoughDrawing(Root, appearance));
        Note("解缚聚叶", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先沿固定短弧扫过实际脚点，再按接触和解除结果收势。</summary>
    /// <param name="elapsed">自受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (recipient.data != recipientData || recipientData.id != recipientId || !CanReach(Source, recipient, order))
                Resolve(false);
            else if (releasedAt < 0f)
            {
                AimFromFeet();
                if (time >= GatherTime)
                {
                    releasedAt = time;
                    Note("解缚送叶", EffectEventKind.Released);
                }
            }
            else AdvanceLeaf();
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (removed > 0 ? OpenTime : EmptyTime))
        {
            Note("解缚收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>出手前追随原版脚点，出手时将短弧的两端固定下来。</summary>
    private void AimFromFeet()
    {
        head = origin = SpatialActorPose.Foot(Source);
        aim = previousFoot = SpatialActorPose.Foot(recipient);
        Vector2 offset = (Vector2)(aim - origin);
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
    }

    /// <summary>由实际出手时点得到这一拍的飞行进度。</summary>
    private float TravelProgress => Mathf.Clamp01((time - releasedAt) / TravelTime);

    internal static Vector3 LeafAt(Vector3 origin, Vector3 aim, Vector2 forward, float progress)
    {
        float arch = 4f * progress * (1f - progress);
        Vector3 lateral = new(-forward.y, forward.x, 0f);
        return Vector3.Lerp(origin, aim, progress) + (lateral * .24f + Vector3.forward * .17f) * arch;
    }

    /// <summary>刃尖沿低位弧线飞行，连续检查这一段与人物脚点是否相触。</summary>
    private void AdvanceLeaf()
    {
        float progress = TravelProgress;
        Vector3 next = LeafAt(origin, aim, forward, progress);
        Vector3 foot = SpatialActorPose.Foot(recipient);
        if (AbilityPairSweep.Find(PointShape(head), PointShape(next),
                PointShape(previousFoot, FootReach), PointShape(foot, FootReach), out float contact, out _, out _))
        {
            head = Vector3.Lerp(previousFoot, foot, contact);
            Resolve(true);
            return;
        }

        head = next;
        previousFoot = foot;
        if (progress >= 1f) Resolve(false);
    }

    /// <summary>为共用扫掠提供刃尖或脚边的接触形状。</summary>
    /// <param name="point">这一帧的实际位置。</param>
    /// <param name="radius">脚边接触距离，刃尖本身取零。</param>
    private static AbilityCapsule PointShape(Vector3 point, float radius = 0f) => new(0, point, point, radius, null);

    /// <summary>达到实际脚边时只尝试解除受理时那一份，随后按结果收势。</summary>
    /// <param name="touched">刃尖是否与脚点发生真实接触。</param>
    private void Resolve(bool touched)
    {
        resolvedAt = time;
        if (touched)
        {
            Note("解缚触脚", EffectEventKind.Contact);
            removed = RemoveBinding(recipient, binding);
        }
        Note(removed > 0 ? "解缚解除" : "解缚空收", EffectEventKind.WorldResult, removed);
        if (removed == 0) return;
        ReportResult(SpellResultKind.StatusCleared, head, forward, recipientId, removed, height: head.z);
        if (helpRetreat) GrantRetreat();
    }

    /// <summary>只在成功解缚后补上短时疾行，沿用已有疾行时保留它。</summary>
    private void GrantRetreat()
    {
        var blessing = StatusEffects.HasteBlessing;
        if (CombatStatusEffects.HasStatus(recipient, blessing)) return;
        retreatGranted = CombatStatusEffects.ApplyStrongestStatus(recipient, blessing, RetreatTime, RetreatSpeed,
            Source, new BaseStats { [strings.S.multiplier_speed] = RetreatSpeed });
        if (retreatGranted)
            Note("解缚借风", EffectEventKind.WorldResult, CombatStatusEffects.GetStatusRemaining(recipient, blessing));
    }

    /// <summary>通过共享状态入口移除仍在受术者身上的原束缚，并标记回收。</summary>
    internal static int RemoveBinding(Actor recipient, Entity binding)
    {
        if (binding.IsNull || binding.Tags.Has<TagRecycle>() ||
            binding.GetComponent<StatusComponent>().Type != StatusEffects.Bound ||
            binding.TryGetComponent(out AliveTimeLimit limit) && binding.GetComponent<AliveTimer>().value >= limit.value)
            return 0;

        var receiver = recipient.GetExtend();
        foreach (var relation in receiver.E.GetRelations<StatusRelation>())
        {
            if (relation.status != binding) continue;
            receiver.RemoveSharedStatus(binding);
            if (binding.GetIncomingLinks<StatusRelation>().Count == 0)
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(binding.Id);
            return 1;
        }
        return 0;
    }

    private void Draw() => drawing.Draw(head, forward, time, releasedAt, resolvedAt, removed, retreatGranted);

    /// <summary>原世界中断时留下停止位置，画层由共用施放回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world) Note("解缚中止", EffectEventKind.Interrupted);
    }

    /// <summary>记录当前位置、离地高度、目标和实际解除份数。</summary>
    /// <param name="phase">事件名。</param>
    /// <param name="kind">事件阶段。</param>
    /// <param name="strength">实际解除的份数。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, head, time, forward, recipientId, kind: kind, strength: strength, height: head.z);
}
