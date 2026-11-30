using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在固定落点聚起低雾，只有向外推进的前缘会伤到敌人。</summary>
/// <param name="order">正式受理的目标、伤害倍率和任务边界。</param>
/// <param name="widthScale">本阵位真实雾区的半径倍率。</param>
/// <param name="appearance">雾底和离地雾体的外观倍率与生长时间。</param>
/// <param name="targets">选择整阵只作用一次时，各阵位共用的受术对象记录。</param>
internal static class VenomMistCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.venom_mist", "Cultiway.BasicSpell.VenomMist", "skill_modifiers/poison",
        6f, Range, Radius)
;

    /// <summary>可选落点的最远距离与毒雾最终半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 3f;

    /// <summary>短蓄结束、停止扩散和薄雾散尽的世界时点。</summary>
    internal const float ReleaseAt = .24f, FadeAt = 1.14f, EndAt = 1.68f;

    /// <summary>交给普通抗性和护盾处理的单次毒伤害。</summary>
    private const float BaseDamage = 20f;

    /// <summary>按离手后的时间计算前缘，让新旧画面和命中共用同一条扩散曲线。</summary>
    /// <param name="age">离手后经过的世界秒数。</param>
    /// <param name="radius">雾完全扩开时的半径。</param>
    internal static float FrontAt(float age, float radius)
    {
        float progress = Mathf.Clamp01(age / (FadeAt - ReleaseAt));
        return radius * progress * (1.32f - .32f * progress);
    }

    /// <summary>在离手时确定这一份毒伤，接触后沿普通受击流程结算。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="scale">本次施放的作用倍率。</param>
    /// <param name="origin">本次伤害的来源类别。</param>
    internal static GetHitEvent PreparePoisonDamage(Actor source, float scale, DamageOrigin origin) =>
        CombatDamageEffects.PrepareDamage(source, BaseDamage * scale, ElementComposition.Static.Poison,
            damageOrigin: origin);

    /// <summary>求移动脚点与扩张圆前缘第一次相交的时点，已经落在前缘身后的位置视为错过。</summary>
    /// <param name="offset">起点相对雾心的位置。</param>
    /// <param name="step">本段脚点的位移。</param>
    /// <param name="inner">起始前缘半径。</param>
    /// <param name="outer">结束前缘半径。</param>
    /// <param name="fraction">首次相交占本段的比例。</param>
    internal static bool TryReach(Vector2 offset, Vector2 step, float inner, float outer, out float fraction)
    {
        fraction = 0f;
        double gap = (double)offset.x * offset.x + (double)offset.y * offset.y - (double)inner * inner;
        if (gap <= 0d) return gap == 0d;

        double growth = (double)outer - inner;
        double linear = (double)offset.x * step.x + (double)offset.y * step.y - inner * growth;
        double curve = (double)step.x * step.x + (double)step.y * step.y - growth * growth;
        double discriminant = linear * linear - curve * gap;
        if (discriminant < 0d) return false;
        double divisor = Math.Sqrt(discriminant) - linear;
        if (divisor <= 0d) return false;
        fraction = (float)(gap / divisor);
        return fraction <= 1f;
    }
}
