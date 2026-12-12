using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.EmberStar;

/// <summary>烬星有独立的蓄势、牵引和坍缩，仅通过共同入口提交战斗结果。</summary>
/// <param name="order">实际瞄准及已经含主位倍率的伤害资料。</param>
/// <param name="costScale">本次主位的费用倍率，独立施放使用一倍。</param>
/// <param name="fieldScale">牵引和爆开的地面尺度，收束的星核也会更早坍缩。</param>
/// <param name="appearance">巨相的最终高度和增长时长。</param>
internal static class EmberStarCast
{
    internal const float BlastRadius = 5.1f;
    /// <summary>开始牵引和支付的世界秒数。</summary>
    internal const float PullStart = .43f;
    internal const float PullRadius = 6.4f;
    /// <summary>牵引、坍缩扩张和余热的原有时间。</summary>
    internal const float ChargeTime = 1.40f, PullInterval = .07f, BurstSpread = .10f, HeatLifetime = 3.3f;
    /// <summary>地火和余热覆盖爆区的比例。</summary>
    internal const float HeatReach = .86f;
    /// <summary>余热初次作用的时间、两次作用的间隔和伤害倍率。</summary>
    internal const float HeatStart = .20f, HeatInterval = .46f, HeatStrength = .13f;

    /// <summary>按施法者的精通和本次倍率确定烬星的火伤。</summary>
    /// <param name="caster">烬星实际归属的人物。</param>
    /// <param name="scale">本次施放的效果倍率。</param>
    /// <param name="origin">主伤害或接续伤害。</param>
    internal const float BaseDamage = 62f;
    internal static GetHitEvent PrepareFireDamage(Actor caster, float scale, DamageOrigin origin = DamageOrigin.Primary) =>
        CombatDamageEffects.PrepareDamage(caster, BaseDamage * scale, ElementComposition.Static.Fire,
            damageOrigin: origin, attackType: AttackType.Fire);

    /// <summary>按坍缩经过的时间计算实际爆开的外沿。</summary>
    /// <param name="radius">完全展开后的半径。</param>
    /// <param name="age">坍缩以来的世界秒数。</param>
    internal static float BlastFront(float radius, float age) =>
        radius * Mathf.Clamp(age / BurstSpread, .13f, 1f);

    /// <summary>离暗核越远，坍缩伤害越轻。</summary>
    /// <param name="relativeDistance">目标距离占爆区半径的比例。</param>
    internal static float BlastStrength(float relativeDistance) => Mathf.Lerp(.90f, .48f, relativeDistance);
}
