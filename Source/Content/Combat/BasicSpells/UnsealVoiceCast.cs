using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处友方的脸侧合纹，只解除一种仍在阻止施法的禁言。</summary>
internal sealed partial class UnsealVoiceCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.UnsealVoice", "element_root/pos",
        Cost, Range, 0f,
        (input, target) => Create(input, target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#F2BD65")
        {
            PayOnEffect = true,
            Effect = CloseTime,
            Power = true,
            Results = [SpellResultKind.StatusCleared],
            VisualScale = true,
            VisualGrowth = true,
            Create = (input, aim, part, appearance, _) =>
                Create(input, aim, Cost * part.Slot.Power, part.Slot.Primary, appearance),
        },
    };

    /// <summary>能力登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.unseal_voice";

    /// <summary>一次施放的灵力消耗和点选距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>合纹、打开和空收各持续的世界秒数。</summary>
    internal const float CloseTime = .24f, OpenTime = .38f, EmptyTime = .14f;

    /// <summary>巨相的重扉翻开后，留下足够时间逐片落回地纹。</summary>
    internal const float GreatOpenTime = .66f;

    /// <summary>按画法取实际收势时长，只有中央重扉额外停留。</summary>
    private float RecoveryTime => unsealed ? (primary && appearance.Target > 1f ? GreatOpenTime : OpenTime) : EmptyTime;

    /// <summary>主位解缄后最多返还的体力点数。</summary>
    private const int MaxStaminaGain = 8;

    /// <summary>受理时的点选请求、原人物及其身份。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>本阵位在实际解除禁言后应支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>主位可在解除禁言后舒息回气。</summary>
    private readonly bool primary;

    /// <summary>词条交来的巨相大小与成形速度。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>本次是否已确认移除了虚弱。</summary>
    private bool weaknessCleared;

    /// <summary>确认解缄后的实际恢复量。</summary>
    private int recovered;

    /// <summary>触点的地图位置与高度、纹片的显示尺度和施放来向。</summary>
    private Vector3 touch;
    private float bodyHeight;
    private Vector2 direction;

    /// <summary>实际经过的时间、结算时点与禁言移除结果。</summary>
    private float time, resolvedAt = -1f;
    private bool unsealed;
    private Vector2 startFoot, recipientFoot;
    private UnsealVoiceDrawing drawing;

    /// <summary>锁定已经通过点选检查的受术者。</summary>
    /// <param name="order">点选请求及其阵营和作用区域。</param>
    /// <param name="recipient">本次实际受术的人物。</param>
    /// <param name="paymentCost">配方在实际解除禁言后应支付的灵力，普通施放已预付。</param>
    /// <param name="primary">实际解除禁言后是否舒息回气。</param>
    /// <param name="appearance">本阵位的可见大小和成长速度。</param>
    private UnsealVoiceCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost, bool primary,
        SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        this.paymentCost = paymentCost;
        this.primary = primary;
        this.appearance = appearance;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>支付前检查近处友方身上是否确有可解除的禁言。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">正式入口的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && HasSilence(receiver);

    /// <summary>由共用施放入口创建这一次解缄。</summary>
    /// <param name="input">施放入口传来的实际人物和位置。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="paymentCost">配方实际解除禁言时的消耗。</param>
    /// <param name="primary">本次是否为可舒息回气的主位。</param>
    /// <param name="appearance">词条设置的巨相表现。</param>
    internal static UnsealVoiceCast Create(PixelWorldCastInput input, ActiveAbilityTarget target,
        float paymentCost = 0f, bool primary = false, SpellAppearance appearance = default) =>
        CanTarget(input.Source, target)
            ? new UnsealVoiceCast(target, (Actor)target.Object, paymentCost, primary, appearance)
            : null;

    /// <summary>受理和结算都检查另一名友方的存活、距离和任务边界。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">指定的受术者。</param>
    /// <param name="target">点选时使用的阵营和任务区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver.data != null && receiver != caster &&
        !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>在受术者当前的头部附近开始合纹。</summary>
    /// <param name="input">正式入口交来的本次施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 offset = recipient.current_position - Source.current_position;
        direction = offset.sqrMagnitude > .0001f ? offset.normalized : input.Right ? Vector2.right : Vector2.left;
        TrackTouch();
        startFoot = Source.current_position;
        drawing = Own(new UnsealVoiceDrawing(Root, appearance, primary));
        Note("解缄合纹", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>合纹时跟住原人物，接触时解除禁言，按结果打开纹片或空收。</summary>
    /// <param name="elapsed">自受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (recipient.data != recipientData || recipientData.id != recipientId || !CanReach(Source, recipient, order))
            {
                Resolve(false);
            }
            else
            {
                TrackTouch();
                if (time >= CloseTime) Resolve(true);
                else if (!HasSilence(recipient)) Resolve(false);
            }
        }

        if (resolvedAt >= 0f && time - resolvedAt >= RecoveryTime)
        {
            Note("解缄收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>取原版当前帧的头部位置，在脸侧略偏下取实际触点。</summary>
    private void TrackTouch()
    {
        recipientFoot = recipient.current_position;
        touch = ReadTouch(recipient, out bodyHeight);
    }

    internal static Vector3 ReadTouch(Actor receiver, out float height)
    {
        height = SpatialActorPose.Height(receiver);
        if (receiver.getAnimationFrameData() == null)
            return SpatialActorPose.Foot(receiver) + Vector3.forward * (height * .8f);
        Vector3 head = receiver.getHeadOffsetPositionForFunRendering();
        float groundY = receiver.current_position.y;
        return new Vector3(head.x, groundY, head.y - groundY - height * .12f);
    }

    private void Draw() => drawing.Draw(startFoot, recipientFoot, touch, bodyHeight, time,
        (resolvedAt < 0f ? time : resolvedAt) / CloseTime, resolvedAt < 0f ? -1f : time - resolvedAt,
        RecoveryTime, unsealed, weaknessCleared || recovered > 0);

    /// <summary>只把仍有效且确实提供施法限制的模组禁言算作可解的禁言。</summary>
    /// <param name="status">人物身上的一份共享状态。</param>
    private static bool IsActiveModSilence(Entity status)
    {
        if (status.IsNull || status.Tags.Has<TagRecycle>() || StatusEffects.Silence == null ||
            status.GetComponent<StatusComponent>().Type != StatusEffects.Silence ||
            status.TryGetComponent(out AliveTimeLimit limit) && status.GetComponent<AliveTimer>().value >= limit.value)
            return false;

        BaseStats stats = status.TryGetComponent(out StatusOverwriteStats overwrite)
            ? overwrite.stats : StatusEffects.Silence.stats;
        return stats?.hasTag(ActorControlTags.Silenced) == true;
    }

    /// <summary>找到原版施法检查使用且尚未到期的禁言。</summary>
    /// <param name="receiver">已通过身份检查的受术者。</param>
    private static Status FindNativeSilence(Actor receiver)
    {
        StatusAsset asset = WorldboxGame.StatusEffects.SpellSilence;
        return asset != null && receiver.getStatusesDict().TryGetValue(asset.id, out Status status) &&
            status.asset == asset && !status.is_finished && status.getRemainingTime() > 0d ? status : null;
    }

    /// <summary>检查受术者是否持有这两种真实禁言之一。</summary>
    /// <param name="receiver">已通过身份检查的受术者。</param>
    private static bool HasSilence(Actor receiver)
    {
        var relations = receiver.GetExtend().E.GetRelations<StatusRelation>();
        for (int index = 0; index < relations.Length; index++)
            if (IsActiveModSilence(relations[index].status)) return true;
        return FindNativeSilence(receiver) != null;
    }

    /// <summary>优先清除仍在生效的模组禁言，其次走原版已有的状态结束入口。</summary>
    internal static bool RemoveSilence(Actor recipient)
    {
        ActorExtend receiver = recipient.GetExtend();
        bool removed = false;
        foreach (Entity status in receiver.GetStatuses())
        {
            if (!IsActiveModSilence(status)) continue;
            receiver.RemoveSharedStatus(status);
            if (status.GetIncomingLinks<StatusRelation>().Count == 0)
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(status.Id);
            removed = true;
        }
        if (removed) return true;

        Status native = FindNativeSilence(recipient);
        if (native == null) return false;
        recipient.finishStatusEffect(native.asset.id);
        return native.is_finished;
    }

    /// <summary>只解除该人物身上一份仍有效的虚弱，其他持有者继续保留该状态。</summary>
    private void ClearWeakness()
    {
        if (!CombatStatusEffects.TryGetActiveStatus(recipient, StatusEffects.Weaken, out Entity status)) return;
        recipient.GetExtend().RemoveSharedStatus(status);
        if (status.GetIncomingLinks<StatusRelation>().Count == 0)
            ModClass.I.CommandBuffer.AddTag<TagRecycle>(status.Id);
        weaknessCleared = true;
        Report("解缄舒息", touch - Vector3.forward * (bodyHeight * .35f), time, direction, recipientId,
            kind: EffectEventKind.WorldResult, strength: 1f, height: touch.z - bodyHeight * .35f);
    }

    /// <summary>实际解缄后为主位友军补回缺失体力，只记录实得点数。</summary>
    private void RestoreBreath()
    {
        int before = recipient.getStamina();
        int amount = Mathf.Min(MaxStaminaGain, recipient.getMaxStamina() - before);
        if (amount <= 0) return;
        recipient.restoreStamina(amount);
        recovered = recipient.getStamina() - before;
        if (recovered > 0) Note("解缄回气", EffectEventKind.WorldResult, recovered);
    }

    /// <summary>只在已触及原目标且禁言实际解除时报告成功。</summary>
    /// <param name="reached">受术者是否仍在合纹的可达范围。</param>
    private void Resolve(bool reached)
    {
        resolvedAt = time;
        if (reached)
        {
            using var payment = paymentCost > 0f && HasSilence(recipient)
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            unsealed = (paymentCost == 0f || payment != null) && RemoveSilence(recipient);
            if (unsealed)
            {
                payment?.Commit();
                Note("解缄触及", EffectEventKind.Contact);
            }
        }
        Note(unsealed ? "解缄解除" : "解缄空收", EffectEventKind.WorldResult, unsealed ? 1f : 0f);
        if (!unsealed) return;

        Vector2 onward = recipientFoot - (Vector2)Source.current_position;
        ReportResult(SpellResultKind.StatusCleared, recipientFoot,
            onward.sqrMagnitude > .0001f ? onward.normalized : direction, recipientId, 1f, height: touch.z);
        if (primary)
        {
            ClearWeakness();
            RestoreBreath();
        }
    }

    /// <summary>提前中止时保留当前触点，画层随共用施放一起回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive) Note("解缄中止", EffectEventKind.Interrupted);
    }

    /// <summary>把当时的实际人物、地图位置和触点高度写进实录。</summary>
    /// <param name="phase">实录使用的阶段名。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="strength">本次确认的解除结果。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, touch, time, direction, recipientId, kind: kind, strength: strength, height: touch.z);
}
