using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>将共同状态回执交给招式实例。接续和接触画面共用转换出的结果。</summary>
internal static class StatusSpellFeedback
{
    /// <summary>按真实秒数或解除层数发出结果，并保留接触落区。</summary>
    internal static void EmitStatus(this SpellEffectContext context, StatusReceipt receipt, Vector3? point = null)
    {
        if (!receipt.Changed) return;
        var contact = context.Result;
        context.Emit(receipt.ToSpellResult(point ?? contact.Point, contact.Direction, contact.Ground));
    }

    /// <summary>继承真实接触位置和方向，并把该位置交给跟身画面。</summary>
    internal static SpellEvent ToSpellResult(this StatusReceipt receipt, Vector3 point, Vector2 direction,
        SpellGroundFootprint? ground = null)
    {
        Actor actor = receipt.Target;
        Vector3 foot = SpatialActorPose.Foot(actor);
        if (receipt.Removed == 0 && !receipt.Instance.IsNull && receipt.Instance.HasComponent<StatusAnimationState>())
            StatusService.RecordContact(receipt.Instance, actor, point, direction);
        return new SpellEvent(receipt.Removed > 0 ? SpellEventKind.StatusCleared : SpellEventKind.StatusApplied,
            point, actor.id, receipt.Removed > 0 ? receipt.Removed : receipt.Remaining, direction,
            SpellSubject.Actor, ground: ground, recipientFoot: foot).WithStatus(receipt);
    }
}
