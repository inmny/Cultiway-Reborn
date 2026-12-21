using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>回执只推进本阵的许可次数，实际出手仍在下一次共用排程中检查。退场时解除本阵的订阅。</summary>
    private void Listen(Group group)
    {
        var binding = group.Binding;
        switch (group.Source.Timing)
        {
            case ImprintTiming.Hurt:
                ActorExtend.HealthLossConfirmed += Hurt;
                binding.StopWatching = () => ActorExtend.HealthLossConfirmed -= Hurt;
                break;
            case ImprintTiming.Absorbed:
                ActorExtend.ShieldAbsorptionConfirmed += Guard;
                binding.StopWatching = () => ActorExtend.ShieldAbsorptionConfirmed -= Guard;
                break;
            case ImprintTiming.Expired:
            case ImprintTiming.Purged:
                StatusService.Changed += End;
                binding.StopWatching = () => StatusService.Changed -= End;
                break;
        }

        void Hurt(Actor actor, BaseSimObject attacker, int lost, Vector3? contact)
        {
            if (lost > 0) Confirm(actor);
        }

        void Guard(Actor actor, float absorbed)
        {
            if (absorbed > 0f) Confirm(actor);
        }

        void Confirm(Actor actor)
        {
            if (actor?.data == null) return;
            foreach (var mark in binding.Marks)
                if (mark.Valid && mark.Actor == actor && mark.Identity == actor.data.id) mark.Confirmed++;
        }

        void End(StatusReceipt result)
        {
            if (result.Removed == 0 || result.Target?.data == null) return;
            bool matches = group.Source.Timing == ImprintTiming.Expired ? result.Kind == StatusChangeKind.Expired :
                result.Kind is StatusChangeKind.Cleansed or StatusChangeKind.Dispelled;
            foreach (var mark in binding.Marks)
            {
                var owner = mark.LocalHost?.Person ?? mark.Actor;
                if (!mark.Valid || mark.Terminal || result.Target != owner || mark.LocalHost == null && mark.Identity != result.Target.id ||
                    (mark.Linked ? mark.Status != result.Instance :
                        mark.Native == null || mark.Native.asset?.id != result.Id || !result.Instance.IsNull)) continue;
                if (!matches) { mark.Valid = false; continue; }
                mark.Terminal = true;
                mark.Confirmed++;
            }
        }
    }
}
