using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从固定起点送出一条暗线，再沿原路收回一次会碰人的亮锋。</summary>
/// <param name="order">实际点选及世界限制。</param>
/// <param name="origin">离手时锁定的起点。</param>
/// <param name="axis">从术者朝点选位置的方向。</param>
/// <param name="length">点选的原始距离。</param>
/// <param name="appearance">回锋巨相的大小与增长节拍。</param>
internal static partial class ReturnCurrentCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReturnCurrent", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力和点选距离。</summary>
    internal const string AbilityId = "basic.return_current";
    internal const float Cost = 4f, Range = 5.5f;

    /// <summary>雷丝离地高度、亮锋半径和标准减伤前的雷伤。</summary>
    internal const float Height = .22f, Radius = .15f, BaseDamage = 10f;

    /// <summary>出去快、回来稍慢，停止后只留很短的局部退光。</summary>
    internal const float OutSpeed = 20f, BackSpeed = 10f, Fade = .14f, WallGap = .004f;

    /// <summary>只接收有效的近处地图点选，允许线路被实际墙体收短。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">本次地图点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false || World.world is not { } map) return false;

        float squared = ((Vector2)target.Position - source.current_position).sqrMagnitude;
        return squared >= .25f * .25f && squared <= Range * Range &&
            TileAt(map, target.Position) is { } tile && target.WorldScope?.Allows(AbilityId, tile) != false;
    }
}
