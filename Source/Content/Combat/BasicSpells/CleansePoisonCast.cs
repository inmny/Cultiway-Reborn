using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短蓄后清掉指定友方身上的中毒，接触画面以实际移除结果为准。</summary>
/// <param name="order">正式入口选定的人物和本次任务边界。</param>
/// <param name="paymentCost">配方在实际清毒后应支付的灵力，普通施放已预付。</param>
/// <param name="restoreBreath">主位是否在清毒成功后帮受术者恢复体力。</param>
/// <param name="appearance">折息的外观倍率和长成时间。</param>
internal sealed partial class CleansePoisonCast(ActiveAbilityTarget order, float paymentCost = 0f,
    bool restoreBreath = false, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CleansePoison", "skills/purification_wave",
        Cost, Range, 0f, target => new CleansePoisonCast(target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareTarget = (caster, target) => target.isActor() && SkillTargetRelationResolver.IsFriendly(caster, target) &&
            HasActivePoison(target.a),
        Role = BasicSpellRole.Support,
        Pattern = new("#8EDDD6")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Sequential = true,
            PayOnEffect = true,
            Release = GatherTime,
            Results = [SpellResultKind.StatusCleared],
            Create = (_, aim, part, look, _) => new CleansePoisonCast(aim, Cost * part.Slot.Power,
                part.Slot.Primary && part.Slot.Power >= 2f, look),
        },
    };

    /// <summary>正式能力与实录使用的编号。</summary>
    internal const string AbilityId = "basic.cleanse_poison";

    /// <summary>单次清毒的基础灵力消耗。</summary>
    private const float Cost = 5f;

    /// <summary>主位清除中毒后最多补回的体力点数。</summary>
    private const int MaxStaminaGain = 8;

    /// <summary>允许受术者与施术者相距的最大地块数。</summary>
    internal const float Range = 8f;

    /// <summary>聚息、送出、成功收尾和失败收尾各用的世界秒数。</summary>
    internal const float GatherTime = .26f, TravelTime = .10f, CleanAfter = .46f, EmptyAfter = .13f;

    /// <summary>巨相留出时间送出折幕，并让离体毒壳翻落收尽。</summary>
    private const float GrandTravel = .36f, GrandAfter = .94f;

    /// <summary>本次是否使用有独立地面与高度的折幕。</summary>
    private bool IsGrand => appearance.Target > 1f;

    /// <summary>净息离手到触及目标所用的时间。</summary>
    private float FlightTime => IsGrand ? GrandTravel : TravelTime;

    /// <summary>锁定受理时指定的人物，供原版对象复用时辨别身份。</summary>
    private Actor recipient;
    private ActorData recipientData;

    /// <summary>本次朝向、掌前起点、触点与接触时的人物尺寸。</summary>
    private Vector2 forward;
    private Vector3 hand, touch, recipientFoot;
    private float recipientHeight;

    /// <summary>当前时间、离手时间、结算时间和确定清掉的毒层数。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;
    private int removed;

    /// <summary>清毒之后实际补回的体力，只有确实补回时才画提息。</summary>
    private int recovered;

    /// <summary>供正式入口在支付前判断指定人物身上是否还有有效的模组中毒。</summary>
    /// <param name="target">已经选中的人物，可以是施术者自身。</param>
    internal static bool HasActivePoison(Actor target) =>
        target?.data != null && !target.isRekt() && target.isAlive() && StatusEffects.Poison != null &&
        CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Poison, out _);

    /// <summary>固定受术者，建立本次动作使用的画层。</summary>
    /// <param name="input">正式入口交来的原版施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = order.Object as Actor;
        recipientData = recipient?.data;
        forward = Source.flip ? Vector2.right : Vector2.left;
        bool reachable = CanReachRecipient();
        if (reachable) TrackRecipient();
        UpdateHand();
        CreateDrawing();
        Report("涤毒蓄势", hand, time, forward, recipientData?.id ?? 0L,
            kind: EffectEventKind.Preparing, height: hand.z);
        Draw(reachable);
    }

    /// <summary>先跟住指定人物，再送出净息并结算，最后收回画层。</summary>
    /// <param name="elapsed">自受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        bool reachable = false;
        if (resolvedAt < 0f)
        {
            reachable = CanReachRecipient();
            if (reachable) TrackRecipient();
            if (releasedAt < 0f) UpdateHand();
            if (!reachable)
            {
                Resolve(false);
            }
            else
            {
                if (releasedAt < 0f && time >= GatherTime)
                {
                    releasedAt = time;
                    UpdateHand();
                    Report("涤毒送息", hand, time, forward, recipientData.id,
                        kind: EffectEventKind.Released, height: hand.z);
                }
                if (releasedAt >= 0f && (recipient == Source && !IsGrand || time - releasedAt >= FlightTime))
                    Resolve(true);
            }
        }

        float settle = removed <= 0 ? EmptyAfter : IsGrand ? GrandAfter : CleanAfter;
        if (resolvedAt >= 0f && time - resolvedAt >= settle)
        {
            Vector3 end = removed > 0 ? touch : hand;
            Report("涤毒收尽", end, time, forward, recipientData?.id ?? 0L,
                kind: EffectEventKind.Completed, height: end.z);
            Complete();
            return;
        }
        Draw(reachable);
    }

    /// <summary>按当前人物身份、友方关系、距离和任务边界检查这次能否触及原目标。</summary>
    private bool CanReachRecipient() => recipientData != null && recipient.data == recipientData &&
        CanReach(Source, recipient, order);

    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget order) =>
        caster?.data != null && receiver?.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, order.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (order.WorldScope == null || order.WorldScope.IsValid() && order.WorldScope.Allows(AbilityId, tile));

    /// <summary>蓄势时转向原目标，送出后保持发力方向并跟随真实接触位置。</summary>
    private void TrackRecipient()
    {
        Vector2 offset = recipient.current_position - Source.current_position;
        if (releasedAt < 0f && offset.sqrMagnitude > .0001f) forward = offset.normalized;
        recipientHeight = SpatialActorPose.Height(recipient);
        recipientFoot = SpatialActorPose.Foot(recipient);
        touch = TouchPoint(recipientFoot, recipientHeight, forward);
    }

    internal static Vector3 TouchPoint(Vector3 foot, float height, Vector2 forward) =>
        foot - (Vector3)forward * (height * .23f) + Vector3.forward * (height * .48f);

    /// <summary>以人物当前掌前和整身重心定位聚息。</summary>
    private void UpdateHand() =>
        hand = SpatialActorPose.Hand(Source, forward, SpatialActorPose.Height(Source) * .29f) + BodyShift();

    /// <summary>仅在仍有有效毒层时调用共用移除入口，以实际清除层数决定画面。</summary>
    /// <param name="reachable">本次是否到达原受术者。</param>
    private void Resolve(bool reachable)
    {
        resolvedAt = time;
        if (reachable && HasActivePoison(recipient))
        {
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                removed = CombatStatusEffects.RemoveStatus(recipient, StatusEffects.Poison);
                if (removed > 0 && !HasActivePoison(recipient)) payment?.Commit();
                else removed = 0;
            }
        }

        Vector3 point = reachable ? touch : hand;
        Report(removed > 0 ? "涤毒清除" : "涤毒空收", point, time, forward, recipientData?.id ?? 0L,
            kind: EffectEventKind.WorldResult, strength: removed, height: point.z);
        if (removed <= 0) return;
        ReportResult(SpellResultKind.StatusCleared, recipientFoot, forward, recipientData.id, removed,
            height: recipientFoot.z);
        if (restoreBreath) RestoreBreath();
    }

    /// <summary>清毒后补回部分缺失体力，以人物身上的实得点数反馈。</summary>
    private void RestoreBreath()
    {
        int before = recipient.getStamina();
        int amount = Mathf.Min(MaxStaminaGain, recipient.getMaxStamina() - before);
        if (amount <= 0) return;
        recipient.restoreStamina(amount);
        recovered = recipient.getStamina() - before;
        if (recovered > 0)
            Report("涤毒回气", touch, time, forward, recipientData.id, kind: EffectEventKind.WorldResult,
                strength: recovered, height: touch.z);
    }

    /// <summary>中途取消时记录动作停下的位置，画层由共用施放回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Report("涤毒中止", hand, time, forward, recipientData?.id ?? 0L,
                kind: EffectEventKind.Interrupted, height: hand.z);
    }
}
