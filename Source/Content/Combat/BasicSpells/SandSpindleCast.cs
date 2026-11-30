using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从掌前送出低飞的沙石锥，只在碰到第一名接地敌人时排一次土伤。</summary>
/// <param name="order">本次施放的瞄准、伤害倍率和地块许可。</param>
/// <param name="appearance">螺壳的巨相大小和增长时长。</param>
internal static partial class SandSpindleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandSpindle", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>共用登记所用的编号、灵力费用、从脚下量起的射程和基础土伤。</summary>
    internal const string AbilityId = "basic.sand_spindle";
    internal const float Cost = 5f, Range = 6.5f, BaseDamage = 24f;

    /// <summary>掌前送出的距离、飞速及聚砂、成锥和碎屑散尽的世界秒数。</summary>
    internal const float HandLead = .42f, Speed = 15.5f, FormAt = ReleaseAt + .092f,
        ReachAt = ReleaseAt + (Range - HandLead) / Speed, DebrisTime = .36f;

    /// <summary>从聚砂开始到实际离手的世界秒数。</summary>
    internal const float ReleaseAt = .13f;

    /// <summary>可朝范围内的人物或地点出手，包括墙后的落点。</summary>
    /// <param name="source">准备出手的原版人物。</param>
    /// <param name="target">选定方向和地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.data == null || !source.isAlive() ||
            target.WorldScope?.IsValid() == false || !WallSparkContact.IsGrounded(map, source) ||
            target.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(map, source.current_position)) == false) return false;

        Vector2 point = target.Object?.current_position ?? (Vector2)target.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        return distance > .000001f && distance <= Range * Range &&
            WallSparkContact.TileAt(map, point) is { } tile && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    internal static Vector3 HandAt(Actor source, Vector2 forward, float at)
    {
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.045f, ReleaseAt, at));
        Vector3 point = SpatialActorPose.Hand(source, forward, Mathf.Lerp(.08f, HandLead, drive));
        point.z = Mathf.Clamp(point.z, .32f, .65f);
        return point;
    }
}

/// <summary>锥尖所在的地图点和从掌前小团到完整砂锥的大小。</summary>
/// <param name="tip">锥尖的实际位置和高度。</param>
/// <param name="size">相对完整砂锥的尺寸。</param>
internal readonly struct SandSpindlePose(Vector3 tip, float size)
{
    /// <summary>完整锥体的长度、最宽处半径和低飞高度，单位为地块。</summary>
    internal const float Length = 1.66f, Width = .49f, Depth = .39f, FlightHeight = .41f;

    /// <summary>锥尖及当前成形大小。</summary>
    internal readonly Vector3 Tip = tip;
    internal readonly float Size = size;
}
