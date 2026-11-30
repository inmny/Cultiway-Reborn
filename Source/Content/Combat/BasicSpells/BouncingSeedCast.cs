using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using NumericsVector = System.Numerics.Vector3;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向固定点短抛种籽，只有在干地弹起之后才会伤到贴地敌人。</summary>
/// <param name="order">正式受理交来的敌我、伤害倍率和地块许可。</param>
/// <param name="appearance">本次巨相的大小与增长时间。</param>
/// <param name="targets">记录同一阵中已经受理伤害的人物。</param>
internal static partial class BouncingSeedCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BouncingSeed", "element_root/wood",
        Cost, Range, 0f)
;

    /// <summary>基础法术登记所用的编号、灵力和瞄准距离。</summary>
    internal const string AbilityId = "basic.bouncing_seed";
    internal const float Cost = 5f, Range = 5f;

    /// <summary>种籽碰撞半径、基础木伤和向下的重力。</summary>
    internal const float Radius = .29f, BaseDamage = 17f, Gravity = 15f;

    /// <summary>离手、回正、压籽、第二段平地飞行、余屑和扫掠的世界秒数。</summary>
    internal const float ReleaseAt = .18f, RecoverAt = .40f, PressTime = .060f,
        HopTime = .36f, FinishTime = .24f, StepTime = .016f;

    internal static float TossTime(float distance) => Mathf.Lerp(.39f, .51f, Mathf.InverseLerp(1.7f, Range, distance));
}
