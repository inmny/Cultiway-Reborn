using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>为本人短时挡住定量的直接伤害，陶片随真实吸收和退场变化。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="appearance">巨相外观的目标大小和生长时间。</param>
internal static class ClayGuardCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClayGuard", "element_root/earth",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        AiWeight = static (_, _) => 8,
        Role = BasicSpellRole.Guard,
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.clay_guard";

    /// <summary>施放消耗的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>吸收上限与生效的世界秒数。</summary>
    internal const float Capacity = 10f, Duration = .8f;

    /// <summary>一次实际吸收留下的触点、方向、时刻、吸收量和碎屑种子。</summary>
    /// <param name="point">实际触点和离地高度。</param>
    /// <param name="outward">从人物朝触点的方向。</param>
    /// <param name="time">受击时的施放秒数。</param>
    /// <param name="amount">此次实际吸收量。</param>
    /// <param name="seed">从施放和触点次序取得的种子。</param>
    internal readonly struct ClayHit(Vector3 point, Vector2 outward, float time, float amount, int seed)
    {
        /// <summary>实际触点和离地高度。</summary>
        internal readonly Vector3 Point = point;

        /// <summary>从人物朝触点的方向。</summary>
        internal readonly Vector2 Outward = outward;

        /// <summary>受击时的施放秒数和实际吸收量。</summary>
        internal readonly float Time = time, Amount = amount;

        /// <summary>让同一枚碎屑每帧沿稳定的轨迹运动。</summary>
        internal readonly int Seed = seed;
    }
}
