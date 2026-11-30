using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从施术者脚下向四周推出一道贴地冲环，只在前缘碰到敌人脚下时结算。</summary>
/// <param name="order">本次施放的伤害倍率、敌对关系和任务边界。</param>
/// <param name="radiusScale">阵位对前缘最远距离的倍率。</param>
/// <param name="appearance">巨相的高度与折片展开节奏。</param>
/// <param name="targets">整阵选择只作用一次时共用的目标记录。</param>
/// <param name="relay">接过震环的友军。普通施放直接从施术者脚下出手。</param>
internal static class ChaosRingCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChaosRing", "element_root/entropy",
        7f, 0f, Radius, ActiveAbilityTargetMode.Self)
    {
        AiWeight = BasicSpellDefinition.NearbyWeight(Radius),
    };

    /// <summary>本术的稳定编号。</summary>
    private const string AbilityId = "basic.chaos_ring";

    /// <summary>单道前缘能到达的最远距离，单位为地块。</summary>
    internal const float Radius = 4.5f;

    /// <summary>出手、减速、前缘到头和余纹收尽的世界时点。</summary>
    internal const float ReleaseAt = .14f, SlowAt = .27f, BaseSweepEnd = .50f, FadeTime = .25f;

    /// <summary>减速处的半径，以及贴地冲环触得到的最高脚点。</summary>
    internal const float SlowRadius = 2.6f, GroundReach = .20f;

    /// <summary>每名敌人送进常规抗性和护盾结算的基础混沌伤害。</summary>
    internal const float BaseDamage = 22f;

    internal static float FrontAt(float at, float reach, float turn, float sweepEnd) => at <= SlowAt
        ? turn * Mathf.InverseLerp(ReleaseAt, SlowAt, at)
        : Mathf.Lerp(turn, reach, Mathf.InverseLerp(SlowAt, sweepEnd, at));

    /// <summary>在半径匀速增长的一段内，按先后求脚点与前缘的两个可能交点。</summary>
    /// <param name="offset">脚点起始位置相对圆心的偏移。</param>
    /// <param name="step">脚点在这一段内的位移。</param>
    /// <param name="start">本段开始时的半径。</param>
    /// <param name="end">本段结束时的半径。</param>
    internal static (double First, double Second) Crossings(Vector2 offset, Vector2 step, float start, float end)
    {
        const double none = double.PositiveInfinity;
        double growth = (double)end - start;
        double constant = (double)offset.x * offset.x + (double)offset.y * offset.y - (double)start * start;
        double slope = (double)offset.x * step.x + (double)offset.y * step.y - start * growth;
        double curve = (double)step.x * step.x + (double)step.y * step.y - growth * growth;
        if (Math.Abs(curve) < 1e-12d)
            return Math.Abs(slope) < 1e-12d
                ? (Math.Abs(constant) < 1e-12d ? 0d : none, none)
                : (-constant / (2d * slope), none);

        double discriminant = slope * slope - curve * constant;
        if (discriminant < 0d) return (none, none);
        double root = Math.Sqrt(discriminant);
        double numerator = -slope - (slope >= 0d ? root : -root);
        if (numerator == 0d) return (0d, none);
        double first = numerator / curve, second = constant / numerator;
        return (Math.Min(first, second), Math.Max(first, second));
    }
}
