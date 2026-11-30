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

/// <summary>将一枚声羽送向近处睡着的友人，触及后以原版方式叫醒。</summary>
internal sealed class DawnChimeCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DawnChime", "skills/purification_wave",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#E6BD71")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            PayOnEffect = true,
            Create = (_, aim, part, appearance, _) => new DawnChimeCast(aim, (Actor)aim.Object, Cost * part.Slot.Power,
                part.Slot.Power is >= 1.5f and < 2f, part.Slot.Power >= 2f, appearance),
        },
    };

    /// <summary>施放和实录使用的编号。</summary>
    internal const string AbilityId = "basic.dawn_chime";

    /// <summary>一次施放的灵力消耗和最大地面距离。</summary>
    internal const float Cost = 3f, Range = 4f;

    /// <summary>聚风、送达、成功收尾和空收的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .32f, WakeTime = .25f, EmptyTime = .13f;
    /// <summary>巨羽唤醒后的羽拱逐片落下所需的世界秒数。</summary>
    internal const float GrandWakeTime = .66f;
    /// <summary>醒后最多补回的体力。</summary>
    private const int MaxStaminaGain = 8;

    /// <summary>本次点选、原人物以及防止认错人物的原版资料和编号。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;
    /// <summary>阵法在实际唤醒时支付的灵力。</summary>
    private readonly float paymentCost;
    /// <summary>大小和展开时程只用于声羽画法。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>是否在唤醒后解除原版禁法。</summary>
    private readonly bool breakSilence;
    /// <summary>是否在唤醒后补充体力。</summary>
    private readonly bool restoreBreath;
    /// <summary>读取到的实际体力回复点数。</summary>
    private int recovered;
    /// <summary>是否确实解除仍在生效的禁法。</summary>
    private bool unsealed;

    /// <summary>送出的起点、目标触点和羽尖，各自保留地图高度。</summary>
    private Vector3 origin, touch, tip;

    /// <summary>实际送出的方向，人物位置重合时沿用前一次方向。</summary>
    private Vector2 direction;

    /// <summary>接触人物的尺寸、经过的世界时间、实际出手和结算时点。</summary>
    private float bodyScale, time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>本次是否读回了同一人物的睡眠已经结束。</summary>
    private bool awakened;
    private DawnChimeDrawing drawing;

    /// <summary>锁定受理时选中的睡眠者。</summary>
    /// <param name="target">本次点选请求。</param>
    /// <param name="recipient">本次实际受术的人物。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="breakSilence">是否在确认醒来后解除原版禁法。</param>
    /// <param name="restoreBreath">是否在确认醒来后补充体力。</param>
    /// <param name="appearance">这一个阵位的声羽大小与展开时程。</param>
    private DawnChimeCast(in ActiveAbilityTarget target, Actor recipient, float paymentCost = 0f,
        bool breakSilence = false, bool restoreBreath = false, SpellAppearance appearance = default)
    {
        this.paymentCost = paymentCost;
        this.appearance = appearance;
        this.breakSilence = breakSilence;
        this.restoreBreath = restoreBreath;
        order = target;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>支付前检查点选的是近处仍在睡眠的活友人。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">选中的对象、阵营和任务区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && ReadSleep(receiver) != null;

    /// <summary>由共用施放入口创建这一次晓声。</summary>
    /// <param name="input">施放入口传来的实际施术者。</param>
    /// <param name="target">本次点选请求。</param>
    internal static DawnChimeCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanTarget(input.Source, target) ? new DawnChimeCast(target, (Actor)target.Object) : null;

    /// <summary>检查两名人物的存活、关系、距离和任务边界。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">本次指定的受术者。</param>
    /// <param name="target">这次施放的阵营和任务区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() && receiver != caster &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>从原版状态表读取当前仍生效的睡眠，跳过已结束但尚待移除的条目。</summary>
    /// <param name="receiver">已经通过身份和存活检查的人物。</param>
    internal static Status ReadSleep(Actor receiver) =>
        receiver.getStatusesDict().TryGetValue("sleeping", out Status sleep) &&
        sleep.sim_object == receiver && !sleep.is_finished && sleep.getRemainingTime() > 0d ? sleep : null;

    /// <summary>在施术者身侧聚起一道窄羽。</summary>
    /// <param name="input">共用入口传来的方向与人物资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = input.Right ? Vector2.right : Vector2.left;
        bodyScale = Mathf.Clamp(SpatialActorPose.Height(recipient) / .94f, .72f, 1.45f);
        TrackFlight();
        drawing = Own(new DawnChimeDrawing(Root, appearance.Target > 1f));
        Note("晓声聚风", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先检查原目标，仍睡着便送羽并在到达时结算，最后按实际结果收尾。</summary>
    /// <param name="elapsed">从正式受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            Status sleep = recipient.data == recipientData && recipientData.id == recipientId &&
                CanReach(Source, recipient, order) ? ReadSleep(recipient) : null;
            if (sleep == null)
            {
                Resolve(null);
            }
            else
            {
                TrackFlight();
                if (releasedAt < 0f && time >= GatherTime)
                {
                    releasedAt = time;
                    Note("晓声送羽", EffectEventKind.Released);
                }
                if (TravelProgress >= 1f) Resolve(sleep);
            }
        }

        float settleTime = awakened ? (appearance.Target > 1f ? GrandWakeTime : WakeTime) : EmptyTime;
        if (resolvedAt >= 0f && time - resolvedAt >= settleTime)
        {
            Note("晓声收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>从实际出手时点取得送羽的进度，空收时停在原处。</summary>
    private float TravelProgress => releasedAt < 0f ? 0f :
        Mathf.Clamp01(((resolvedAt < 0f ? time : resolvedAt) - releasedAt) / TravelTime);

    /// <summary>送出前跟随施术者，送出后从原起点飞向同一友人的睡姿附近。</summary>
    private void TrackFlight()
    {
        if (releasedAt < 0f)
            origin = SpatialActorPose.Foot(Source) + Vector3.forward * (SpatialActorPose.Height(Source) * .54f);
        touch = SpatialActorPose.Foot(recipient) + Vector3.forward * (.24f * bodyScale);
        Vector2 offset = (Vector2)(touch - origin);
        if (offset.sqrMagnitude > .0001f) direction = offset.normalized;
        float travel = TravelProgress;
        tip = Vector3.Lerp(origin, touch, PixelMotion.EaseOut(travel)) +
              Vector3.forward * (.72f * travel * (1f - travel));
    }

    /// <summary>触及后只调用原版叫醒入口，再从同一人物读回状态结果。</summary>
    /// <param name="sleep">接触时仍生效的睡眠。已提前醒来或离开时为空。</param>
    private void Resolve(Status sleep)
    {
        resolvedAt = time;
        if (sleep != null)
        {
            Note("晓声触及", EffectEventKind.Contact);
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                awakened = Wake(recipient, sleep);
                if (awakened) payment?.Commit();
            }
        }
        Note(awakened ? "晓声唤醒" : "晓声空收", EffectEventKind.WorldResult, awakened ? 1f : 0f);
        if (awakened && breakSilence) BreakSilence();
        if (awakened && restoreBreath) RestoreBreath();
        if (awakened) ReportResult(SpellResultKind.Arrived, touch, direction, recipientId, 1f, height: touch.z);
    }

    internal static bool Wake(Actor actor, Status sleep)
    {
        actor.stopSleeping();
        return !actor.getStatusesDict().TryGetValue("sleeping", out Status current) ||
            current == sleep && current.is_finished;
    }

    private void Draw() => drawing.Draw(origin, tip, direction, bodyScale, time, TravelProgress, resolvedAt,
        awakened, unsealed, recovered, appearance);

    /// <summary>醒后结束仍生效的原版禁法，以实际状态结果为准。</summary>
    private void BreakSilence()
    {
        StatusAsset asset = WorldboxGame.StatusEffects.SpellSilence;
        if (asset == null || !recipient.getStatusesDict().TryGetValue(asset.id, out Status silence) ||
            silence.asset != asset || silence.is_finished || silence.getRemainingTime() <= 0d) return;

        recipient.finishStatusEffect(asset.id);
        unsealed = !recipient.getStatusesDict().TryGetValue(asset.id, out Status current) ||
            current == silence && current.is_finished;
        if (unsealed) Note("晓声破禁", EffectEventKind.WorldResult, 1f);
    }

    /// <summary>补回部分缺失的体力，并记录人物实际所得。</summary>
    private void RestoreBreath()
    {
        int before = recipient.getStamina();
        int amount = Mathf.Min(MaxStaminaGain, recipient.getMaxStamina() - before);
        if (amount <= 0) return;
        recipient.restoreStamina(amount);
        recovered = recipient.getStamina() - before;
        if (recovered > 0) Note("晓声回气", EffectEventKind.WorldResult, recovered);
    }

    /// <summary>仍在原世界的中止记录在最后一拍羽尖的位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive) Note("晓声中止", EffectEventKind.Interrupted);
    }

    /// <summary>记录真实施放时点、羽尖位置和原目标编号。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="kind">事件所处阶段。</param>
    /// <param name="strength">读回确认的结果。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, tip, time, direction, recipientId, kind: kind, strength: strength, height: tip.z);
}
