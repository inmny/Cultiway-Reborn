using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从手上抛出一块厚岩，第一次碰到敌人、挡物或地面时碎开。</summary>
/// <param name="order">正式受理给出的伤害倍率、敌我归属和任务许可。</param>
/// <param name="appearance">词条选出的岩片云尺度和成形速度。</param>
internal static partial class LobStoneCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LobStone", "element_root/earth",
        Cost, Range, 0f);

    /// <summary>登记编号、灵力费用与最大瞄准距离。</summary>
    internal const string AbilityId = "basic.lob_stone";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>岩石实际接触半径，同时作为石身画法的尺寸依据。</summary>
    internal const float Radius = .42f;

    /// <summary>交给普通伤害结算的基础土伤。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>出手、身体回正、碎屑退尽和飞行扫掠的小步时长，均为世界秒数。</summary>
    internal const float ReleaseAt = .18f;
    internal const float DebrisTime = .48f;
    private const float RecoverAt = .38f, SweepStep = .02f;

    internal static Vector3 HandAt(Actor source, Vector2 forward, float distance, float at, float floor)
    {
        Vector2 feet = source.current_position;
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.075f, ReleaseAt, at));
        Vector3 hand = SpatialActorPose.Hand(source, forward, Mathf.Lerp(-.10f, Mathf.Min(.48f, distance * .5f), drive));
        float sideScale = Mathf.Clamp01(distance / 1.1f);
        Vector2 side = new(-forward.y, forward.x);
        hand += (Vector3)(side * (Vector2.Dot(feet - (Vector2)hand, side) * (1f - sideScale)));
        hand.z = Mathf.Max(Radius + .08f, hand.z + Mathf.Lerp(-.08f, .20f, drive));
        hand.z += floor;
        return hand;
    }
}
