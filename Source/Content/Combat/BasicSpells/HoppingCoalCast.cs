using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从身前近地送出一颗炭块，只在这次跳跃落到干地时结算一次火伤。</summary>
/// <param name="order">正式受理给出的倍率、攻击归属和地图许可。</param>
/// <param name="appearance">可选的远景炭壳画法。</param>
/// <param name="targets">整阵只伤每人一次时的受伤名单。</param>
internal static class HoppingCoalCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HoppingCoal", "element_root/fire",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>能力登记编号、灵力费用、最大点选距离和落地作用半径。</summary>
    internal const string AbilityId = "basic.hopping_coal";
    internal const float Cost = 4f, Range = 3.8f, Radius = .56f;

    /// <summary>炭心半径、拱高与减伤前的火伤。</summary>
    internal const float CoalRadius = .29f;
    internal const float Lift = .88f, BaseDamage = 12f;

    /// <summary>出手、落地、回正、碎屑寿命和墙面扫掠步长，均为世界秒数。</summary>
    internal const float ReleaseAt = .13f, LandAt = .61f, RecoverAt = .30f, Fade = .34f, GrandFade = .68f,
        SweepStep = .02f;

    /// <summary>受理来源附近的干地点选，允许空地，无需选中人物。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选和本次地图许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        CanAimAt(source, target.Position, target);

    /// <summary>检查脚下、点选类型、距离和地图许可。水面可以在拱线下方。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">将要落下炭块的地图位置。</param>
    /// <param name="target">请求的点选类型和地图许可。</param>
    private static bool CanAimAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        World.world is { } map && source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && WallSparkContact.IsGrounded(map, source) &&
        HoppingCoalContact.IsDry(map, point, target.WorldScope);

    /// <summary>从脚前到瞄点之间取炭心起点，近距离也保留前进空间。</summary>
    /// <param name="foot">实际脚点。</param>
    /// <param name="aim">这一份炭块的瞄点。</param>
    /// <param name="forward">送炭方向。</param>
    /// <param name="at">原起手动作中的时间。</param>
    internal static Vector3 LaunchPoint(Vector2 foot, Vector2 aim, Vector2 forward, float at)
    {
        float reach = Mathf.SmoothStep(.08f, .31f, Mathf.InverseLerp(.035f, ReleaseAt, at));
        Vector2 horizontal = foot + forward * Mathf.Min(reach, Vector2.Distance(foot, aim) * .46f);
        return new Vector3(horizontal.x, horizontal.y, HoppingCoalContact.GroundAt(horizontal) + .43f);
    }

    /// <summary>求原跳炭在两端点之间的拱线位置。</summary>
    /// <param name="from">起点。</param>
    /// <param name="to">落点。</param>
    /// <param name="travel">飞行进度。</param>
    internal static Vector3 Arc(Vector3 from, Vector3 to, float travel) =>
        Vector3.Lerp(from, to, travel) + Vector3.forward * (4f * Lift * travel * (1f - travel));
}
