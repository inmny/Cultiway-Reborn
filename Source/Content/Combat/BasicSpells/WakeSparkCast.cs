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

/// <summary>从施术者掌前送出小雷，到另一名友方脚边解除原版昏眩。</summary>
/// <param name="order">受理时点选的人物、阵营和世界范围。</param>
/// <param name="paymentCost">阵位实际醒转时应付的灵力，原术已预付。</param>
/// <param name="recoveryPower">解眩后用于恢复体力的额外作用量。</param>
/// <param name="appearance">电体大小和成形时间。</param>
internal sealed partial class WakeSparkCast(ActiveAbilityTarget order, float paymentCost = 0f,
    float recoveryPower = 0f, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WakeSpark", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, target => new WakeSparkCast(target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#f4cd81")
        {
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            PayOnEffect = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.StatusCleared],
            Create = (_, aim, part, look, _) => new WakeSparkCast(aim, Cost * Mathf.Min(1f, part.Slot.Power),
                Mathf.Max(0f, part.Slot.Power - 1f), look),
        },
    };

    /// <summary>登记和实录使用的同一个法术编号。</summary>
    internal const string AbilityId = "basic.wake_spark";

    /// <summary>一次施放的灵力消耗与最远地块距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>聚电、离手、触脚回落和空落的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .17f, RecoilTime = .25f, EmptyTime = .13f;

    /// <summary>巨相留出架起电桥和逐段折落的时间。</summary>
    internal const float BridgeTravelTime = .51f, BridgeRecoilTime = .62f;

    /// <summary>外观放大时沿用原来的目标和灵力检查，只改变电体和节奏。</summary>
    private bool Grand => appearance.Target > 1f;
    private float Growth => Grand ? Mathf.Min(8f, appearance.At(time, appearance.Seconds)) : 1f;

    /// <summary>当前释放形态的行进时长。</summary>
    private float FlightDuration => Grand ? BridgeTravelTime : TravelTime;

    /// <summary>实际结算后的余势时长。</summary>
    private float RecoilDuration => Grand ? BridgeRecoilTime : RecoilTime;

    /// <summary>受理时选中的同一个原版人物及其身份。</summary>
    private Actor recipient;
    private ActorData recipientData;

    /// <summary>掌前、最后有效脚点、实际止点和地图来向。</summary>
    private Vector3 hand, foot, stop;
    private Vector2 incoming;

    /// <summary>用站立身高约束落雷长度与脚边余势。</summary>
    private float footScale;

    /// <summary>当前经过的时间与实际出手、结算时点。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>回读原版状态后确认的解除结果。</summary>
    private bool woke;

    /// <summary>实际增加的原版体力，余势仅在确认增加时向上攀升。</summary>
    private int recoveredStamina;
    private WakeSparkDrawing drawing;

    /// <summary>支付之前检查目标仍在可达范围内，且原版昏眩还有效。</summary>
    /// <param name="caster">准备施放的原版人物。</param>
    /// <param name="target">本次点选。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target)
    {
        Actor receiver = target.Object as Actor;
        return CanReach(caster, receiver, target) && FindStun(receiver) != null;
    }

    /// <summary>受理和追踪沿用友方支援的距离、阵营和世界范围规则。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">候选受术者。</param>
    /// <param name="target">本次点选的阵营和世界范围。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver?.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>原版可能稍后才从表里取走状态，这里只认尚未结束且有剩余时间的昏眩。</summary>
    /// <param name="receiver">有效的受术者。</param>
    internal static Status FindStun(Actor receiver)
    {
        StatusAsset stun = WorldboxGame.StatusEffects.Stunned;
        return stun != null && receiver.getStatusesDict().TryGetValue(stun.id, out Status status) &&
            status.asset == stun && !status.is_finished && status.getRemainingTime() > 0d ? status : null;
    }

    /// <summary>从原版人物掌前起电，锁定被点选的友方。</summary>
    /// <param name="input">正式入口交来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = order.Object as Actor;
        recipientData = recipient?.data;
        foot = SpatialActorPose.Foot(Source);
        footScale = 1f;
        if (CanReach(Source, recipient, order)) TrackFoot();
        AimHand();
        drawing = Own(new WakeSparkDrawing(Root, unchecked((int)Id), appearance));
        Note("醒雷聚电", hand, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>出手前取掌点，出手后追有效脚点，结算一次后只推进局部余势。</summary>
    /// <param name="elapsed">自受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            Status stun = recipientData != null && recipient.data == recipientData && CanReach(Source, recipient, order)
                ? FindStun(recipient) : null;
            if (stun == null)
            {
                Resolve(CurrentPoint);
            }
            else
            {
                TrackFoot();
                if (releasedAt < 0f)
                {
                    AimHand();
                    if (time >= GatherTime)
                    {
                        releasedAt = time;
                        Note("醒雷送出", hand, EffectEventKind.Released);
                    }
                }
                else if (TravelProgress >= 1f)
                {
                    Resolve(foot, stun);
                }
            }
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (woke ? RecoilDuration : EmptyTime))
        {
            Note("醒雷散尽", stop, EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>取实际脚点与当时的地图来向，重合时保留朝向。</summary>
    private void TrackFoot()
    {
        foot = SpatialActorPose.Foot(recipient);
        footScale = Mathf.Clamp(SpatialActorPose.Height(recipient) * .85f, .72f, 1.25f);
        Vector2 delta = (Vector2)(foot - SpatialActorPose.Foot(Source));
        incoming = delta.sqrMagnitude > .0001f ? delta.normalized : Source.flip ? Vector2.right : Vector2.left;
    }

    /// <summary>聚电时跟随原版掌前近似点。</summary>
    private void AimHand()
    {
        float reach = Mathf.Min(SpatialActorPose.Height(Source) * .24f, .38f);
        hand = SpatialActorPose.Hand(Source, incoming, reach);
    }

    /// <summary>从实际出手时点取小雷的行进比例。</summary>
    private float TravelProgress => Mathf.Clamp01((time - releasedAt) / FlightDuration);

    /// <summary>当前电头，可在掌前或路上就地空落。</summary>
    private Vector3 CurrentPoint => releasedAt < 0f ? hand : BoltPoint(TravelProgress);

    /// <summary>先把电头送到脚点上方，再折下去，最后一段保留实际落差。</summary>
    /// <param name="progress">从离手到触脚的进度。</param>
    private Vector3 BoltPoint(float progress)
    {
        float height = Grand ? (1.35f + Growth * .94f) : 1.2f;
        return BoltPoint(hand, foot, incoming, footScale, height, progress);
    }

    internal static Vector3 BoltPoint(Vector3 hand, Vector3 foot, Vector2 incoming, float footScale,
        float height, float progress)
    {
        Vector3 crest = foot + Vector3.forward * (height * footScale) - (Vector3)incoming * .16f;
        if (progress < .63f)
        {
            float approach = progress / .63f;
            return Vector3.Lerp(hand, crest, approach) + Vector3.forward * (.75f * approach * (1f - approach));
        }

        float fall = (progress - .63f) / .37f;
        return Vector3.Lerp(crest, foot, fall * (.4f + .6f * fall));
    }

    private void Draw() => drawing.Draw(hand, stop, CurrentPoint, incoming, footScale, time, releasedAt, resolvedAt,
        TravelProgress, woke, recoveredStamina, Source.flip, BoltPoint);

    /// <summary>到脚才结束指定原版状态，回读后才报告醒转。</summary>
    /// <param name="point">实际脚点或电头空落的位置。</param>
    /// <param name="stun">抵达时仍生效的那一项昏眩。</param>
    private void Resolve(Vector3 point, Status stun = null)
    {
        resolvedAt = time;
        stop = point;
        if (stun != null)
        {
            Note("醒雷触脚", stop, EffectEventKind.Contact);
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                recipient.finishStatusEffect(stun.asset.id);
                woke = stun.is_finished && FindStun(recipient) == null;
                if (woke) payment?.Commit();
            }
        }
        Note(woke ? "醒雷解除昏眩" : "醒雷空落", stop, EffectEventKind.WorldResult, woke ? 1f : 0f);
        if (!woke) return;
        ReportResult(SpellResultKind.StatusCleared, stop, incoming, recipientData.id, 1f, height: stop.z);
        if (recoveryPower > 0f) RestoreStamina();
    }

    /// <summary>确认醒转后补回实际缺少的原版体力，按实际恢复决定是否支付额外灵力。</summary>
    private void RestoreStamina()
    {
        int before = recipient.getStamina();
        int amount = Mathf.Min(recipient.getMaxStamina() - before, Mathf.RoundToInt(8f * recoveryPower));
        if (amount <= 0) return;
        using var payment = ConstructionResources.TryBegin(Source.GetExtend(), "wakan", Cost * recoveryPower);
        if (payment == null) return;

        recipient.restoreStamina(amount);
        recoveredStamina = recipient.getStamina() - before;
        if (recoveredStamina <= 0) return;
        payment.Commit();
        Note("醒雷振足", stop, EffectEventKind.WorldResult, recoveredStamina);
    }

    /// <summary>在同一世界主动中断时记下实际停点。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Note("醒雷中止", resolvedAt >= 0f ? stop : CurrentPoint, EffectEventKind.Interrupted);
    }

    /// <summary>为实录保留时点、目标与实际位置及高度。</summary>
    /// <param name="phase">实录使用的事件名。</param>
    /// <param name="point">当时的地图位置与离地高度。</param>
    /// <param name="kind">发生的动作阶段。</param>
    /// <param name="strength">确认清除的状态数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, incoming, recipientData?.id ?? 0L, kind: kind, strength: strength, height: point.z);
}
