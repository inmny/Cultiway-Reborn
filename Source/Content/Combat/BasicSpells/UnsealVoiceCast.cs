using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处友方的脸侧合纹，只解除一种仍在阻止施法的禁言。</summary>
internal static partial class UnsealVoiceCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.UnsealVoice", "element_root/pos",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>能力登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.unseal_voice";

    /// <summary>一次施放的灵力消耗和点选距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>合纹、打开和空收各持续的世界秒数。</summary>
    internal const float CloseTime = .24f, OpenTime = .38f, EmptyTime = .14f;

    /// <summary>巨相的重扉翻开后，留下足够时间逐片落回地纹。</summary>
    internal const float GreatOpenTime = .66f;

    /// <summary>支付前检查近处友方身上是否确有可解除的禁言。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">正式入口的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && HasSilence(receiver);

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

    internal static Vector3 ReadTouch(Actor receiver, out float height)
    {
        height = SpatialActorPose.Height(receiver);
        if (receiver.getAnimationFrameData() == null)
            return SpatialActorPose.Foot(receiver) + Vector3.forward * (height * .8f);
        Vector3 head = receiver.getHeadOffsetPositionForFunRendering();
        float groundY = receiver.current_position.y;
        return new Vector3(head.x, groundY, head.y - groundY - height * .12f);
    }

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
}
