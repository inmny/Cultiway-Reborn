using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Skills;

public sealed partial class ActionSimulation
{
    /// <summary>比较真元比例，然后通过既有的扣收路径准确结算，不越过两边相等的状态。</summary>
    /// <param name="owner">当前实际归属者。</param>
    /// <param name="contact">真实接触对象。</param>
    /// <param name="limit">衰减后的本段上限。</param>
    private static void BalanceWakan(Actor owner, Actor contact, float limit)
    {
        if (owner == contact) return;
        var a = owner.GetExtend();
        var b = contact.GetExtend();
        if (!a.HasCultisys<Xian>() || !b.HasCultisys<Xian>()) return;
        double aMax = WakanResourceService.ResolveMaximum(a), bMax = WakanResourceService.ResolveMaximum(b);
        if (aMax <= 0d || bMax <= 0d) return;
        double amount = (bMax * a.GetCultisys<Xian>().wakan - aMax * b.GetCultisys<Xian>().wakan) / (aMax + bMax);
        // 忽略低于灵气余额读数精度的余差，避免两端来回抖动。
        if (Math.Abs(amount) <= .001d) return;
        Actor sender = amount > 0d ? owner : contact;
        Actor receiver = amount > 0d ? contact : owner;
        CombatResourceEffects.TransferWakan(sender, receiver, Mathf.Min(limit, (float)Math.Abs(amount)));
    }
}
