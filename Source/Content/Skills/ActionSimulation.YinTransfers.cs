using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>按实际归属交付灵气，来源在运行中失效时不再收取。</summary>
    /// <param name="recipient">当前可接受灵气的人物归属。</param>
    /// <param name="donor">实际接触且仍有效的人物。</param>
    /// <param name="amount">已经过接触衰减的单次上限。</param>
    /// <param name="mode">单向汲取或按现有灵气比例平衡。</param>
    private static void TransferContactWakan(CastAuthority recipient, Actor donor, float amount, ConstructionWakanTransferMode mode)
    {
        if (!recipient.IsLive) return;
        if (mode == ConstructionWakanTransferMode.Balance)
        {
            BalanceWakan(recipient.Actor, donor, amount);
            return;
        }
        CombatResourceEffects.TransferWakan(donor, recipient.Actor, amount);
    }

    /// <summary>原修炼汲灵先实际扣除，再收取自身能容纳的部分。</summary>
    /// <param name="recipient">实际收取者。</param><param name="donor">真实接触的人物。</param>
    /// <param name="amount">原修炼的单次上限。</param>
    private static float DrainFormationWakan(Actor recipient, Actor donor, float amount)
    {
        long generation = worldGeneration;
        float drained = CombatResourceEffects.DrainWakan(donor, amount);
        if (generation != worldGeneration || drained <= 0f) return drained;
        CombatResourceEffects.RestoreWakan(recipient, drained);
        return drained;
    }
}
