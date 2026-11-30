using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>保留原来的正面，在点选的一侧贴地踏出一步。</summary>
internal static class SideShadeStepCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SideShadeStep", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>基础法术、地块许可和录制使用的编号。</summary>
    internal const string AbilityId = "basic.side_shade_step";

    /// <summary>建议的灵力消耗和最远点选距离。</summary>
    internal const float Cost = 4f, Range = WindStepCast.Range;

    /// <summary>干地上的完整侧移距离，单位为地格。</summary>
    internal const float StepDistance = 1f;

    /// <summary>整身收劲和踏步各自经过的世界秒数。</summary>
    internal const float Windup = .065f;
    internal const float Travel = .22f;

    /// <summary>在引风步的检查之上继续排除干坑和山地。</summary>
    private static readonly ConstructionWorldScope dryGround = new(static () => true, AllowsDryGround);

    /// <summary>支付前检查站姿、侧向点选和整步干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地面点选及可选的任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        TryAim(source, source.current_position, target, out _, out _);

    /// <summary>原版人物按左右朝向站立，取点选在地图纵轴的一侧作为步向。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="start">检查该步时使用的起点。</param>
    /// <param name="target">玩家选中的地面坐标。</param>
    /// <param name="side">通过检查的步向。</param>
    /// <param name="ground">包含干地限制和任务边界的地面许可。</param>
    internal static bool TryAim(Actor source, Vector2 start, in ActiveAbilityTarget target, out Vector2 side,
        out ConstructionWorldScope ground)
    {
        side = Vector2.zero;
        ground = dryGround;
        MapBox map = World.world;
        ConstructionWorldScope scope = target.WorldScope;
        if (map == null || target.Object != null || !CanStand(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || scope?.IsValid() == false)
            return false;

        Vector2 aim = target.Position;
        Vector2 offset = aim - start;
        if (!(Mathf.Abs(offset.y) > Mathf.Abs(offset.x) && offset.sqrMagnitude <= Range * Range) ||
            TileAt(map, aim) == null)
            return false;

        side = offset.y > 0f ? Vector2.up : Vector2.down;
        if (scope != null)
            ground = new ConstructionWorldScope(scope.IsValid,
                (id, tile) => AllowsDryGround(id, tile) && scope.Allows(id, tile));
        return WindStepCast.GroundStepPathIsOpen(source, map, start, start + side * StepDistance, ground, AbilityId);
    }

    /// <summary>共用步法的站稳要求，受外力接管时交还站姿。</summary>
    /// <param name="actor">需要核对的人物。</param>
    private static bool CanStand(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    /// <summary>逐格排除原版仍可能标为陆地的干坑和山地。</summary>
    /// <param name="abilityId">地块许可收到的法术编号。</param>
    /// <param name="tile">引风步检查到的地块。</param>
    private static bool AllowsDryGround(string abilityId, WorldTile tile) =>
        !tile.Type.mountains && tile.main_type != TileLibrary.pit_shallow_waters &&
        tile.main_type != TileLibrary.pit_close_ocean && tile.main_type != TileLibrary.pit_deep_ocean;

    /// <summary>按原版地图坐标查询地块。</summary>
    /// <param name="map">当前人物所属地图。</param>
    /// <param name="point">脚点或选点的地图坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 side, bool faceRight,
        float time, float progress)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float press = load * (1f - Mathf.SmoothStep(0f, 1f, progress / .31f));
        float follow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.09f, .5f, progress));
        float straighten = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, progress));
        float stride = follow * (1f - straighten);
        float plant = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.54f, 1f, progress));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = side * (shoulder * (.33f * stride - .16f * press));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * (.19f * press + .15f * plant)),
            shoulder, renderer.transform.position, scale, null, new Vector2(-.18f * stride, 0f),
            actor.asset.can_flip ? faceRight : null);
        return true;
    }
}
