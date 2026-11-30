using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>接管原版人物的脚点，贴着水面滑到点选的干岸。</summary>
/// <param name="order">点选的地图坐标和任务许可。</param>
/// <param name="appearance">浪墙的外观倍率与增长时长。</param>
internal static partial class WaveStrideCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaveStride", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        Ready = CanStart,
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>登记和任务许可共用的法术编号。</summary>
    internal const string AbilityId = "basic.wave_stride";

    /// <summary>由基础法术入口支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>相对真实起脚点的距离范围，单位为地块。</summary>
    internal const float MinRange = 2f, Range = 2.6f;

    /// <summary>收身、滑行和压岸各阶段的世界秒数。</summary>
    internal const float Windup = .085f, Travel = .38f, Recovery = .19f;

    /// <summary>停止旧寻路与跳步，按新路线转身。</summary>
    /// <param name="actor">已取得站姿控制的人物。</param>
    /// <param name="forward">行进方向。</param>
    internal static void StopWalking(Actor actor, Vector2 forward)
    {
        PathFinder.Instance.Cancel(actor);
        actor.stopMovement();
        actor._jump_time = 0f;
        if (actor.asset.can_flip && Mathf.Abs(forward.x) > .01f) actor.setFlip(forward.x > 0f);
    }

    /// <summary>把已经验证的脚点同步给原版人物、地块与渲染。</summary>
    /// <param name="actor">已取得站姿控制的人物。</param>
    /// <param name="map">本次施放所属的地图。</param>
    /// <param name="point">实际到达的坐标。</param>
    /// <param name="rise">踏浪暂时维持的离地高度。</param>
    internal static void MoveFoot(Actor actor, MapBox map, Vector2 point, float rise)
    {
        actor.current_position = point;
        actor.position_height = rise;
        actor.setCurrentTile(TileAt(map, point));
        actor.dirty_current_tile = true;
        actor.findCurrentTile(pCheckNeighbours: false);
        actor.move_jump_offset = Vector2.zero;
        actor.checkIsInLiquid();
        actor.updatePos();
    }

    /// <summary>仅撤掉踏浪保留的高度。外力已接管时由外力处理。</summary>
    /// <param name="actor">仍在原脚点且保留本招高度的人物。</param>
    internal static void ClearFootHeight(Actor actor)
    {
        if (actor.under_forces || actor.isInAir() || ConstructedActorImpulse.Owns(actor)) return;

        actor.position_height = 0f;
        actor.dirty_current_tile = true;
        actor.checkIsInLiquid();
        actor.updatePos();
    }
}
